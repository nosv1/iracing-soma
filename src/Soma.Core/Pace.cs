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

    /// <summary>The catch last said, ahead and behind: the car and the lap (his laps done + laps to catch) it
    /// comes on (12-10, his: "if the lap they're going to catch me on doesn't change, I don't need to know it
    /// every lap"). Null: nothing said, or it ended.</summary>
    private (int Session, int CarIdx, int? CatchLap)? _aheadSaid;
    private (int Session, int CarIdx, int? CatchLap)? _behindSaid;

    /// <summary>Defaults (Claude's, 12-10; settings): the catch lap wobbles a lap or two from lap to lap (Pocono:
    /// P28 on N+10, N+1+12, N+2+10), so only a move of this many laps is news; "will lap you" only this close.</summary>
    public const int DefaultRepeatAfterLaps = 2;
    public const int DefaultLappedWithinLaps = 10;

    public int RepeatAfterLaps { get; set; } = DefaultRepeatAfterLaps;
    public int LappedWithinLaps { get; set; } = DefaultLappedWithinLaps;

    /// <summary>Worth saying: nothing said yet, another car or session, or the catch lap moved by
    /// <see cref="RepeatAfterLaps"/> or more.</summary>
    private bool IsNews((int Session, int CarIdx, int? CatchLap)? said, (int Session, int CarIdx, int? CatchLap) now) =>
        said is not { } was || was.Session != now.Session || was.CarIdx != now.CarIdx
        || (was.CatchLap, now.CatchLap) switch
        {
            ({ } a, { } b) => Math.Abs(a - b) >= RepeatAfterLaps,
            (null, null) => false,
            _ => true,
        };

    /// <summary>The caught call for this car and catch lap is news (see <see cref="IsNews"/>).</summary>
    public bool NewAhead(int session, int carIdx, int? catchLap)
    {
        if (!IsNews(_aheadSaid, (session, carIdx, catchLap)))
        {
            return false;
        }
        _aheadSaid = (session, carIdx, catchLap);
        return true;
    }

    /// <summary>No car ahead is being caught this lap.</summary>
    public void NoCatchAhead() => _aheadSaid = null;

    private (int Session, int CarIdx, int? CatchLap)? _lappedSaid;

    /// <summary>At his crossing (12-10, his: "you're going to be lapped in this many laps", like fastest behind):
    /// a car ahead of him in the race but behind him on the road, faster on typical pace, that reaches him before
    /// the flag. The one that gets there first; said again only when the car or the lap changes.</summary>
    public LappedFact? Lapping(Session session, Car me)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(me);
        double estLap = session.Info?.EstLapTimeS ?? 0;
        if (me.EstTimeS is not { } mine || estLap <= 0)
        {
            return null;
        }
        (Car Car, int Laps)? first = null;
        foreach (Car car in session.Cars.Values)
        {
            if (car.Idx == me.Idx || car.Position <= 0 || car.Position >= me.Position || car.OnPitRoad
                || car.RaceDistance <= me.RaceDistance || car.EstTimeS is not { } theirs
                || Window.TypicalVersus(me, car, session.SessionNum) is not { } rate || rate < GainedS)
            {
                continue;
            }
            double behindOnRoadS = (((mine - theirs) % estLap) + estLap) % estLap; // its time to reach him
            if (Handler.Project(behindOnRoadS, rate, session.LapsRemaining, 0) is { } p && p.Laps <= LappedWithinLaps
                && (first is null || p.Laps < first.Value.Laps))
            {
                first = (car, p.Laps);
            }
        }
        if (first is not { } f)
        {
            _lappedSaid = null;
            return null;
        }
        var said = (session.SessionNum, f.Car.Idx, (int?)(me.EventLapsCompleted + f.Laps));
        if (!IsNews(_lappedSaid, said))
        {
            return null;
        }
        _lappedSaid = said;
        return new LappedFact(f.Car.Position, f.Car.Idx, f.Laps);
    }

    /// <summary>A lap where he caught someone.</summary>
    public void Caught() => _lapsNotCatching = 0;

    /// <summary>A lap where he caught nobody; true while he should still hear about the cars ahead.</summary>
    public bool StillCatching() => ++_lapsNotCatching <= QuietAfterLaps;

    /// <summary>At his crossing: the car behind (within range) that gained most over the last lap
    /// both completed, if it reaches him before the flag at that rate (Chris, 12-09); else nothing.</summary>
    public EventFact? Behind(Session session, Car me)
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
            return PulledAway(session, me);
        }
        double gapS = Gaps.LiveS(session, me, fastest) ?? 0;
        CatchProjection? projection = Handler.Project(gapS, bestRate, session.LapsRemaining, CatchWithinS);
        var said = (session.SessionNum, fastest.Idx, projection is { } p ? me.EventLapsCompleted + p.Laps : (int?)null);
        if (!IsNews(_behindSaid, said))
        {
            return null; // same car, about the same catch lap: he knows (12-10)
        }
        _behindSaid = said;
        return new BehindFact(fastest.Position, best, gapS, fastest.Idx, projection, bestRate);
    }

    /// <summary>The car last said to be catching him has stopped gaining: "You're pulling away from P10" (12-10,
    /// his). Gone, pitted, past him or alongside: the call just ends.</summary>
    private PullingAwayFact? PulledAway(Session session, Car me)
    {
        if (_behindSaid is not { } was)
        {
            return null;
        }
        _behindSaid = null;
        return was.Session == session.SessionNum && session.Cars.TryGetValue(was.CarIdx, out Car? car)
            && car.Position > me.Position && Gained(session, me, car) is { } g && g.Rate < GainedS
            ? new PullingAwayFact(car.Position, car.Idx)
            : null;
    }

    /// <summary>What <paramref name="car"/> gains on him a lap (+): his typical lap against its typical (12-10, his:
    /// a car behind is about pace, not his last lap); the last shared lap before both have a typical lap.</summary>
    private (double Line, double Rate)? Gained(Session session, Car me, Car car) =>
        Window.TypicalVersus(me, car, session.SessionNum) is { } typical ? (typical, typical)
            : me.GetDeltaGapAfterLap(car) is { } lap ? (lap, lap) : null;
}
