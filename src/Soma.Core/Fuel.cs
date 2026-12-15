namespace Soma;

/// <summary>Fuel to the end (Chris, 12-09, before an hour-long oval race with cautions). Burn per
/// lap = median of his last clean green laps (no caution, no pit road). At the line: the first time
/// it can tell, when it flips between enough and short, and every <see cref="EveryLaps"/> laps.
/// When a caution comes out: whether a fill now gets him to the end (a stop under yellow is cheap).</summary>
internal sealed class FuelWatch
{
    /// <summary>Rule 3: green laps kept for the burn.</summary>
    public const int GreenLapsKept = 5;

    /// <summary>Clean laps before the burn is trusted.</summary>
    public const int MinLaps = 2;

    /// <summary>99: in effect only when it flips, or a caution (12-09: untested calls kept rare).</summary>
    public const int DefaultEveryLaps = 99;

    /// <summary>The caution call at most this often (both triggers can fire for one caution).</summary>
    public const double CautionQuietS = 60;

    private double _cautionSaidAt = double.MinValue;

    /// <summary>Said again this often at the line, laps; set on the page.</summary>
    public int EveryLaps { get; set; } = DefaultEveryLaps;

    /// <summary>Laps of fuel kept back: "enough" means enough with this left over (Chris, 12-11: 1.1 laps).</summary>
    public const double DefaultReserveLaps = 1.1;

    /// <summary>Set on the page.</summary>
    public double ReserveLaps { get; set; } = DefaultReserveLaps;

    /// <summary>Clean green laps: litres used and seconds taken.</summary>
    private readonly Queue<(double Litres, double Seconds)> _burns = new();
    private double? _fuelAtLine;
    private bool _lapClean;
    private bool _wasCaution;
    private bool _wasInStall;
    private bool? _lastEnough;
    private int _lapsSinceSaid;

    public FuelFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.PlayerCar is not { } me || session.FuelLevelL < 0
            || session.Flags.HasFlag(SessionFlags.Checkered) || session.Events.OfType<SessionChanged>().Any())
        {
            _fuelAtLine = null;
            _wasCaution = session.UnderCaution;
            return null;
        }
        // Leaving the pit box (his, 12-14: "tell me the current state of strategy when I'm leaving the pit box"): where
        // the fuel stands after the fill, once.
        bool leftStall = _wasInStall && !session.InPitStall;
        _wasInStall = session.InPitStall;
        if (leftStall && Plan(session, caution: false) is { } afterStop)
        {
            _lastEnough = afterStop.LapsOfFuel >= afterStop.LapsLeft;
            _lapsSinceSaid = 0;
            return afterStop;
        }
        // Two triggers (12-09): iRacing's caution bits (never seen in his recordings) and the pace
        // car leaving pit road (seen). Before the burn is known (the start) Plan says nothing.
        bool cautionStarted = (session.UnderCaution && !_wasCaution)
            || session.Events.OfType<PaceCarMoved>().Any(p => p.Rolling);
        _wasCaution = session.UnderCaution;
        // Not a green lap: caution bits, the pace car out on track (in case the bits never come), pit road.
        bool notGreen = session.CautionOut || session.PlayerOnPitRoad;
        if (notGreen)
        {
            _lapClean = false;
        }
        if (me.NewLapDetected)
        {
            KeepBurn(session.FuelLevelL, LastLapS(session, me));
            _lapClean = !notGreen;
            return AtLine(session);
        }
        if (!cautionStarted || session.SessionTime - _cautionSaidAt < CautionQuietS || Plan(session, caution: true) is not { } plan)
        {
            return null;
        }
        _cautionSaidAt = session.SessionTime;
        return plan;
    }

    private void KeepBurn(double fuelL, double? lapS)
    {
        if (_fuelAtLine is { } before && _lapClean && before - fuelL is > 0 and < 20 && lapS is > 0)
        {
            if (_burns.Count >= GreenLapsKept)
            {
                _burns.Dequeue();
            }
            _burns.Enqueue((before - fuelL, lapS.Value));
        }
        _fuelAtLine = fuelL;
    }

    private static double? LastLapS(Session session, Car me) =>
        me.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0 ? laps[laps.Keys.Max()].LapTimeS : null;

    /// <summary>His green burn here from earlier races (races.db, the briefing's Fuel line), litres a lap; used until
    /// this race has <see cref="MinLaps"/> clean green laps of its own (his, 12-12 Charlotte: "the fuel burn should have
    /// been based on my old races"; a caution on lap 1 and another a lap after the restart left the call silent).</summary>
    public double? PriorLitresPerLap { get; set; }

    /// <summary>Litres a green lap: L/min at his median green lap; until that's known, <see cref="PriorLitresPerLap"/>.</summary>
    public double? LitresPerLap => LitresPerMinute is { } perMin ? perMin / 60 * Median(_burns.Select(b => b.Seconds))
        : PriorLitresPerLap is > 0 ? PriorLitresPerLap : null;

    /// <summary>Litres a minute over his clean green laps (Chris, 12-09: tied to lap time).</summary>
    public double? LitresPerMinute => _burns.Count < MinLaps ? null : _burns.Sum(b => b.Litres) / _burns.Sum(b => b.Seconds) * 60;

    private FuelFact? AtLine(Session session)
    {
        if (Plan(session, caution: false) is not { } plan)
        {
            return null;
        }
        bool enough = plan.LapsOfFuel >= plan.LapsLeft;
        bool say = _lastEnough != enough || ++_lapsSinceSaid >= Math.Max(1, EveryLaps);
        _lastEnough = enough;
        if (!say)
        {
            return null;
        }
        _lapsSinceSaid = 0;
        return plan;
    }

    /// <summary>Laps of fuel against laps left (Chris, 12-11). Laps left: the leader's laps left, less the
    /// whole laps he'll be down at the flag (<see cref="Session.LapsRemaining"/>). Laps of fuel: the tank at his green burn
    /// (L/min at his median green lap), less <see cref="ReserveLaps"/>. Green burn under caution too: the
    /// rest of the race is assumed green, for safety. Null until the burn is known.</summary>
    private FuelFact? Plan(Session session, bool caution)
    {
        if (LitresPerLap is not { } perLap || session.LapsRemaining is not { } lapsLeft)
        {
            return null;
        }
        return PlanFor(session.FuelLevelL, session.Info?.FuelMaxL ?? 0, perLap, lapsLeft, ReserveLaps, caution);
    }

    /// <summary>The plan as it stands (green burn), for other calls: null until the burn and laps left are known.</summary>
    public FuelFact? Now(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.FuelLevelL < 0 ? null : Plan(session, caution: false);
    }

    /// <summary>The plan's math, apart for tests: the reserve comes off both the tank in the car and a full one.</summary>
    public static FuelFact? PlanFor(double fuelL, double tankL, double litresPerLap, int lapsLeft, double reserveLaps, bool caution)
    {
        if (litresPerLap <= 0 || lapsLeft < 1 || fuelL < 0 || reserveLaps < 0)
        {
            return null;
        }
        double tankLaps = (tankL / litresPerLap) - reserveLaps;
        double lapsOfFuel = (fuelL / litresPerLap) - reserveLaps;
        // He stops at the end of a lap, the reserve still in; a fill is then a full tank.
        bool oneStop = Math.Floor(Math.Max(0, lapsOfFuel)) + tankLaps >= lapsLeft;
        return new FuelFact(lapsOfFuel, lapsLeft, FullTankMakesIt: tankLaps >= lapsLeft, caution, oneStop);
    }

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        return sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2;
    }
}
