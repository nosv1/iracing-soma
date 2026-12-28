namespace Soma;

/// <summary>A car of his class lapping him, counted in (Chris, 12-09: "a blue flag warning with the gap behind as
/// it's decreasing"; other classes are <see cref="ApproachWatch"/>'s since 12-20, his). The nearest cars behind him on track that
/// are a lap or more ahead in the race, counted by <see cref="ClosingCount"/> as faster cars are (his, 12-28): its gap said as it
/// passes each mark, a string of them one call. Before iRacing's own blue flag.</summary>
internal sealed class BlueFlagWatch
{
    /// <summary>Marks in seconds behind (Claude's, like gridding).</summary>
    public static readonly IReadOnlyList<int> MarksS = [5, 3, 1];

    /// <summary>Default window, seconds behind (12-09).</summary>
    public const double DefaultWindowS = 8;

    /// <summary>Lappers each this close to the next are one call (12-28, his: "a group of cars lapping me"; the faster cars'
    /// 2 s). Set on the page.</summary>
    public const double DefaultGroupGapS = ApproachWatch.DefaultGroupGapS;

    private readonly ClosingCount _count = new(MarksS, DefaultWindowS, DefaultGroupGapS);

    /// <summary>The watch window (Chris, 12-09 after Pocono), as <see cref="ClosingCount.WindowS"/>. Set on the page.</summary>
    public double WindowS { get => _count.WindowS; set => _count.WindowS = value; }

    public double GroupGapS { get => _count.GroupGapS; set => _count.GroupGapS = value; }

    public BlueFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        bool stopped = !session.IsRace || session.Flags.HasFlag(SessionFlags.Checkered) || session.CautionOut;
        if (stopped || me is not { LapDist: >= 0, OnPitRoad: false, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack })
        {
            _count.Pause(onPitRoad: !stopped && ClosingCount.InPits(me));
            return null;
        }
        if (_count.Step(session, Lappers(session, me)) is not { } counted)
        {
            return null;
        }
        Car lead = counted.Cars[0];
        return new BlueFact(lead.Position, counted.Mark, counted.First, lead.Idx, counted.Cars.Count);
    }

    /// <summary>iRacing's blue flag is worth saying (his, 12-20: "only call blue flag when it's the same class"): always with
    /// one class; with more, only when a car of his class, a lap up, is within <see cref="FlagWithinS"/> behind him.</summary>
    public static bool IsOwnClassFlag(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return !session.IsMulticlass || session.PlayerCar is not { LapDist: >= 0 } me
            || session.Cars.Values.Any(car => IsLapper(session, me, car) && ClosingCount.BackS(session, me, car) <= FlagWithinS);
    }

    /// <summary>How far back a car can be when iRacing waves the blue flag for it: nearly all of 98 at the Glen 12-20 came with
    /// a car a lap up 0.7 to 2 s back.</summary>
    public const double FlagWithinS = 3;

    /// <summary>A car of his class on track (off pit road, as the faster cars), at least half a lap ahead in the race. A car missing from this frame isn't there
    /// (12-12 Michigan: a car from an earlier race, still held by the running Soma, sat frozen past turn 4 a lap "up": "P37
    /// lapping you, 1 second back" every other lap).</summary>
    private static bool IsLapper(Session session, Car me, Car car) =>
        car.Idx != me.Idx && car.SameClass(me) && car.InFrame(session) && car.LapDist >= 0 && !car.OnPitRoad
            && car.TrackSurface is TrackSurface.OnTrack or TrackSurface.OffTrack && car.RaceDistance >= me.RaceDistance + 0.5;

    /// <summary>The cars lapping him within half a lap behind, nearest first.</summary>
    private static List<Closing> Lappers(Session session, Car me)
    {
        var lappers = new List<Closing>();
        foreach (Car car in session.Cars.Values.Take(ClosingCount.MaxCars))
        {
            if (IsLapper(session, me, car) && ClosingCount.BackS(session, me, car) is { } back)
            {
                lappers.Add(new Closing(car, back, double.PositiveInfinity));
            }
        }
        lappers.Sort((a, b) => a.GapS.CompareTo(b.GapS));
        return lappers;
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
