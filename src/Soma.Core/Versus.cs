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

/// <summary>A third of the session (or all of a short one): each driver's median pace lap in it, and how many it's the median of.</summary>
internal sealed record VersusPart(int FromLap, int ToLap, double? MineS, int MineLaps, double? TheirsS, int TheirLaps)
{
    /// <summary>+ = he was slower.</summary>
    public double? GapS => MineS - TheirsS;
}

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

    /// <summary>Thirds of his laps; under <see cref="MinToSplit"/> of them, one part.</summary>
    public static List<VersusPart> Parts(IReadOnlyList<VersusLap> mine, IReadOnlyList<VersusLap> theirs)
    {
        ArgumentNullException.ThrowIfNull(mine);
        ArgumentNullException.ThrowIfNull(theirs);
        if (mine.Count == 0)
        {
            return [];
        }
        int parts = mine.Count >= MinToSplit ? 3 : 1;
        return [.. Enumerable.Range(0, parts).Select(p =>
        {
            int first = p * mine.Count / parts, last = ((p + 1) * mine.Count / parts) - 1;
            double from = StartOf(mine, first), to = mine[last].AtS;
            List<double> his = Times(mine, from, to), others = Times(theirs, from, to);
            return new VersusPart(mine[first].Lap, mine[last].Lap, Median(his), his.Count, Median(others), others.Count);
        })];
    }

    private static double? Median(List<double> times) => times.Count >= MinLaps ? Briefing.Median(times) : null;

    /// <summary>The pace laps with their middle in a stretch of the clock.</summary>
    private static List<double> Times(IReadOnlyList<VersusLap> laps, double from, double to) =>
        [.. laps.Take(Debrief.MaxLaps).Where((l, i) => l.Pace && (StartOf(laps, i) + l.AtS) / 2 is var middle && middle > from && middle <= to)
            .Select(l => l.TimeS!.Value)];

    /// <summary>When a lap began: its end less its time, else the lap before's end.</summary>
    private static double StartOf(IReadOnlyList<VersusLap> laps, int i) =>
        laps[i].TimeS is > 0 and { } time ? laps[i].AtS - time : i > 0 ? laps[i - 1].AtS : laps[i].AtS;
}
