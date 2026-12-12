namespace Soma;

/// <summary>Catching a car he's lapping (Chris, 12-12: "if I'm catching a guy that isn't for position, I need that heads
/// up" at 3 s; a clump is one call, like the P4 to P6 group: "next 3 cars are blue flags"). The nearest car ahead of him
/// on track (within half a lap) that is at least half a lap behind him in the race; said once as its gap, at his pace,
/// closes past the mark. A car first seen inside the mark (out of the pits behind it, a restart) isn't said.</summary>
internal sealed class LappedAheadWatch
{
    /// <summary>His number (12-12); set on the page.</summary>
    public const int DefaultMarkS = 3;

    /// <summary>Seconds ahead on the road the heads-up is said at.</summary>
    public int MarkS { get; set; } = DefaultMarkS;

    /// <summary>Cars within this of each other are one clump; shared with the pass call's group (his, 12-12).</summary>
    public double GroupGapS { get; set; } = PassWatch.DefaultGroupGapS;

    /// <summary>A car said isn't said again for this long (passed, then repassed it in the pits).</summary>
    public const double QuietS = 60;

    /// <summary>Rule 3: cars remembered (the field, at most).</summary>
    public const int MaxRemembered = 64;

    private int? _carIdx;
    private double _gapS;
    private readonly Dictionary<int, double> _saidAt = [];

    public LappedAheadFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        if (!session.IsRace || me is not { LapDist: >= 0, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack }
            || session.State < SessionState.Racing || session.Flags.HasFlag(SessionFlags.Checkered) || session.CautionOut
            || BlueFlagWatch.Pace(session, me) is not { } paceS || Nearest(session, me) is not { } lapped)
        {
            _carIdx = null;
            return null;
        }
        double gapS = lapped.Laps * paceS;
        double before = _carIdx == lapped.Car.Idx ? _gapS : 0; // first seen this frame: no crossing
        _carIdx = lapped.Car.Idx;
        _gapS = gapS;
        if (before <= MarkS || gapS > MarkS
            || (_saidAt.TryGetValue(lapped.Car.Idx, out double at) && session.SessionTime - at < QuietS))
        {
            return null;
        }
        List<Car> clump = Clump(session, me, lapped.Car, paceS);
        if (_saidAt.Count + clump.Count > MaxRemembered)
        {
            _saidAt.Clear();
        }
        foreach (Car car in clump)
        {
            _saidAt[car.Idx] = session.SessionTime;
        }
        return new LappedAheadFact(clump.Count, MarkS);
    }

    /// <summary>The nearest car ahead on the road he's lapping, and how far ahead (laps).</summary>
    private static (Car Car, double Laps)? Nearest(Session session, Car me)
    {
        (Car, double)? nearest = null;
        foreach (Car car in session.Cars.Values)
        {
            double ahead = AheadLaps(me, car);
            if (car.Idx != me.Idx && OnTrack(session, car) && ahead is > 0 and < 0.5 && IsLapped(me, car)
                && (nearest is null || ahead < nearest.Value.Item2))
            {
                nearest = (car, ahead);
            }
        }
        return nearest;
    }

    /// <summary>The lapped car and the lapped cars straight after it on the road, each within the group gap of the one
    /// before; a car racing him (not lapped) ends the clump.</summary>
    private List<Car> Clump(Session session, Car me, Car first, double paceS)
    {
        var clump = new List<Car> { first };
        Car last = first;
        for (int i = 1; i < PassWatch.MaxGroup; i++)
        {
            Car? next = null;
            double nextLaps = 1;
            foreach (Car car in session.Cars.Values)
            {
                double ahead = AheadLaps(last, car);
                if (car.Idx != me.Idx && car.Idx != last.Idx && OnTrack(session, car) && ahead > 0 && ahead < nextLaps)
                {
                    (next, nextLaps) = (car, ahead);
                }
            }
            if (next is null || nextLaps * paceS > GroupGapS || !IsLapped(me, next))
            {
                break;
            }
            clump.Add(next);
            last = next;
        }
        return clump;
    }

    /// <summary>How far <paramref name="car"/> is ahead of <paramref name="from"/> on the road, 0 to 1 lap.</summary>
    private static double AheadLaps(Car from, Car car) => (((car.LapDist - from.LapDist) % 1) + 1) % 1;

    private static bool OnTrack(Session session, Car car) =>
        car.InFrame(session) && car.LapDist >= 0 && car.TrackSurface is TrackSurface.OnTrack or TrackSurface.OffTrack;

    /// <summary>At least half a lap behind him in the race (a lap down, ahead on the road).</summary>
    private static bool IsLapped(Car me, Car car) => car.RaceDistance <= me.RaceDistance - 0.5;
}
