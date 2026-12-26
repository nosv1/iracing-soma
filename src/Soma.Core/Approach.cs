namespace Soma;

/// <summary>A faster car, or a string of them, coming up behind him (his, 12-20, the Glen IMSA race: "just say faster class
/// approaching (regardless if they're lapping)", "cluster the lapping cars"). Placeholder wording.</summary>
/// <paramref name="SecondsBack"/>: the first of them. <paramref name="Cars"/>: how many, each within the group gap of the next.
/// <paramref name="ClassName"/>: their class as said ("prototype"); null for his own class, or more than one class.
internal sealed record ApproachFact(int SecondsBack, bool First, int CarIdx, int Cars, string? ClassName) : EventFact
{
    /// <summary>Something else was said since the last count, so a bare number would hang (his, 12-20: "3 seconds to
    /// approaching prototype").</summary>
    public bool Interrupted { get; init; }

    public override string ToSpeech()
    {
        string back = SecondsBack == 1 ? "1 second" : $"{SecondsBack} seconds";
        string who = (ClassName ?? "faster car") + (Cars > 1 ? "s" : "");
        if (First)
        {
            return $"{(Cars > 1 ? $"{Cars} {who}" : char.ToUpperInvariant(who[0]) + who[1..])} approaching, {back}";
        }
        return Interrupted ? $"{back} to approaching {who}" : back;
    }
}

/// <summary>
/// Faster cars approaching (his rules, 12-20). In a race: cars of other classes, lapping him or not (his own class is
/// <see cref="BlueFlagWatch"/>'s). In practice: any car. Faster: its typical lap against his (<see cref="PaceWindow"/>);
/// before both have one, its class's estimated lap (another class) or best against best (his own). Said when it gains
/// enough a lap to reach him within a lap, counted at <see cref="MarksS"/> as it closes. Cars each within
/// <see cref="GroupGapS"/> of the next are one call, with their number. On his out lap in practice
/// <see cref="HotLapWatch"/> speaks, and this only keeps count.
/// </summary>
internal sealed class ApproachWatch
{
    /// <summary>The lapping car's marks; set on the page.</summary>
    public static readonly IReadOnlyList<int> DefaultMarksS = [5, 3, 1];

    /// <summary>His, 12-20: "expand that cluster to 1.5 or 2 seconds for faster cars"; set on the page.</summary>
    public const double DefaultGroupGapS = 2;

    /// <summary>A car counted in isn't counted again for this long, as <see cref="BlueFlagWatch.QuietS"/>.</summary>
    public const double QuietS = BlueFlagWatch.QuietS;

    /// <summary>Rule 3: cars looked at and remembered (the field, at most).</summary>
    public const int MaxCars = 64;

    public IReadOnlyList<int> MarksS { get; set; } = DefaultMarksS;

    public double GroupGapS { get; set; } = DefaultGroupGapS;

    /// <summary>The lapping car's watch window (one setting): a car first seen inside it (a start, off pit road) isn't
    /// counted in until it has dropped out of it.</summary>
    public double WindowS { get; set; } = BlueFlagWatch.DefaultWindowS;

    private double ArmBeyondS => Math.Max(WindowS, MarksS.Max());

    private readonly HashSet<int> _armed = [];
    private readonly Dictionary<int, double> _countedAt = [];
    private int? _leadIdx;
    private double _gapS;
    private int _lowestSaid;
    private bool _named;
    private (int Cars, string? ClassName) _group;

    /// <summary>A car behind him on track: how far back, and what it gains on him a lap.</summary>
    private sealed record Coming(Car Car, double GapS, double GainS);

