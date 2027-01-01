namespace Soma;

/// <summary>A car of his class lapping him, counted in (Chris, 12-09: "a blue flag warning with the gap behind as
/// it's decreasing"; other classes are <see cref="ApproachWatch"/>'s since 12-20, his). The nearest cars behind him on track that
/// are a lap or more ahead in the race, counted by <see cref="ClosingCount"/> as faster cars are (his, 12-28): its gap said as it
/// passes each mark, a string of them one call. Before iRacing's own blue flag, which isn't said (12-28, his: "we're already
/// tracking blue flags").</summary>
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

    /// <summary>The next count; null most frames. <paramref name="rejoining"/>: the rejoin call is running (12-28, his: no
    /// lapping calls "while I'm being told to wait").</summary>
    public BlueFact? Update(Session session, bool rejoining = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        bool stopped = !session.IsRace || session.Flags.HasFlag(SessionFlags.Checkered) || session.CautionOut;
        if (stopped || rejoining || me is not { LapDist: >= 0, OnPitRoad: false, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack })
        {
            _count.Pause(countCloseAfter: !stopped && (rejoining || ClosingCount.InPits(me)));
            return null;
        }
        if (_count.Step(session, Lappers(session, me)) is not { } counted)
        {
            return null;
        }
        Car lead = counted.Cars[0];
        return new BlueFact(lead.Position, counted.Mark, counted.First, lead.Idx, counted.Cars.Count);
    }

    /// <summary>A car of his class on track (off pit road, not stopped or crawling, as the faster cars), at least half a lap ahead in the race. A car missing from this frame isn't there
    /// (12-12 Michigan: a car from an earlier race, still held by the running Soma, sat frozen past turn 4 a lap "up": "P37
    /// lapping you, 1 second back" every other lap).</summary>
    private static bool IsLapper(Session session, Car me, Car car) =>
        car.Idx != me.Idx && car.SameClass(me) && car.InFrame(session) && car.LapDist >= 0 && !car.OnPitRoad
            && car.TrackSurface is TrackSurface.OnTrack or TrackSurface.OffTrack && !car.Crawling(session.TrackLengthM)
            && car.RaceDistance >= me.RaceDistance + 0.5;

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
