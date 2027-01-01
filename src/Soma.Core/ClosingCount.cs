namespace Soma;

/// <summary>A car behind him on the road: how far back, and what it gains on him a lap (<see cref="double.PositiveInfinity"/>
/// for a car lapping him: it's coming whatever it gains).</summary>
internal sealed record Closing(Car Car, double GapS, double GainS);

/// <summary>What the count says this frame: the mark the first car closed past, whether the string is named with it, and the
/// string, first car first.</summary>
internal sealed record Counted(int Mark, bool First, IReadOnlyList<Car> Cars);

/// <summary>
/// The count of cars closing on him from behind, one way for both of its calls (his, 12-28: lappers of his class "the same or
/// similar logic of faster cars approaching"): <see cref="ApproachWatch"/> and <see cref="BlueFlagWatch"/> each pick their cars
/// and say the result their own way.
/// <list type="bullet">
/// <item>Only the nearest car is counted; one farther back waits until it's the nearest (12-28, Road America: two lappers sat
/// 1 to 2 s behind him while one 5 s back was named, "I thought would be lapping me before him").</item>
/// <item>Cars each within <see cref="GroupGapS"/> of the next are one call, with their number (12-20, 12-28).</item>
/// <item>Each mark is said once an approach, as the gap falls past it; the approach ends when the car drops out of the window
/// (12-28, his: "once per car, until that number changes"). A car named isn't named again for <see cref="QuietS"/>.</item>
/// <item>A car first counted already inside the marks is said at its gap now, whole seconds, then the marks below it (12-28,
/// his: not "5 seconds" at 3 s and "3 seconds" 0.2 s later; as a cut-off count is said again).</item>
/// <item>A car first seen inside the window isn't counted until it has dropped out (12-09 Pocono, a restart beside the
/// leaders), except one just out of the pits (<see cref="OutOfPitsS"/>): it's counted at once, at its gap (01-01 Motegi: two
/// prototypes left the pits 2 s behind him, sat there a lap and passed, never said; his: "no faster cars approaching came
/// through"). Off pit road, and back up to speed after a spin or an off, the cars already close are counted at once (12-28,
/// his: "once I get rejoined, then we can resume the racing state").</item>
/// </list>
/// </summary>
internal sealed class ClosingCount
{
    /// <summary>A car named isn't named again for this long (12-09: P14 and he swapped places three times in two minutes after
    /// his long repair).</summary>
    public const double QuietS = 60;

    /// <summary>Rule 3: cars looked at and remembered (the field, at most).</summary>
    public const int MaxCars = QuietCars.MaxCars;

    public ClosingCount(IReadOnlyList<int> marksS, double windowS, double groupGapS)
    {
        (MarksS, WindowS, GroupGapS) = (marksS, windowS, groupGapS);
    }

    /// <summary>Seconds behind each mark is said at, any order.</summary>
    public IReadOnlyList<int> MarksS { get; set; }

    /// <summary>The watch window: a car beyond it isn't coming yet, and an approach ends when its car drops back out.</summary>
    public double WindowS { get; set; }

    /// <summary>Cars each this close to the next are one call; 0: a call each.</summary>
    public double GroupGapS { get; set; }

    private double ArmBeyondS => MarksS.Count == 0 ? WindowS : Math.Max(WindowS, MarksS.Max());

    /// <summary>Cars seen beyond the window since a start or caution, or behind him as he came off pit road: only these are counted.</summary>
    private readonly HashSet<int> _armed = [];

    /// <summary>A car that left pit road this recently is counted though first seen inside the window (01-01: car 4 at Motegi
    /// left the pits 2.2 s behind him at 447 s; car 3 was the nearest 12 s after it left).</summary>
    public const double OutOfPitsS = 30;

    /// <summary>When each car last left pit road (session time); at most <see cref="MaxCars"/>.</summary>
    private readonly Dictionary<int, double> _outOfPitsAt = [];
    private readonly QuietCars _counted = new(QuietS);
    private int? _leadIdx;
    private double _gapS;
    private int _lowestSaid;
    private bool _named;
    private bool _countClose;
    /// <summary>The string as it was named, for the counts after.</summary>
    private List<Car> _group = [];

    /// <summary>Nothing is counted this frame. <paramref name="countCloseAfter"/>: he's in the pits or rejoining, so whoever is
    /// behind him when it's over is counted at once; otherwise (a caution, the flag, a new session) everyone is first seen
    /// again after it.</summary>
    public void Pause(bool countCloseAfter)
    {
        _leadIdx = null;
        _countClose = countCloseAfter;
        if (!countCloseAfter)
        {
            _armed.Clear();
            _outOfPitsAt.Clear(); // a new session's clock starts over; a car that pitted under the caution waits like the rest
        }
    }

