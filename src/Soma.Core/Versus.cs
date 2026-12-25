namespace Soma;

/// <summary>A lap of one car as two drivers are compared (12-25): when it ended on the session's clock, and what kind it was.</summary>
internal sealed record VersusLap(int Lap, double AtS, double? TimeS, bool PitRoad, bool Caution, int StintLap)
{
    /// <summary>Says something about pace: timed, green, off pit road, not a run's first lap (the start, an out lap).</summary>
    public bool Pace => TimeS > 0 && !PitRoad && !Caution && StintLap >= 2;
}

/// <summary>One of his laps beside the lap the other driver was on. <paramref name="GapS"/>: his time less theirs, + = he was slower;
/// null unless both are <see cref="VersusLap.Pace"/>.</summary>
internal sealed record VersusRow(int Lap, VersusLap? Theirs, double? GapS);

/// <summary>A visit to the pits: when he went in and came out on the session's clock, the lap he went in on, and how long he stood in his
/// box.</summary>
internal sealed record VersusStop(int Lap, double InS, double OutS, double StoppedS)
{
    /// <summary>Under this he didn't stop: through the pits, or a pause in the lane.</summary>
    public const double MinStoppedS = 2;

    public bool Real => StoppedS >= MinStoppedS;
}

/// <summary>A stint of his, or a third of a session without a stop: each driver's median pace lap in it, and how many it's the median of.</summary>
internal sealed record VersusPart(int FromLap, int ToLap, double? MineS, int MineLaps, double? TheirsS, int TheirLaps)
{
    /// <summary>+ = he was slower.</summary>
    public double? GapS => MineS - TheirsS;

    /// <summary>The laps the other driver stopped on with pace laps both before and after it in this part: two sets of fuel in one median.</summary>
    public IReadOnlyList<int> TheirStops { get; init; } = [];
}

/// <summary>His session in parts (his, 12-25: "sections when there's pit stops, split them by pit stop ... when there's not pit stops,
/// split them by thirds"). <paramref name="LeftOut"/>: stints past the ones shown, the shortest.</summary>
internal sealed record VersusSplit(bool ByStop, IReadOnlyList<VersusPart> Parts, int LeftOut);

/// <summary>
/// His laps against another driver's (his, 12-25: "how these paces change during the race, me compared to them"). Laps are matched by
/// the moment, not the number: beside each of his is the lap the other driver was on for most of it, so both have the same track, weather
/// and caution. By number, a driver a lap down is compared with a lap run a lap time earlier, and a caution falls on different laps.
/// The medians don't use the matching: each driver's own laps in the same stretch of the clock.
/// </summary>
internal static class Versus
{
    /// <summary>Pace laps a median needs.</summary>
    public const int MinLaps = 3;

    /// <summary>His laps before the session is split in thirds.</summary>
    public const int MinToSplit = 9;

    /// <summary>His laps in order, each with theirs. The other driver's lap must cover at least half of his.</summary>
    public static List<VersusRow> Rows(IReadOnlyList<VersusLap> mine, IReadOnlyList<VersusLap> theirs)
    {
        ArgumentNullException.ThrowIfNull(mine);
        ArgumentNullException.ThrowIfNull(theirs);
        var rows = new List<VersusRow>();
        int first = 0; // theirs that ended before his lap began are behind us
        for (int i = 0; i < Math.Min(mine.Count, Debrief.MaxLaps); i++)
        {
            double from = StartOf(mine, i), to = mine[i].AtS;
            while (first < theirs.Count && theirs[first].AtS <= from)
            {
                first++;
            }
            VersusLap? most = null;
            double covered = (to - from) / 2;
            for (int k = first; k < theirs.Count && StartOf(theirs, k) < to; k++)
            {
                double both = Math.Min(to, theirs[k].AtS) - Math.Max(from, StartOf(theirs, k));
                if (both > 0 && both >= covered)
                {
                    (most, covered) = (theirs[k], both);
                }
            }
            rows.Add(new VersusRow(mine[i].Lap, most, mine[i].Pace && most is { Pace: true } ? mine[i].TimeS - most.TimeS : null));
        }
        return rows;
    }

    /// <summary>Rule 3: stints shown; a practice can have more.</summary>
    public const int MaxParts = 8;

