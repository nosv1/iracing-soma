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

    /// <summary>Slowest ahead: said only when that car was quicker by at most this percent of his
    /// lap (his rule, 12-09; 1 % is Claude's default); set on the page.</summary>
    public double SlowestAheadPercent { get; set; } = DefaultSlowestAheadPercent;

    public const double DefaultSlowestAheadPercent = 1.0;

    /// <summary>Cars closer than this he can see or is battling: no caught, gap or behind call
    /// about them (Chris, 12-09; 1 s is Claude's default); set on the page.</summary>
    public double SeeS { get; set; } = DefaultSeeS;

    /// <summary>How pace is read (shared with the player's other comparisons).</summary>
    public PaceWindow Window { get; set; } = new();

    public const double DefaultSeeS = 1.0;

    /// <summary>Default for the catch projection (his number, 12-09).</summary>
    public const double DefaultCatchWithinS = 1.0;

    /// <summary>Caught / fastest behind say when the gap will be down to this (0 = caught); set on the page.</summary>
    public double CatchWithinS { get; set; } = DefaultCatchWithinS;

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
        double bestRate = 0;
        foreach (Car car in session.Cars.Values)
        {
            if (car.Idx == me.Idx || car.Position <= me.Position || Gaps.LiveS(session, me, car) is not { } gap
                || gap > BehindRangeS || gap < SeeS || Gained(session, me, car) is not { } g || g.Line <= best
                || g.Line < GainedS || !Handler.CatchesBeforeFlag(gap, g.Rate, session.LapsRemaining))
            {
                continue;
            }
            fastest = car;
            best = g.Line; // + = his last lap was slower than this car's typical: it gained
            bestRate = g.Rate;
        }
        if (fastest is null)
        {
            return null;
        }
        double gapS = Gaps.LiveS(session, me, fastest) ?? 0;
        return new BehindFact(fastest.Position, best, gapS, fastest.Idx, Handler.Project(gapS, bestRate, session.LapsRemaining, CatchWithinS), bestRate);
    }

    /// <summary>What <paramref name="car"/> gains on him a lap (+): his typical lap against its typical (12-10, his:
    /// a car behind is about pace, not his last lap); the last shared lap before both have a typical lap.</summary>
    private (double Line, double Rate)? Gained(Session session, Car me, Car car) =>
        Window.TypicalVersus(me, car, session.SessionNum) is { } typical ? (typical, typical)
            : me.GetDeltaGapAfterLap(car) is { } lap ? (lap, lap) : null;
}
