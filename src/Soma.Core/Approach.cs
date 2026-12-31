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
/// enough a lap to reach him within a lap, counted at <see cref="MarksS"/> as it closes, by <see cref="ClosingCount"/> (the
/// nearest car, strings of them as one call, the window). On his out lap in practice
/// <see cref="HotLapWatch"/> speaks, and this only keeps count.
/// </summary>
internal sealed class ApproachWatch
{
    /// <summary>The lapping car's marks; set on the page.</summary>
    public static readonly IReadOnlyList<int> DefaultMarksS = [5, 3, 1];

    /// <summary>His, 12-20: "expand that cluster to 1.5 or 2 seconds for faster cars"; set on the page.</summary>
    public const double DefaultGroupGapS = 2;

    /// <summary>Rule 3: cars looked at (the field, at most).</summary>
    public const int MaxCars = ClosingCount.MaxCars;

    private readonly ClosingCount _count = new(DefaultMarksS, BlueFlagWatch.DefaultWindowS, DefaultGroupGapS);

    public IReadOnlyList<int> MarksS { get => _count.MarksS; set => _count.MarksS = value; }

    public double GroupGapS { get => _count.GroupGapS; set => _count.GroupGapS = value; }

    /// <summary>The lapping car's watch window (one setting), as <see cref="ClosingCount.WindowS"/>.</summary>
    public double WindowS { get => _count.WindowS; set => _count.WindowS = value; }

    /// <summary>The next count; null most frames. <paramref name="rejoining"/>: the rejoin call is running (12-28, his).</summary>
    public ApproachFact? Update(Session session, bool rejoining = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (rejoining || session.PlayerCar is not { } me || !Applies(session, me))
        {
            _count.Pause(countCloseAfter: !Stopped(session) && (rejoining || ClosingCount.InPits(session.PlayerCar)));
            return null;
        }
        if (_count.Step(session, Faster(session, me)) is not { } counted)
        {
            return null;
        }
        Car lead = counted.Cars[0];
        bool oneClass = !lead.SameClass(me) && counted.Cars.All(c => c.SameClass(lead));
        bool hotLapSpeaks = !session.IsRace && me.OnOutLap;
        return hotLapSpeaks ? null
            : new ApproachFact(counted.Mark, counted.First, lead.Idx, counted.Cars.Count, oneClass ? session.ClassNounOf(lead.Idx) : null);
    }

    /// <summary>The count stops for the race: a caution, the flag, a new session, the start.</summary>
    private static bool Stopped(Session session) =>
        session.CautionOut || session.Flags.HasFlag(SessionFlags.Checkered) || session.Events.OfType<SessionChanged>().Any()
            || (session.IsRace && session.BeforeStart);

    private static bool Applies(Session session, Car me)
    {
        bool practice = session.SessionType is SessionType.Practice or SessionType.Unknown;
        return me is { LapDist: >= 0, OnPitRoad: false, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack } && !Stopped(session)
            && (practice || session.IsRace);
    }

    /// <summary>The faster cars behind him on track (within half a lap), nearest first; not one stopped or crawling (<see cref="Car.Crawling"/>).</summary>
    private static List<Closing> Faster(Session session, Car me)
    {
        var coming = new List<Closing>();
        foreach (Car car in session.OnRoad.Take(MaxCars))
        {
            if (car.Idx == me.Idx || !car.InFrame(session) || (session.IsRace && car.SameClass(me)) || car.ClassId == Car.NoClass
                || car.OnPitRoad || car.TrackSurface is not (TrackSurface.OnTrack or TrackSurface.OffTrack) || car.Crawling(session.TrackLengthM)
                || GainS(session, me, car) is not > 0 || ClosingCount.BackS(session, me, car) is not { } back)
            {
                continue;
            }
            coming.Add(new Closing(car, back, GainS(session, me, car)!.Value));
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
}