    /// <summary>His stints, split at his stops; without one, thirds of his laps (under <see cref="MinToSplit"/> of them, one part).</summary>
    public static VersusSplit Split(IReadOnlyList<VersusLap> mine, IReadOnlyList<VersusLap> theirs,
        IReadOnlyList<VersusStop> myStops, IReadOnlyList<VersusStop> theirStops)
    {
        ArgumentNullException.ThrowIfNull(mine);
        ArgumentNullException.ThrowIfNull(theirs);
        ArgumentNullException.ThrowIfNull(myStops);
        ArgumentNullException.ThrowIfNull(theirStops);
        List<(int First, int Last)> stints = Stints(mine, myStops);
        bool byStop = stints.Count > 1;
        List<VersusPart> parts = [.. (byStop ? stints : Thirds(mine.Count)).Select(s => Part(mine, theirs, theirStops, s.First, s.Last))];
        HashSet<VersusPart> shown = [.. parts.OrderByDescending(p => p.MineLaps).Take(MaxParts)];
        return new VersusSplit(byStop, [.. parts.Where(shown.Contains)], parts.Count - shown.Count);
    }

    /// <summary>Laps off pit road between two stops, first and last of each stint. Two stops with no lap between them are one break, and
    /// a trip through the pits without stopping is none. Before the end of his first lap it's the grid, not a stop: he waits for the
    /// start in his box.</summary>
    private static List<(int First, int Last)> Stints(IReadOnlyList<VersusLap> mine, IReadOnlyList<VersusStop> stops)
    {
        List<VersusStop> real = [.. stops.Where(s => s.Real && mine.Count > 0 && s.InS >= mine[0].AtS).Take(Debrief.MaxLaps)];
        var stints = new List<(int First, int Last)>();
        int? first = null;
        int last = 0;
        for (int i = 0; i < Math.Min(mine.Count, Debrief.MaxLaps); i++)
        {
            double from = StartOf(mine, i), to = mine[i].AtS;
            if (real.Exists(s => s.InS < to && s.OutS > from))
            {
                if (first is { } began)
                {
                    stints.Add((began, last));
                }
                first = null;
            }
            else if (!mine[i].PitRoad)
            {
                (first, last) = (first ?? i, i);
            }
        }
        if (first is { } open)
        {
            stints.Add((open, last));
        }
        return stints;
    }

    private static List<(int First, int Last)> Thirds(int laps)
    {
        int parts = laps >= MinToSplit ? 3 : Math.Min(laps, 1);
        return [.. Enumerable.Range(0, parts).Select(p => (p * laps / parts, ((p + 1) * laps / parts) - 1))];
    }

    private static VersusPart Part(IReadOnlyList<VersusLap> mine, IReadOnlyList<VersusLap> theirs, IReadOnlyList<VersusStop> theirStops, int first, int last)
    {
        double from = StartOf(mine, first), to = mine[last].AtS;
        List<VersusLap> his = PaceLaps(mine, from, to), others = PaceLaps(theirs, from, to);
        return new VersusPart(mine[first].Lap, mine[last].Lap, Median(his), his.Count, Median(others), others.Count)
        {
            TheirStops = [.. theirStops.Where(s => s.Real && others.Exists(l => l.AtS <= s.InS) && others.Exists(l => l.AtS >= s.OutS)).Select(s => s.Lap).Distinct()],
        };
    }

    private static double? Median(List<VersusLap> laps) => laps.Count >= MinLaps ? Briefing.Median([.. laps.Select(l => l.TimeS!.Value)]) : null;

    /// <summary>The pace laps with their middle in a stretch of the clock.</summary>
    private static List<VersusLap> PaceLaps(IReadOnlyList<VersusLap> laps, double from, double to) =>
        [.. laps.Take(Debrief.MaxLaps).Where((l, i) => l.Pace && (StartOf(laps, i) + l.AtS) / 2 is var middle && middle > from && middle <= to)];

    /// <summary>When a lap began: its end less its time, else the lap before's end.</summary>
    private static double StartOf(IReadOnlyList<VersusLap> laps, int i) =>
        laps[i].TimeS is > 0 and { } time ? laps[i].AtS - time : i > 0 ? laps[i - 1].AtS : laps[i].AtS;
}