    public ApproachFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _countedAt.Clear(); // the session clock starts over: a car counted late in practice was quiet for as long into the race
        }
        if (session.PlayerCar is not { } me || MarksS.Count == 0 || !Applies(session, me))
        {
            _leadIdx = null;
            _armed.Clear(); // a caution, the pits: everyone is first seen again after it
            return null;
        }
        List<Coming> faster = Faster(session, me);
        foreach (Coming c in faster.Where(c => c.GapS > ArmBeyondS && _armed.Count < MaxCars))
        {
            _armed.Add(c.Car.Idx);
        }
        int lead = faster.FindIndex(c => _armed.Contains(c.Car.Idx));
        if (lead < 0 || faster[lead].GapS > ArmBeyondS)
        {
            _leadIdx = null;
            return null;
        }
        return Count(session, me, faster, lead);
    }

    private static bool Applies(Session session, Car me)
    {
        bool practice = session.SessionType is SessionType.Practice or SessionType.Unknown;
        return me is { LapDist: >= 0, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack }
            && !session.CautionOut && !session.Flags.HasFlag(SessionFlags.Checkered) && !session.Events.OfType<SessionChanged>().Any()
            && (practice || (session.IsRace && !session.BeforeStart));
    }

    /// <summary>The next mark the first car of the string has closed past, as its call; null most frames.</summary>
    private ApproachFact? Count(Session session, Car me, List<Coming> faster, int leadAt)
    {
        Coming lead = faster[leadAt];
        bool quiet = _countedAt.TryGetValue(lead.Car.Idx, out double at) && session.SessionTime - at < QuietS;
        bool sameApproach = _leadIdx is not null && (_leadIdx == lead.Car.Idx || (_named && quiet)); // the string's next car
        double before = sameApproach ? _gapS : double.MaxValue;
        if (!sameApproach)
        {
            (_named, _lowestSaid) = (false, int.MaxValue);
        }
        (_leadIdx, _gapS) = (lead.Car.Idx, lead.GapS);
        int? mark = MarksS.Where(m => before > m && lead.GapS <= m && m < _lowestSaid).Select(m => (int?)m).Min();
        if (mark is not { } passed || lead.GapS > lead.GainS || (!_named && quiet))
        {
            return null;
        }
        bool first = !_named;
        (_named, _lowestSaid) = (true, passed);
        if (first)
        {
            NameGroup(session, me, faster, leadAt);
        }
        bool hotLapSpeaks = !session.IsRace && me.OnOutLap;
        return hotLapSpeaks ? null : new ApproachFact(passed, first, lead.Car.Idx, _group.Cars, _group.ClassName);
    }

    /// <summary>The string from the first car back, each within the group gap of the one ahead of it; all counted in.</summary>
    private void NameGroup(Session session, Car me, List<Coming> faster, int leadAt)
    {
        var cars = new List<Car> { faster[leadAt].Car };
        for (int i = leadAt + 1; i < faster.Count && faster[i].GapS - faster[i - 1].GapS <= GroupGapS; i++)
        {
            cars.Add(faster[i].Car);
        }
        if (_countedAt.Count + cars.Count > MaxCars)
        {
            _countedAt.Clear();
        }
        foreach (Car car in cars)
        {
            _countedAt[car.Idx] = session.SessionTime;
        }
        bool oneClass = !cars[0].SameClass(me) && cars.TrueForAll(c => c.SameClass(cars[0]));
        _group = (cars.Count, oneClass ? session.ClassNounOf(cars[0].Idx) : null);
    }

    /// <summary>The faster cars behind him on track (within half a lap), nearest first.</summary>
    private static List<Coming> Faster(Session session, Car me)
    {
        var coming = new List<Coming>();
        foreach (Car car in session.OnRoad.Take(MaxCars))
        {
            if (car.Idx == me.Idx || !car.InFrame(session) || (session.IsRace && car.SameClass(me)) || car.ClassId == Car.NoClass
                || car.OnPitRoad || car.TrackSurface is not (TrackSurface.OnTrack or TrackSurface.OffTrack)
                || GainS(session, me, car) is not > 0 || BackS(session, me, car) is not { } back)
            {
                continue;
            }
            coming.Add(new Coming(car, back, GainS(session, me, car)!.Value));
        }
        coming.Sort((a, b) => a.GapS.CompareTo(b.GapS));
        return coming;
    }

    /// <summary>What a car gains on him a lap, seconds; null when there's nothing to compare yet.</summary>
    private static double? GainS(Session session, Car me, Car car)
    {
        if (session.PaceWindow.TypicalVersus(me, car, session.SessionNum) is { } typical)
        {
            return typical;
        }
        return car.SameClass(me)
            ? me.BestLap(session.SessionNum)?.LapTimeS - car.BestLap(session.SessionNum)?.LapTimeS
            : session.ClassLapS(me) - session.ClassLapS(car);
    }

    /// <summary>Seconds a car is behind him on the road at its own typical lap (before it has one, its class's); null when
    /// it isn't within half a lap behind, or no lap is known.</summary>
    public static double? BackS(Session session, Car me, Car car)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(car);
        double laps = (((me.LapDist - car.LapDist) % 1) + 1) % 1;
        double? lapS = session.PaceWindow.TypicalS(car, session.SessionNum) ?? session.ClassLapS(car) ?? BlueFlagWatch.Pace(session, car);
        return me.LapDist < 0 || car.LapDist < 0 || laps >= 0.5 ? null : laps * lapS;
    }
}
