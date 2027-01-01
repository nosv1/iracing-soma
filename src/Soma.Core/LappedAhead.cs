namespace Soma;

/// <summary>Catching a car he's lapping (Chris, 12-12: "if I'm catching a guy that isn't for position, I need that heads
/// up" at 3 s; a clump is one call, like the P4 to P6 group: "next 3 cars are blue flags"). The nearest car ahead of him
/// on track (within half a lap) that is at least half a lap behind him in the race; said once as its gap, at his pace,
/// closes past the mark. A car first seen inside the mark after a restart isn't said; off pit road it is, at once (12-28, his:
/// "if I come out of pits and there's a lapped car within 3 seconds, I need that call"), and so is a car that comes out of
/// the pits inside it ahead of him (01-01, the sweep after Motegi's prototypes out of the pits behind him, never said).</summary>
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

    private int? _carIdx;
    private double _gapS;
    /// <summary>He's been in the pits since a car was last looked at: the first one ahead is said even inside the mark.</summary>
    private bool _fromPits;
    private readonly QuietCars _said = new(QuietS);

    public LappedAheadFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        bool stopped = !session.IsRace || session.BeforeStart || session.Flags.HasFlag(SessionFlags.Checkered) || session.CautionOut;
        _fromPits = !stopped && (_fromPits || ClosingCount.InPits(me));
        if (stopped || me is not { LapDist: >= 0, OnPitRoad: false, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack }
            || BlueFlagWatch.Pace(session, me) is not { } paceS || Nearest(session, me) is not { } lapped)
        {
            _carIdx = null;
            return null;
        }
        double gapS = lapped.Laps * paceS;
        // First seen this frame: no crossing, unless he's just come off pit road.
        bool justOut = _fromPits || lapped.Car.JustOutOfPits(session.SessionTime, ClosingCount.OutOfPitsS);
        double before = _carIdx == lapped.Car.Idx ? _gapS : justOut ? double.MaxValue : 0;
        _fromPits = false;
        _carIdx = lapped.Car.Idx;
        _gapS = gapS;
        if (before <= MarkS || gapS > MarkS
            || _said.IsQuiet(session, lapped.Car.Idx))
        {
            return null;
        }
        if (!lapped.Car.SameClass(me))
        {
            // Another class: awareness only, no place or gap (12-13, his: "next car is a X").
            _said.Said(session, lapped.Car.Idx);
            return new LappedAheadFact(1, MarkS, [], lapped.Car.Idx) { OtherClass = session.ClassNameOf(lapped.Car.Idx) };
        }
        List<Car> clump = Clump(session, me, lapped.Car, paceS);
        // Only cars behind a blue flag car can be held up by it (12-12, his): the clump ends at the last lapped car.
        int last = clump.FindLastIndex(c => IsLapped(me, c)); // 0 at least: the clump starts from a lapped car
        clump.RemoveRange(last + 1, clump.Count - last - 1);
        List<Car> lappedCars = [.. clump.Where(c => IsLapped(me, c))];
        foreach (Car car in lappedCars)
        {
            _said.Said(session, car.Idx);
        }
        int[] racing = [.. clump.Where(c => !IsLapped(me, c) && c.SameClass(me)).Select(c => c.Position).Order()];
        return new LappedAheadFact(lappedCars.Count, MarkS, racing, lapped.Car.Idx);
    }

    /// <summary>A car of another class he's really catching (12-15, his): its last green lap is slower than his typical
    /// one (a pit lap isn't green). The gap alone isn't catching: a GTP that had just lapped him was held up by the GT3
    /// ahead and called. Before it has a lap, its class's estimated lap against his class's; unknown, not slower.</summary>
    private static bool Slower(Session session, Car me, Car car)
    {
        double? typical = session.PaceWindow.TypicalS(me, session.SessionNum) ?? BlueFlagWatch.Pace(session, me);
        if (LastGreenLapS(session, car) is { } its && typical is { } mine)
        {
            return its > mine;
        }
        return session.ClassLapS(car) is { } theirs && session.ClassLapS(me) is { } ours && theirs > ours;
    }

    private static double? LastGreenLapS(Session session, Car car) =>
        car.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps)
            ? laps.Values.Where(l => l.Green && l.LapTimeS is > 0).MaxBy(l => l.LapNumber)?.LapTimeS : null;

    /// <summary>The nearest car ahead on the road he's lapping, or of another class and slower (12-13, 12-15), and how far
    /// ahead (laps).</summary>
    private static (Car Car, double Laps)? Nearest(Session session, Car me)
    {
        (Car, double)? nearest = null;
        foreach (Car car in session.Cars.Values)
        {
            double ahead = AheadLaps(me, car);
            if (car.Idx != me.Idx && OnTrack(session, car) && ahead is > 0 and < 0.5 && (car.SameClass(me) ? IsLapped(me, car) : Slower(session, me, car))
                && (nearest is null || ahead < nearest.Value.Item2))
            {
                nearest = (car, ahead);
            }
        }
        return nearest;
    }

    /// <summary>The cars on the road from him to the clump's far end: every car between him and the lapped car (12-13
    /// Southern National: P1 1.05 s short of the lapped car, past the group gap, was left out of "Blue flag car ahead";
    /// his flag), then on past it each within the group gap of the next (12-12 Charlotte: the leader, side by side with
    /// the first lapped car and a hair nearer him, was left out of "next 3 cars are blue flags"; his call: name the cars
    /// he's racing, "P1 in with 3 blue flags").</summary>
    private List<Car> Clump(Session session, Car me, Car first, double paceS)
    {
        var clump = new List<Car> { first };
        for (Car edge = first; clump.Count < PassWatch.MaxGroup && Neighbour(session, me, edge, paceS, ahead: false) is { } prev; edge = prev)
        {
            clump.Insert(0, prev);
        }
        for (Car edge = first; clump.Count < PassWatch.MaxGroup && Neighbour(session, me, edge, paceS, ahead: true) is { } next; edge = next)
        {
            clump.Add(next);
        }
        return clump;
    }

    /// <summary>The nearest car on the road ahead of <paramref name="from"/> within the group gap, or behind it and still
    /// ahead of him at any gap.</summary>
    private Car? Neighbour(Session session, Car me, Car from, double paceS, bool ahead)
    {
        Car? best = null;
        double bestLaps = 1;
        double fromAheadOfMe = AheadLaps(me, from);
        foreach (Car car in session.Cars.Values)
        {
            if (car.Idx == me.Idx || car.Idx == from.Idx || !OnTrack(session, car)
                || (!ahead && AheadLaps(me, car) >= fromAheadOfMe))
            {
                continue;
            }
            double laps = ahead ? AheadLaps(from, car) : AheadLaps(car, from);
            if (laps > 0 && laps < bestLaps)
            {
                (best, bestLaps) = (car, laps);
            }
        }
        return best is not null && (!ahead || bestLaps * paceS <= GroupGapS) ? best : null;
    }

    /// <summary>How far <paramref name="car"/> is ahead of <paramref name="from"/> on the road, 0 to 1 lap.</summary>
    private static double AheadLaps(Car from, Car car) => (((car.LapDist - from.LapDist) % 1) + 1) % 1;

    private static bool OnTrack(Session session, Car car) =>
        car.InFrame(session) && car.LapDist >= 0 && car.TrackSurface is TrackSurface.OnTrack or TrackSurface.OffTrack;

    /// <summary>At least half a lap behind him in the race (a lap down, ahead on the road).</summary>
    private static bool IsLapped(Car me, Car car) => car.RaceDistance <= me.RaceDistance - 0.5;
}