    /// <summary>He's in the pits: on pit road, in his stall, or on the blend line off it (12-28 Road America: off pit road at
    /// 6060 s and still approaching the pits for that frame).</summary>
    public static bool InPits(Car? me) =>
        me is { OnPitRoad: true } or { TrackSurface: TrackSurface.InPitStall or TrackSurface.ApproachingPits };

    /// <summary>The next mark the first car of the string has closed past; null most frames. <paramref name="behind"/>: the
    /// cars this count is about, nearest first.</summary>
    public Counted? Step(Session session, IReadOnlyList<Closing> behind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(behind);
        NoteOutOfPits(session);
        foreach (Closing c in behind.Where(c => (_countClose || c.GapS > ArmBeyondS || JustOutOfPits(session, c.Car)) && _armed.Count < MaxCars))
        {
            _armed.Add(c.Car.Idx);
        }
        _countClose = false;
        if (MarksS.Count == 0 || behind.Count == 0 || !_armed.Contains(behind[0].Car.Idx) || behind[0].GapS > ArmBeyondS)
        {
            _leadIdx = null;
            return null;
        }
        return Count(session, behind);
    }

    /// <summary>The cars that left pit road this frame.</summary>
    private void NoteOutOfPits(Session session)
    {
        foreach (Car car in session.Cars.Values.Take(MaxCars).Where(c => c.Events.Contains(CarEvent.LeftPitRoad)))
        {
            if (_outOfPitsAt.Count < MaxCars || _outOfPitsAt.ContainsKey(car.Idx))
            {
                _outOfPitsAt[car.Idx] = session.SessionTime;
            }
        }
    }

    private bool JustOutOfPits(Session session, Car car) =>
        _outOfPitsAt.TryGetValue(car.Idx, out double at) && session.SessionTime - at is >= 0 and <= OutOfPitsS;

    private Counted? Count(Session session, IReadOnlyList<Closing> behind)
    {
        Closing lead = behind[0];
        bool quiet = _counted.IsQuiet(session, lead.Car.Idx);
        bool sameApproach = _leadIdx is not null && (_leadIdx == lead.Car.Idx || (_named && quiet)); // the string's next car
        double before = sameApproach ? _gapS : double.MaxValue;
        if (!sameApproach)
        {
            (_named, _lowestSaid) = (false, int.MaxValue);
        }
        (_leadIdx, _gapS) = (lead.Car.Idx, lead.GapS);
        int? mark = before == double.MaxValue && lead.GapS <= MarksS.Max()
            ? Math.Max(1, (int)Math.Round(lead.GapS, MidpointRounding.AwayFromZero))
            : MarksS.Where(m => before > m && lead.GapS <= m && m < _lowestSaid).Select(m => (int?)m).Min();
        if (mark is not { } passed || lead.GapS > lead.GainS || (!_named && quiet))
        {
            return null;
        }
        bool first = !_named;
        (_named, _lowestSaid) = (true, passed);
        if (first)
        {
            _group = Group(behind);
            _group.ForEach(car => _counted.Said(session, car.Idx));
        }
        return new Counted(passed, first, _group);
    }

    /// <summary>The string from the first car back, each within the group gap of the one ahead of it.</summary>
    private List<Car> Group(IReadOnlyList<Closing> behind)
    {
        List<Car> cars = [behind[0].Car];
        for (int i = 1; i < behind.Count && behind[i].GapS - behind[i - 1].GapS <= GroupGapS; i++)
        {
            cars.Add(behind[i].Car);
        }
        return cars;
    }

    /// <summary>Seconds a car is behind him on the road at its own typical lap (before it has one, its class's, then its last, then
    /// his own: a car Soma hasn't timed yet);
    /// null when it isn't within half a lap behind, or no lap is known.</summary>
    public static double? BackS(Session session, Car me, Car car)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(car);
        double laps = (((me.LapDist - car.LapDist) % 1) + 1) % 1;
        double? lapS = session.PaceWindow.TypicalS(car, session.SessionNum) ?? session.ClassLapS(car) ?? BlueFlagWatch.Pace(session, car)
            ?? BlueFlagWatch.Pace(session, me);
        return me.LapDist < 0 || car.LapDist < 0 || laps >= 0.5 ? null : laps * lapS;
    }
}
