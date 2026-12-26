namespace Soma;

/// <summary>A car of his class lapping him, counted in (Chris, 12-09: "a blue flag warning with the gap behind as
/// it's decreasing"; other classes are <see cref="ApproachWatch"/>'s since 12-20, his). The nearest car behind him on track that is a lap or more ahead in the race;
/// its gap at his pace is said as it passes each mark. Before iRacing's own blue flag.</summary>
internal sealed class BlueFlagWatch
{
    /// <summary>Marks in seconds behind (Claude's, like gridding).</summary>
    public static readonly IReadOnlyList<int> MarksS = [5, 3, 1];

    /// <summary>Default window, seconds behind (12-09).</summary>
    public const double DefaultWindowS = 8;

    /// <summary>The watch window (Chris, 12-09 after Pocono): a car first seen inside it (a restart
    /// beside the leaders, merging off pit road, lapped while he pitted) is never counted in until
    /// it has dropped back out; a car beyond it is not coming yet. Set on the page.</summary>
    public double WindowS { get; set; } = DefaultWindowS;

    /// <summary>Lappers seen beyond the window since they were last inside it: only these are
    /// counted in. Rule 3: the field at most.</summary>
    private readonly HashSet<int> _armed = [];

    /// <summary>A car counted in isn't counted again for this long (12-09: P14 and he swapped
    /// places three times in two minutes after his long repair).</summary>
    public const double QuietS = 60;

    /// <summary>Rule 3: cars remembered for <see cref="QuietS"/> (the field, at most).</summary>
    public const int MaxRemembered = 64;

    private int? _carIdx;
    private double _gapS = double.MaxValue;
    private readonly Dictionary<int, double> _countedAt = [];
    /// <summary>The lowest mark said this approach: a car hovering at a mark says it once.</summary>
    private int _lowestSaid = int.MaxValue;

    public BlueFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _countedAt.Clear(); // the session clock starts over: the last race's times would be quiet far into this one
        }
        Car? me = session.PlayerCar;
        if (!session.IsRace || me is not { LapDist: >= 0, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack }
            || session.Flags.HasFlag(SessionFlags.Checkered) || session.CautionOut)
        {
            _carIdx = null;
            _armed.Clear(); // a caution, the flag: everyone is first seen again after it
            return null;
        }
        (Car car, double gapS)? lapper = NearestLapper(session, me);
        if (lapper is not { } l || l.gapS > WindowS)
        {
            _carIdx = null;
            _gapS = double.MaxValue;
            return null;
        }
        bool first = _carIdx != l.car.Idx;
        bool armed = first || _gapS > MarksS[0];
        if (armed && _countedAt.TryGetValue(l.car.Idx, out double at) && session.SessionTime - at < QuietS)
        {
            return null; // counted in a moment ago; stays quiet (and _carIdx unchanged)
        }
        double before = _carIdx == l.car.Idx ? _gapS : double.MaxValue;
        _carIdx = l.car.Idx;
        _gapS = l.gapS;
        int? mark = MarksS.Where(m => before > m && l.gapS <= m).Select(m => (int?)m).Min();
        bool named = first || before > MarksS[0]; // the first mark said for this approach names the car
        if (mark is not { } passed || (!named && passed >= _lowestSaid))
        {
            return null;
        }
        _lowestSaid = passed;
        if (named)
        {
            if (_countedAt.Count >= MaxRemembered)
            {
                _countedAt.Clear();
            }
            _countedAt[l.car.Idx] = session.SessionTime;
        }
        return new BlueFact(l.car.Position, passed, First: named, l.car.Idx);
    }

    /// <summary>iRacing's blue flag is worth saying (his, 12-20: "only call blue flag when it's the same class"): always with
    /// one class; with more, only when a car of his class, a lap up, is within <see cref="FlagWithinS"/> behind him.</summary>
    public static bool IsOwnClassFlag(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return !session.IsMulticlass || session.PlayerCar is not { LapDist: >= 0 } me
            || session.Cars.Values.Any(car => IsLapper(session, me, car) && BehindS(session, me, car) <= FlagWithinS);
    }

    /// <summary>How far back a car can be when iRacing waves the blue flag for it: nearly all of 98 at the Glen 12-20 came with
    /// a car a lap up 0.7 to 2 s back.</summary>
    public const double FlagWithinS = 3;

    /// <summary>A car of his class on track, at least half a lap ahead in the race. A car missing from this frame isn't there
    /// (12-12 Michigan: a car from an earlier race, still held by the running Soma, sat frozen past turn 4 a lap "up": "P37
    /// lapping you, 1 second back" every other lap).</summary>
    private static bool IsLapper(Session session, Car me, Car car) =>
        car.Idx != me.Idx && car.SameClass(me) && car.InFrame(session) && car.LapDist >= 0
            && car.TrackSurface is TrackSurface.OnTrack or TrackSurface.OffTrack && car.RaceDistance >= me.RaceDistance + 0.5;

    /// <summary>Seconds a car is behind him at its pace (it's the one closing), his own if it has no lap yet; null when it
    /// isn't within half a lap behind.</summary>
    private static double? BehindS(Session session, Car me, Car car)
    {
        double behindLaps = (((me.LapDist - car.LapDist) % 1) + 1) % 1;
        return behindLaps >= 0.5 ? null : behindLaps * (Pace(session, car) ?? Pace(session, me));
    }

    /// <summary>The nearest car lapping him that has been beyond the window, and its gap.</summary>
    private (Car car, double gapS)? NearestLapper(Session session, Car me)
    {
        (Car, double)? nearest = null;
        foreach (Car car in session.Cars.Values)
        {
            if (!IsLapper(session, me, car) || BehindS(session, me, car) is not { } behindS)
            {
                continue;
            }
            if (behindS > WindowS && _armed.Count < MaxRemembered)
            {
                _armed.Add(car.Idx); // seen beyond the window: it may be counted in from here
            }
            if (!_armed.Contains(car.Idx))
            {
                continue; // first seen inside the window: not counted in until it drops back out
            }
            if (nearest is null || behindS < nearest.Value.Item2)
            {
                nearest = (car, behindS);
            }
        }
        return nearest;
    }

    /// <summary>A car's last lap, else its best; null without one. Shared with <see cref="LappedAheadWatch"/>.</summary>
    internal static double? Pace(Session session, Car car)
    {
        double? last = car.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            ? laps[laps.Keys.Max()].LapTimeS
            : null;
        double? pace = last ?? car.BestLap(session.SessionNum)?.LapTimeS;
        return pace is > 0 ? pace : null;
    }
}
