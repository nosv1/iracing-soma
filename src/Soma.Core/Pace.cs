namespace Soma;

/// <summary>Catching, or managing (Chris, 12-09). Ahead: after <see cref="QuietAfterLaps"/> laps
/// without catching anyone, the gap ahead falls silent ("I know I'm not catching anybody"); a catch
/// brings it back. Behind: the car that gained most on him each lap, only if it reaches him before
/// the flag at that rate (12-09).</summary>
internal sealed class PaceWatch
{
    public const int DefaultQuietAfterLaps = 3;

    /// <summary>Default: cars further back than this don't count as catching him.</summary>
    public const double DefaultBehindRangeS = 10;

    /// <summary>Cars further back than this (seconds) don't count as catching him; set on the page.</summary>
    public double BehindRangeS { get; set; } = DefaultBehindRangeS;

    /// <summary>Under this a car behind hasn't gained (spoken as 0.0).</summary>
    public const double GainedS = 0.05;

    public int QuietAfterLaps { get; set; } = DefaultQuietAfterLaps;

    private int _lapsNotCatching;

    /// <summary>A lap where he caught someone.</summary>
    public void Caught() => _lapsNotCatching = 0;

    /// <summary>A lap where he caught nobody; true while he should still hear about the cars ahead.</summary>
    public bool StillCatching() => ++_lapsNotCatching <= QuietAfterLaps;

    /// <summary>At his crossing: the car behind (within range) that gained most over the last lap
    /// both completed, if it reaches him before the flag at that rate (Chris, 12-09); else nothing.</summary>
    public BehindFact? Behind(Session session, Car me)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(me);
        Car? fastest = null;
        double best = double.MinValue;
        foreach (Car car in session.Cars.Values)
        {
            if (car.Idx == me.Idx || car.Position <= me.Position || Gaps.LiveS(session, me, car) is not { } gap
                || gap > BehindRangeS || me.GetDeltaGapAfterLap(car) is not { } gained || gained <= best
                || gained < GainedS || !Handler.CatchesBeforeFlag(gap, gained, session.LapsRemaining))
            {
                continue;
            }
            fastest = car;
            best = gained; // + = he was slower than this car: it gained
        }
        return fastest is null ? null : new BehindFact(fastest.Position, best, Gaps.LiveS(session, me, fastest) ?? 0, fastest.Idx);
    }
}
