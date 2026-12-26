namespace Soma;

/// <summary>A car on a hot lap coming up behind him while he's on his out lap (Chris, 12-12: "a heads up in practice
/// when a car is on a hot lap and I'm on an outlap"). Practice and open qualifying; in lone qualifying the others aren't
/// on his track (12-25). Hot lap, his rule: any car on track on a
/// second lap or later since leaving the pits. The nearest such car behind him on track (within half a lap); its gap, at
/// its pace, counted at each mark as it closes, like the blue flag countdown. Unlike that one, a car already inside the
/// first mark when first seen (he's just come out of the pits in front of it) is said at once, at the mark above its gap.</summary>
internal sealed class HotLapWatch
{
    /// <summary>Claude's defaults (12-12), the blue flag's; set on the page.</summary>
    public static readonly IReadOnlyList<int> DefaultMarksS = [5, 3, 1];

    public IReadOnlyList<int> MarksS { get; set; } = DefaultMarksS;

    /// <summary>A car counted in isn't counted again for this long.</summary>
    public const double QuietS = 60;

    /// <summary>Rule 3: cars remembered (the field, at most).</summary>
    public const int MaxRemembered = 64;

    private int? _carIdx;
    private double _gapS;
    private int _lowestSaid = int.MaxValue;
    private readonly Dictionary<int, double> _countedAt = [];

    public HotLapFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _countedAt.Clear(); // the session clock starts over
        }
        Car? me = session.PlayerCar;
        if (session.IsRace || session.SessionType == SessionType.LoneQualify || MarksS.Count == 0 || me is not { OnOutLap: true, LapDist: >= 0 }
            || me.TrackSurface is not (TrackSurface.OnTrack or TrackSurface.OffTrack) || Nearest(session, me) is not { } hot)
        {
            _carIdx = null;
            return null;
        }
        bool first = _carIdx != hot.Car.Idx;
        double before = first ? double.MaxValue : _gapS;
        _carIdx = hot.Car.Idx;
        _gapS = hot.GapS;
        int top = MarksS.Max();
        bool approach = first || before > top; // a new approach: named, and the quiet time checked
        if (hot.GapS > top
            || (approach && _countedAt.TryGetValue(hot.Car.Idx, out double at) && session.SessionTime - at < QuietS))
        {
            return null;
        }
        if (approach)
        {
            _lowestSaid = int.MaxValue;
        }
        // First seen inside the marks: the mark just above its gap; after that, each mark it closes past.
        int? mark = first
            ? MarksS.Where(m => m >= hot.GapS).Select(m => (int?)m).Min()
            : MarksS.Where(m => before > m && hot.GapS <= m && m < _lowestSaid).Select(m => (int?)m).Min();
        if (mark is not { } said)
        {
            return null;
        }
        _lowestSaid = said;
        if (approach)
        {
            if (_countedAt.Count >= MaxRemembered)
            {
                _countedAt.Clear();
            }
            _countedAt[hot.Car.Idx] = session.SessionTime;
        }
        return new HotLapFact(said, First: approach, hot.Car.Idx);
    }

    /// <summary>The nearest car behind him on track (within half a lap) on a hot lap, and its gap at its pace.</summary>
    private static (Car Car, double GapS)? Nearest(Session session, Car me)
    {
        (Car, double)? nearest = null;
        foreach (Car car in session.OnRoad)
        {
            if (car.Idx == me.Idx || !car.InFrame(session) || car.LapDist < 0 || car.OnOutLap || car.OnPitRoad
                || car.TrackSurface is not (TrackSurface.OnTrack or TrackSurface.OffTrack))
            {
                continue;
            }
            if (BehindS(session, me, car) is { } behindS && (nearest is null || behindS < nearest.Value.Item2))
            {
                nearest = (car, behindS);
            }
        }
        return nearest;
    }

    /// <summary>Seconds a car is behind him on the road, at its last lap, else at his, else at its class's (12-25, the Glen
    /// practice: Soma just started, no lap timed yet, and a car 0.7 s back wasn't said); null when it isn't within half a lap
    /// behind, or no lap is known. A car with no place at its class's first: what it has done so far, iRacing didn't count (a
    /// spin, a reset to the pits with minutes in its box).</summary>
    public static double? BehindS(Session session, Car me, Car car)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(car);
        double laps = (((me.LapDist - car.LapDist) % 1) + 1) % 1;
        double? timed = BlueFlagWatch.Pace(session, car) ?? BlueFlagWatch.Pace(session, me), usual = session.ClassLapS(car);
        double? lapS = car.Position > 0 ? timed ?? usual : usual ?? timed;
        return me.LapDist < 0 || car.LapDist < 0 || laps >= 0.5 ? null : laps * lapS;
    }
}
