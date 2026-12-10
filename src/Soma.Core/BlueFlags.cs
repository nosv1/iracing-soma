namespace Soma;

/// <summary>A car lapping him, counted in (Chris, 12-09: "a blue flag warning with the gap behind as
/// it's decreasing"). The nearest car behind him on track that is a lap or more ahead in the race;
/// its gap at his pace is said as it passes each mark. Before iRacing's own blue flag.</summary>
internal sealed class BlueFlagWatch
{
    /// <summary>Marks in seconds behind (Claude's, like gridding).</summary>
    public static readonly IReadOnlyList<int> MarksS = [5, 3, 1];

    /// <summary>A car further back than this is not coming yet; its countdown re-arms.</summary>
    public const double ReArmS = 8;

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
        Car? me = session.PlayerCar;
        if (!session.IsRace || me is not { LapDist: >= 0, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack }
            || session.Flags.HasFlag(SessionFlags.Checkered) || session.CautionOut)
        {
            _carIdx = null;
            return null;
        }
        (Car car, double gapS)? lapper = NearestLapper(session, me);
        if (lapper is not { } l || l.gapS > ReArmS)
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
        return new BlueFact(l.car.Position, passed, First: named);
    }

    /// <summary>Cars behind him on track (within half a lap) that are at least half a lap ahead in
    /// the race, nearest first; the gap is the distance between them at the lapping car's pace (it's
    /// the one closing), his own if it has no lap yet.</summary>
    private static (Car car, double gapS)? NearestLapper(Session session, Car me)
    {
        (Car, double)? nearest = null;
        foreach (Car car in session.Cars.Values)
        {
            if (car.Idx == me.Idx || car.LapDist < 0 || car.TrackSurface is not (TrackSurface.OnTrack or TrackSurface.OffTrack)
                || car.RaceDistance < me.RaceDistance + 0.5)
            {
                continue;
            }
            double behindLaps = ((me.LapDist - car.LapDist) % 1 + 1) % 1;
            if (behindLaps >= 0.5 || (Pace(session, car) ?? Pace(session, me)) is not { } paceS)
            {
                continue;
            }
            if (nearest is null || behindLaps * paceS < nearest.Value.Item2)
            {
                nearest = (car, behindLaps * paceS);
            }
        }
        return nearest;
    }

    private static double? Pace(Session session, Car car)
    {
        double? last = car.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            ? laps[laps.Keys.Max()].LapTimeS
            : null;
        double? pace = last ?? car.BestLap(session.SessionNum)?.LapTimeS;
        return pace is > 0 ? pace : null;
    }
}
