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

    /// <summary>Clean green laps: litres used and seconds taken.</summary>
    private readonly Queue<(double Litres, double Seconds)> _burns = new();
    private double? _fuelAtLine;
    private bool _lapClean;
    private bool _wasCaution;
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

    /// <summary>Litres a minute over his clean green laps (Chris, 12-09: fuel math in L/min, close per
    /// track and tied to lap time, not per lap).</summary>
    /// <summary>Litres a green lap: L/min at his median green lap.</summary>
    public double? LitresPerLap => LitresPerMinute is { } perMin ? perMin / 60 * Median(_burns.Select(b => b.Seconds)) : null;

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

    /// <summary>In L/min: minutes of fuel against minutes to the end, both turned into his green laps
    /// to say them. Minutes to the end: the clock plus a lap in a timed race (he finishes on the lap
    /// after it runs out), else laps left at his green lap time. Null until the burn is known.</summary>
    private FuelFact? Plan(Session session, bool caution)
    {
        if (LitresPerMinute is not { } perMin || perMin <= 0)
        {
            return null;
        }
        double lapS = Median(_burns.Select(b => b.Seconds));
        double? needS = session.DurationType == DurationType.Timed && session.SessionTimeRemain > 0
            ? session.SessionTimeRemain + lapS
            : session.LapsRemaining is { } laps && laps >= 1 ? laps * lapS : null;
        if (needS is not { } need)
        {
            return null;
        }
        double fuelS = session.FuelLevelL / perMin * 60;
        double tankS = (session.Info?.FuelMaxL ?? 0) / perMin * 60;
        int lapsLeft = Math.Max(1, (int)Math.Ceiling(need / lapS));
        return new FuelFact(fuelS / lapS, lapsLeft, FullTankMakesIt: tankS >= need, caution);
    }

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        return sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2;
    }
}
