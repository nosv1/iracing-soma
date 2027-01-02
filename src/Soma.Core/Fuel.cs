namespace Soma;

/// <summary>Fuel to the end (Chris, 12-09, before an hour-long oval race with cautions). Burn per
/// lap = median of his last clean green laps (no caution, no pit road). At the line: the first time
/// it can tell, when it flips between enough and short, and every <see cref="EveryLaps"/> laps.
/// When a caution comes out: whether a fill now gets him to the end (a stop under yellow is cheap). Once a race plan has
/// been said (his, 12-20): the first line is silent if the fuel keeps to the plan's next stop, else the stint as it stands;
/// leaving the box, the stint (<see cref="Soma.Stint"/>).</summary>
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

    /// <summary>Laps of fuel over the laps left, always (his, 12-25: "I just need the 0.3 to make sure my car doesn't stutter"); set on
    /// the page. It was one number with the extra lap below: 1.1, then 1.3.</summary>
    public const double DefaultSpareLaps = 0.3;

    /// <summary>His, 12-18: within half a lap of running out or not is cutting it close; set on the page.</summary>
    public const double DefaultCloseLaps = 0.5;

    public double CloseLaps { get; set; } = DefaultCloseLaps;

    /// <summary>The leader needing at most this much quicker a lap for one more lap puts the lap count on a border (his,
    /// 12-18); Claude's default, set on the page.</summary>
    public const double DefaultBorderS = 0.5;

    public double BorderS { get; set; } = DefaultBorderS;

    public double SpareLaps { get; set; } = DefaultSpareLaps;

    /// <summary>The laps after the stop are fuelled at his measured litres a lap and this much over (his, 12-25: "some percent of the
    /// measured l/lap"). His ten road race stops: -3.7 to +2.7 % after against before, +0.5 the middle one; Ricard's 22 laps +2.2, where
    /// 0.3 laps alone was 1.2 L short.</summary>
    public const double DefaultBurnOverPercent = 3;

    /// <summary>Set on the page.</summary>
    public double BurnOverPercent { get; set; } = DefaultBurnOverPercent;

    /// <summary>The reserve, in the fill only (<see cref="FillLitres"/>): the spare, the burn over the measured for the laps after the stop, and a whole lap
    /// when one more is possible: a timed road race's extra lap (<see cref="Session.ExtraLapPossible"/>), or an oval's overtime.</summary>
    /// <param name="session">The session this frame.</param>
    /// <param name="lapsLeft">His laps left, the one he's on (he stops at its end) included.</param>
    /// <param name="stopS">The stop's fixed part, as <see cref="Session.HisLapsLeftAfterStop"/>.</param>
    public double ReserveLaps(Session session, int lapsLeft, double stopS = 0)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool extraLap = session.DurationType == DurationType.Timed && session.ExtraLapPossible(BorderS, Math.Max(0, stopS));
        return new StopReserve(Reserve(SpareLaps, session.Info?.Weekend.IsOval == true || extraLap), BurnOverPercent).Laps(lapsLeft - 1);
    }

    /// <summary>The spare, and the lap that may come on top. The briefing counts a timed race's extra lap in its laps.</summary>
    public static double Reserve(double spareLaps, bool extraLap) => Math.Max(0, spareLaps) + (extraLap ? 1 : 0);

    /// <summary>The litres to the end with the reserve (his, 12-18: the safety net goes in at a stop), from the plan.</summary>
    public static double FillLitres(FuelFact plan, double litresPerLap, double reserveLaps)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Math.Max(0, (plan.LapsLeft - plan.LapsOfFuel + Math.Max(0, reserveLaps)) * Math.Max(0, litresPerLap));
    }

    /// <summary>Clean green laps: litres used and seconds taken.</summary>
    private readonly Queue<(double Litres, double Seconds)> _burns = new();
    private double? _fuelAtLine;
    private bool _lapClean;
    private bool _wasCaution;
    private bool _wasInStall;
    private bool _burnsFromPractice;
    private (FuelBand Band, bool Border)? _lastSaid;
    private int _lapsSinceSaid;

    /// <summary>The race laps the plan said on the grid stops on (as he gets in the car, or once his burn is known); null
    /// when none was said this session. Set by the player.</summary>
    public IReadOnlyList<int>? PlanSaidStops { get; set; }

    public FuelFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _cautionSaidAt = double.MinValue; // the session clock starts over
        }
        if (session.SessionType.IsPractice())
        {
            KeepPracticeBurn(session);
            return null;
        }
        if (!session.IsRace || session.PlayerCar is not { } me || session.FuelLevelL < 0
            || session.Flags.HasFlag(SessionFlags.Checkered) || session.LeaderFinished || session.Events.OfType<SessionChanged>().Any())
        {
            _fuelAtLine = null;
            _wasCaution = session.UnderCaution;
            return null;
        }
        StartBurns(practice: false);
        // Leaving the pit box (his, 12-14: "tell me the current state of strategy when I'm leaving the pit box"): where
        // the fuel stands after the fill, once.
        bool leftStall = _wasInStall && !session.InPitStall;
        _wasInStall = session.InPitStall;
        if (leftStall && Plan(session, caution: false) is { } afterStop)
        {
            _lastSaid = (afterStop.Band, afterStop.ExtraLapGainS is not null);
            _lapsSinceSaid = 0;
            return PlanSaidStops is null ? afterStop : afterStop with { Stint = StintOf(session, me, afterStop) with { Leaving = true } };
        }
        // Two triggers (12-09): iRacing's caution bits (not seen by 12-09; the 12-12 Michigan race has them) and the pace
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

    /// <summary>Practice and test drives (01-02, for the practice box call): the burn is kept, nothing is said. Practice burns
    /// stay in practice: the first race line starts the race's own (his, 01-02: pooling practice into stint 1 is parked, in
    /// the Fuel backlog with its numbers).</summary>
    private void KeepPracticeBurn(Session session)
    {
        StartBurns(practice: true);
        if (session.PlayerCar is not { } me || session.FuelLevelL < 0 || session.Events.OfType<SessionChanged>().Any())
        {
            _fuelAtLine = null;
            return;
        }
        bool notGreen = session.CautionOut || session.PlayerOnPitRoad;
        if (notGreen)
        {
            _lapClean = false;
        }
        if (me.NewLapDetected)
        {
            KeepBurn(session.FuelLevelL, LastLapS(session, me));
            _lapClean = !notGreen;
        }
    }

    /// <summary>Burns are one kind, practice or race: switching empties them (a race after a race keeps them, as before).</summary>
    private void StartBurns(bool practice)
    {
        if (practice != _burnsFromPractice)
        {
            (_burnsFromPractice, _fuelAtLine) = (practice, null);
            _burns.Clear();
        }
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

    /// <summary>His last timed lap this session, seconds; null before one.</summary>
    internal static double? LastLapS(Session session, Car me) =>
        me.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0 ? laps[laps.Keys.Max()].LapTimeS : null;

    /// <summary>His green burn here from earlier races (races.db, the briefing's Fuel line), litres a lap; used until
    /// this race has <see cref="MinLaps"/> clean green laps of its own (his, 12-12 Charlotte: "the fuel burn should have
    /// been based on my old races"; a caution on lap 1 and another a lap after the restart left the call silent).</summary>
    public double? PriorLitresPerLap { get; set; }

    /// <summary>His typical green lap here from earlier races (races.db), seconds; with <see cref="PriorLitresPerLap"/>, his
    /// burn a minute on the grid (12-27: Full, then even's spare is minutes of fuel, and the grid plan comes before any lap).</summary>
    public double? PriorLapS { get; set; }

    /// <summary>Minutes of fuel in litres: at this race's burn a minute, else the earlier races' burn and lap; 0 when neither
    /// is known (12-27, Full, then even's spare; the grid plan and the live fill both read it, so they agree).</summary>
    public double LitresFor(double minutes)
    {
        double? perMinute = LitresPerMinute ?? (PriorLitresPerLap is > 0 and { } l && PriorLapS is > 0 and { } s ? l / s * 60 : null);
        return minutes > 0 && perMinute is > 0 and { } m ? minutes * m : 0;
    }

    /// <summary>The margin a stint keeps to reach the box, as the plan's (his panel, the box call's settings): laps of fuel
    /// on an oval, litres on a road course.</summary>
    public double OvalMarginLaps { get; set; } = BoxAheadWatch.DefaultOvalMarginLaps;

    /// <inheritdoc cref="OvalMarginLaps"/>
    public double RoadMarginL { get; set; } = BoxAheadWatch.DefaultRoadMarginL;

    /// <summary>Litres a green lap: L/min at his median green lap; until that's known, <see cref="PriorLitresPerLap"/>.</summary>
    public double? LitresPerLap => LitresPerMinute is { } perMin ? perMin / 60 * Median(_burns.Select(b => b.Seconds))
        : PriorLitresPerLap is > 0 ? PriorLitresPerLap : null;

    /// <summary>The error bars on the burn (his, 12-20: "we're using burn from last 5 laps in a changing race ... need to put
    /// error bars on the observed burn rate"): the most and the least he used on one of his last <see cref="GreenLapsKept"/>
    /// clean green laps; null until he has that many (the Glen: 3.14 to 3.40 L against a 3.26 median).</summary>
    public (double Lowest, double Highest)? BurnRange =>
        _burns.Count < GreenLapsKept ? null : (_burns.Min(b => b.Litres), _burns.Max(b => b.Litres));

    /// <summary>Litres a minute over his clean green laps (Chris, 12-09: tied to lap time).</summary>
    public double? LitresPerMinute => _burns.Count < MinLaps ? null : _burns.Sum(b => b.Litres) / _burns.Sum(b => b.Seconds) * 60;

    private FuelFact? AtLine(Session session)
    {
        if (Plan(session, caution: false) is not { } plan)
        {
            return null;
        }
        var now = (plan.Band, plan.ExtraLapGainS is not null);
        if (_lastSaid is null && PlanSaidStops is { } stops && session.PlayerCar is { } me)
        {
            // The first line with a plan said: silent if the fuel keeps to it, the stint if it doesn't (his, 12-20).
            (_lastSaid, _lapsSinceSaid) = (now, 0);
            Stint stint = StintOf(session, me, plan);
            int done = Math.Max(0, me.EventLapsCompleted);
            int? planned = stops.Where(lap => lap > done).Select(lap => (int?)lap).FirstOrDefault();
            bool keeps = stint.ToTheEnd ? planned is null : planned == done + StintLaps(session, me);
            return keeps ? null : plan with { Stint = stint };
        }
        bool say = _lastSaid != now || ++_lapsSinceSaid >= Math.Max(1, EveryLaps);
        _lastSaid = now;
        if (!say)
        {
            return null;
        }
        _lapsSinceSaid = 0;
        return plan;
    }

    /// <summary>Laps of fuel against laps left (Chris, 12-11). Laps left: those he drives until the
    /// leader finishes (<see cref="Session.HisLapsLeft"/>), the one he's on included. Laps of fuel: the tank at his green
    /// burn (L/min at his median green lap), counted from the start of that lap. Green burn under caution too: the
    /// rest of the race is assumed green, for safety. Close within <see cref="CloseLaps"/>; the leader's border lap when
    /// one more lap would leave him short (12-18). Null until the burn is known.</summary>
    private FuelFact? Plan(Session session, bool caution)
    {
        if (LitresPerLap is not { } perLap || session.HisLapsLeft is not { } lapsLeft || session.PlayerCar is not { } me)
        {
            return null;
        }
        double marginL = BoxAheadWatch.MarginLaps(session.Info?.Weekend.IsOval == true, OvalMarginLaps, RoadMarginL, perLap) * perLap;
        if (PlanFor(new FuelNow(session.FuelLevelL, session.Info?.FuelMaxL ?? 0, perLap, marginL), lapsLeft, me.LapDist, caution) is not { } plan)
        {
            return null;
        }
        bool oneMoreIsShort = plan.LapsOfFuel >= lapsLeft && plan.LapsOfFuel < lapsLeft + 1;
        double? border = oneMoreIsShort && session.ExtraLapGainS() is { } gain && gain <= BorderS ? gain : null;
        return plan with { CloseLaps = CloseLaps, LitresPerLap = perLap, ExtraLapGainS = border };
    }

    /// <summary>Whole laps from the start of the lap he's on that the fuel runs and still reaches the box with the margin.</summary>
    private int StintLaps(Session session, Car me)
    {
        double perLap = LitresPerLap ?? 0;
        if (perLap <= 0)
        {
            return 0;
        }
        double marginL = BoxAheadWatch.MarginLaps(session.Info?.Weekend.IsOval == true, OvalMarginLaps, RoadMarginL, perLap) * perLap;
        return GridPlan.StintLaps(session.FuelLevelL + (Math.Clamp(me.LapDist, 0, 1) * perLap), perLap, marginL);
    }

    /// <summary>The stint as it stands: to the end, or from where he is to the box, in minutes at his typical lap (a timed
    /// race; before he has one, his best, else iRacing's estimate) or laps (a lap race).</summary>
    private Stint StintOf(Session session, Car me, FuelFact plan)
    {
        if (plan.LapsOfFuel >= plan.LapsLeft)
        {
            return new Stint(ToTheEnd: true);
        }
        double laps = Math.Max(0, StintLaps(session, me) - Math.Clamp(me.LapDist, 0, 1));
        if (session.DurationType != DurationType.Timed)
        {
            return new Stint(false, Laps: Math.Max(1, (int)Math.Round(laps, MidpointRounding.AwayFromZero)));
        }
        double lapS = session.PaceWindow.TypicalS(me, session.SessionNum) ?? me.BestLap(session.SessionNum)?.LapTimeS
            ?? session.Info?.EstLapTimeS ?? 0;
        return new Stint(false, Minutes: Math.Max(1, (int)Math.Round(laps * lapS / 60, MidpointRounding.AwayFromZero)));
    }

    /// <summary>The stint as it stands, for "strategy update" in the chat (his, 12-27): "38 minutes to your stop", or fueled
    /// to the end; null until the burn and laps left are known.</summary>
    public FuelFact? StintNow(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return Now(session) is { } plan && session.PlayerCar is { } me ? plan with { Stint = StintOf(session, me, plan) } : null;
    }

    /// <summary>The plan as it stands (green burn), for other calls: null until the burn and laps left are known.</summary>
    public FuelFact? Now(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.FuelLevelL < 0 ? null : Plan(session, caution: false);
    }

    /// <summary>The plan's math, apart for tests: the fuel counted from the start of the lap he's on (<paramref
    /// name="lapDist"/> into it), as the laps left are (12-18 Monza: 98% through a lap, it was counted whole). The laps of
    /// fuel, the engineer's number, keep no reserve (12-18, his). The stops are the strategist's (his, 12-20: "engineer
    /// is watching that fuel number and makes a fuel suggestion to strategist, strategist decides"): whole stints that end
    /// in the box with the margin, as the race plan counts them (<see cref="GridPlan.StintLaps"/>), so the two agree.</summary>
    public static FuelFact? PlanFor(FuelNow fuel, int lapsLeft, double lapDist, bool caution)
    {
        ArgumentNullException.ThrowIfNull(fuel);
        if (fuel.LitresPerLap <= 0 || lapsLeft < 1 || fuel.FuelL < 0 || fuel.MarginL < 0)
        {
            return null;
        }
        double fromLapStart = Math.Clamp(lapDist, 0, 1);
        double lapsOfFuel = (fuel.FuelL / fuel.LitresPerLap) + fromLapStart;
        int tankStint = fuel.TankL > 0 ? GridPlan.StintLaps(fuel.TankL, fuel.LitresPerLap, fuel.MarginL) : 0;
        int firstStint = GridPlan.StintLaps(fuel.FuelL + (fromLapStart * fuel.LitresPerLap), fuel.LitresPerLap, fuel.MarginL);
        // He stops at the end of a lap; a fill is then a full tank.
        return new FuelFact(lapsOfFuel, lapsLeft, FullTankMakesIt: tankStint >= lapsLeft, caution, OneStopMakesIt: firstStint + tankStint >= lapsLeft);
    }

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        return sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2;
    }
}

/// <summary>The fuel in the car, the tank, the burn and the margin a stint keeps to reach the box, litres.</summary>
internal sealed record FuelNow(double FuelL, double TankL, double LitresPerLap, double MarginL = 0);

/// <summary>The box call's reserve at a stop, in laps (his, 12-18 and 12-25): the spare (with the lap that may come on top), and
/// the burn over the measured, percent, on the laps after the stop. The live call, the briefing's strategies and the grid plan
/// all reserve so (12-29, his: "the briefing's fill should match what is actually performed in race if all goes to plan").</summary>
internal sealed record StopReserve(double SpareLaps, double OverPercent)
{
    /// <summary>None: the stops fill to the flag and no more.</summary>
    public static readonly StopReserve None = new(0, 0);

    /// <summary>The reserve for a stop with <paramref name="lapsAfter"/> laps after it.</summary>
    public double Laps(int lapsAfter) => Math.Max(0, SpareLaps) + (Math.Max(0, lapsAfter) * Math.Max(0, OverPercent) / 100);
}
