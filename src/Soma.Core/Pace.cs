namespace Soma;

/// <summary>Catching, or managing (Chris, 12-09). Ahead: after <see cref="QuietAfterLaps"/> laps
/// without catching anyone, slowest ahead and the gap ahead fall silent ("I know I'm not catching
/// anybody"); a catch brings them back. Behind: the car that gained most on him each lap; after as
/// many laps with nobody gaining, that falls silent too, until someone gains.</summary>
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
    private int _lapsNotCaught;

    /// <summary>A lap where he caught someone.</summary>
    public void Caught() => _lapsNotCatching = 0;

    /// <summary>A lap where he caught nobody; true while he should still hear about the cars ahead.</summary>
    public bool StillCatching() => ++_lapsNotCatching <= QuietAfterLaps;

    /// <summary>At his crossing: the car behind (within range) that gained most over the last lap
    /// both completed; said when it gained, or for the first laps when nobody did.</summary>
    public BehindFact? Behind(Session session, Car me)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(me);
        Car? fastest = null;
        double best = double.MinValue;
        foreach (Car car in session.Cars.Values)
        {
            if (car.Idx == me.Idx || car.Position <= me.Position || Gaps.LiveS(session, me, car) is not { } gap
                || gap > BehindRangeS || me.GetDeltaGapAfterLap(car) is not { } gained || gained <= best)
            {
                continue;
            }
            fastest = car;
            best = gained; // + = he was slower than this car: it gained
        }
        if (fastest is null)
        {
            return null;
        }
        if (best >= GainedS)
        {
            _lapsNotCaught = 0;
            return new BehindFact(fastest.Position, best, Gaps.LiveS(session, me, fastest) ?? 0, fastest.Idx);
        }
        return ++_lapsNotCaught <= QuietAfterLaps
            ? new BehindFact(fastest.Position, best, Gaps.LiveS(session, me, fastest) ?? 0, fastest.Idx)
            : null;
    }
}
