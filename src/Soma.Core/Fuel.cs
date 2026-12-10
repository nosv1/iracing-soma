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

    public const int DefaultEveryLaps = 5;

    /// <summary>Said again this often at the line, laps; set on the page.</summary>
    public int EveryLaps { get; set; } = DefaultEveryLaps;

    private readonly Queue<double> _burns = new();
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
        bool cautionStarted = session.UnderCaution && !_wasCaution;
        _wasCaution = session.UnderCaution;
        if (session.UnderCaution || session.PlayerOnPitRoad)
        {
            _lapClean = false;
        }
        if (me.NewLapDetected)
        {
            KeepBurn(session.FuelLevelL);
            _lapClean = !session.UnderCaution && !session.PlayerOnPitRoad;
            return AtLine(session);
        }
        return cautionStarted ? Plan(session, caution: true) : null;
    }

    private void KeepBurn(double fuelL)
    {
        if (_fuelAtLine is { } before && _lapClean && before - fuelL is > 0 and < 20)
        {
            if (_burns.Count >= GreenLapsKept)
            {
                _burns.Dequeue();
            }
            _burns.Enqueue(before - fuelL);
        }
        _fuelAtLine = fuelL;
    }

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

    /// <summary>Null until the burn is known (<see cref="MinLaps"/> clean laps) and laps left are.</summary>
    private FuelFact? Plan(Session session, bool caution)
    {
        if (_burns.Count < MinLaps || session.LapsRemaining is not { } lapsLeft || lapsLeft < 1)
        {
            return null;
        }
        double burn = Median(_burns);
        double tankL = session.Info?.FuelMaxL ?? 0;
        return new FuelFact(session.FuelLevelL / burn, lapsLeft, FullTankMakesIt: tankL > 0 && tankL / burn >= lapsLeft, caution);
    }

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        return sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2;
    }
}
