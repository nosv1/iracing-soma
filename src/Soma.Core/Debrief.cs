namespace Soma;

/// <summary>One of his laps in a session, as races.db holds it (12-18, his: a Debrief tab filled from session data).
/// <paramref name="FuelL"/> is the tank at the line; <paramref name="Incidents"/> his count at the line.</summary>
internal sealed record DebriefLap(int Lap, double? TimeS, bool PitRoad, bool Caution, int StintLap, double? FuelL, int Incidents)
{
    /// <summary>The track was wet at the line (12-20, his: very lightly wet is dry).</summary>
    public bool Wet { get; init; }
}

/// <summary>A run: his laps between visits to pit road. <paramref name="UsedLaps"/> are the laps its sums use (see
/// <see cref="Debrief"/>); <paramref name="RaceLaps"/> of them had no incident, laps that would do in a race.
/// <paramref name="TyreCostS"/> is what each lap on the tyres cost once fuel weight is taken out (null under
/// <see cref="Debrief.MinTyreLaps"/> used laps).</summary>
internal sealed record DebriefRun(int FirstLap, int LastLap, int UsedLaps, int RaceLaps, double? MedianS, double? FuelPerLapL,
    double? TyreCostS)
{
    /// <summary>The tank over the used laps, on average (each lap's start and end at the line); the fuel plan's load
    /// (12-19).</summary>
    public double? FuelL { get; init; }
}

/// <summary>The debrief's sums (12-18). A used lap: timed, off pit road, green, not the run's first, and within the
/// slow margin of the run's median. Incidents don't drop a lap (his, 12-18: pushing for the limit in practice, a
/// track-limits lap is about as quick, just not a race lap). Tyre cost: the straight line through (lap of the run, lap
/// time − fuel kg × fuel cost) over the used laps (strategy-math 10, awaiting his sign-off).</summary>
internal static class Debrief
{
    /// <summary>The Merc's, measured 12-27 (0.005 to 0.012 s a lap per kg: the Ricard race's fuel-only stop and the 12-19
    /// test's heavy-light-heavy runs agree); was his placeholder 0.035 (Gemini's, unverified), his OK to change.</summary>
    public const double DefaultFuelCostSPerKg = 0.01;

    /// <summary>A lap more than this much slower than the run's median is a mistake, not pace (12-18, Claude's pick).</summary>
    public const double DefaultSlowPercent = 2;

    /// <summary>iRacing's fuel density for the GT3s (DriverCarFuelKgPerLtr, 0.750); not yet kept per car in races.db.</summary>
    public const double FuelKgPerL = 0.75;

    /// <summary>Rule 3: laps one debrief reads.</summary>
    public const int MaxLaps = 2000;

    /// <summary>Used laps a run needs before its tyre cost is worked out.</summary>
    public const int MinTyreLaps = 4;

    /// <summary>A car's laps before its typical lap counts.</summary>
    public const int MinTypicalLaps = 5;

    /// <summary>Timed, off pit road, green, and not the run's first lap (the line before it is known).</summary>
    public static bool Timed(DebriefLap lap, DebriefLap? before)
    {
        ArgumentNullException.ThrowIfNull(lap);
        return lap is { TimeS: > 0, PitRoad: false, Caution: false, StintLap: >= 2 } && before is not null && before.Lap == lap.Lap - 1;
    }

    /// <summary>His runs, in order: a lap on pit road ends one.</summary>
    public static List<DebriefRun> Runs(IReadOnlyList<DebriefLap> laps, double fuelCostSPerKg, double slowPercent = DefaultSlowPercent)
    {
        ArgumentNullException.ThrowIfNull(laps);
        ArgumentOutOfRangeException.ThrowIfNegative(fuelCostSPerKg);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(slowPercent);
        var runs = new List<DebriefRun>();
        var current = new List<(DebriefLap Lap, DebriefLap? Before)>();
        DebriefLap? before = null;
        foreach (DebriefLap lap in laps.Take(MaxLaps))
        {
            if (lap.PitRoad)
            {
                AddRun(runs, current, fuelCostSPerKg, slowPercent);
                current.Clear();
            }
            else
            {
                current.Add((lap, before));
            }
            before = lap;
        }
        AddRun(runs, current, fuelCostSPerKg, slowPercent);
        return runs;
    }

    private static void AddRun(List<DebriefRun> runs, List<(DebriefLap Lap, DebriefLap? Before)> laps, double fuelCostSPerKg,
        double slowPercent)
    {
        if (laps.Count == 0)
        {
            return;
        }
        List<(DebriefLap Lap, DebriefLap? Before)> timed = [.. laps.Where(p => Timed(p.Lap, p.Before))];
        double limit = (Briefing.Median([.. timed.Select(p => p.Lap.TimeS!.Value)]) ?? 0) * (1 + (slowPercent / 100));
        List<(DebriefLap Lap, DebriefLap? Before)> used = [.. timed.Where(p => p.Lap.TimeS <= limit)];
        List<double> burns = [.. laps.Where(p => !p.Lap.PitRoad && p.Before is { PitRoad: false } b && b.Lap == p.Lap.Lap - 1)
            .Select(p => (p.Before!.FuelL ?? 0) - (p.Lap.FuelL ?? 0)).Where(l => l > 0)];
        runs.Add(new DebriefRun(laps[0].Lap.Lap, laps[^1].Lap.Lap, used.Count, used.Count(p => p.Lap.Incidents == p.Before!.Incidents),
            Briefing.Median([.. used.Select(p => p.Lap.TimeS!.Value)]),
            burns.Count > 0 ? burns.Average() : null,
            used.Count >= MinTyreLaps ? TyreCostS(used, fuelCostSPerKg) : null)
        {
            FuelL = used.Where(p => p.Lap.FuelL is not null && p.Before?.FuelL is not null)
                .Select(p => (p.Lap.FuelL!.Value + p.Before!.FuelL!.Value) / 2).DefaultIfEmpty(double.NaN).Average() is var f && double.IsFinite(f) ? f : null,
        });
    }

    /// <summary>Seconds a lap the tyres cost: the slope of the fuel-corrected lap times over the run's laps.</summary>
    private static double? TyreCostS(List<(DebriefLap Lap, DebriefLap? Before)> used, double fuelCostSPerKg)
    {
        List<(double X, double Y)> points = [.. used.Where(p => p.Lap.FuelL is not null && p.Before?.FuelL is not null)
            .Select(p => ((double)p.Lap.StintLap,
                p.Lap.TimeS!.Value - ((p.Lap.FuelL!.Value + p.Before!.FuelL!.Value) / 2 * FuelKgPerL * fuelCostSPerKg)))];
        return points.Count >= MinTyreLaps ? Slope(points) : null;
    }

    /// <summary>Least-squares slope of y on x; null when every x is the same.</summary>
    public static double? Slope(IReadOnlyList<(double X, double Y)> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count < 2)
        {
            return null;
        }
        double mx = points.Average(p => p.X), my = points.Average(p => p.Y);
        double sxx = points.Sum(p => (p.X - mx) * (p.X - mx));
        return sxx > 0 ? points.Sum(p => (p.X - mx) * (p.Y - my)) / sxx : null;
    }

    /// <summary>A car's typical lap: the median of its timed green laps off pit road; null under
    /// <see cref="MinTypicalLaps"/>.</summary>
    public static double? TypicalS(IReadOnlyList<double> times)
    {
        ArgumentNullException.ThrowIfNull(times);
        return times.Count >= MinTypicalLaps ? Briefing.Median(times) : null;
    }
}

/// <summary>A section as the Debrief shows it: its name from his turns, and where it runs.</summary>
internal sealed record DebriefSection(string Name, double FromPct, double ToPct)
{
    /// <summary>The place is in the section; the last one runs over the line.</summary>
    public bool Holds(double pct) => ToPct <= FromPct ? pct >= FromPct || pct < ToPct : pct >= FromPct && pct < ToPct;
}

/// <summary>His time through each section on a lap (null: none, or not clean).</summary>
internal sealed record DebriefSectionLap(int Lap, double?[] TimesS);

/// <summary>A run's windows (his, 12-19: "the 2 % windows for lap times and for sector times"): the run's median lap and
/// each section's median over its clean laps, plus the slow margin; slower is a mistake, not pace.</summary>
internal sealed record DebriefSectionRun(int FirstLap, int LastLap, double? LapLimitS, double?[] LimitsS);

/// <summary>The Debrief's sections (12-19).</summary>
internal static class DebriefSections
{
    /// <summary>A section's name: the first and last of his turns in it ("T3–T7"), one turn alone, or "Straight".</summary>
    public static string Name(double fromPct, double toPct, IReadOnlyList<double> turnPcts)
    {
        ArgumentNullException.ThrowIfNull(turnPcts);
        bool wraps = toPct <= fromPct;
        var section = new DebriefSection("", fromPct, toPct);
        int[] inside = [.. turnPcts.Take(Corners.Max).Select((p, i) => (p, i))
            .Where(t => section.Holds(t.p))
            .OrderBy(t => wraps && t.p < toPct ? t.p + 1 : t.p).Select(t => t.i + 1)];
        return inside.Length switch
        {
            0 => "Straight",
            1 => $"T{inside[0]}",
            _ => $"T{inside[0]}–T{inside[^1]}",
        };
    }

    /// <summary>The sections from a track's cuts (lap fractions in order): each runs to the next, the last across the line
    /// to the first; none under two cuts.</summary>
    public static List<DebriefSection> Of(IReadOnlyList<double> cuts, IReadOnlyList<double> turnPcts)
    {
        ArgumentNullException.ThrowIfNull(cuts);
        ArgumentNullException.ThrowIfNull(turnPcts);
        int n = Math.Min(cuts.Count, SectionFinder.MaxSections);
        return n < 2 ? [] : [.. Enumerable.Range(0, n).Select(k =>
            new DebriefSection(Name(cuts[k], cuts[(k + 1) % n], turnPcts), cuts[k], cuts[(k + 1) % n]))];
    }

    /// <summary>His clean time through each section, lap by lap (12-20, from his line crossings, in time order): listed
    /// with the lap a section starts in, the out lap left out; a pass that touched pit road or a caution is no time.</summary>
    public static List<DebriefSectionLap> Laps(IReadOnlyList<LineCrossing> crossings, LineGrid grid, IReadOnlyList<DebriefSection> sections)
    {
        ArgumentNullException.ThrowIfNull(crossings);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(sections);
        var byLap = new SortedDictionary<int, double?[]>();
        for (int k = 0; k < sections.Count && k < SectionFinder.MaxSections; k++)
        {
            int from = grid.LineAt(sections[k].FromPct), to = grid.LineAt(sections[k].ToPct);
            foreach (var p in TimingLines.LapPasses(crossings, from, to).Where(p => p.FromLap >= 1 && !p.Pit && !p.Caution).Take(Debrief.MaxLaps))
            {
                if (!byLap.TryGetValue(p.FromLap, out double?[]? times))
                {
                    if (byLap.Count >= Debrief.MaxLaps)
                    {
                        continue; // rule 3
                    }
                    times = new double?[sections.Count];
                    byLap[p.FromLap] = times;
                }
                times[k] = p.ToT - p.FromT;
            }
        }
        return [.. byLap.Select(p => new DebriefSectionLap(p.Key, p.Value))];
    }

    /// <summary>Each run's lap window and section windows, from its median lap and each section's median over the run's
    /// laps, plus <paramref name="slowPercent"/>.</summary>
    public static List<DebriefSectionRun> Windows(IReadOnlyList<DebriefRun> runs, IReadOnlyList<DebriefSectionLap> laps, int sections,
        double slowPercent)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(laps);
        ArgumentOutOfRangeException.ThrowIfNegative(sections);
        double factor = 1 + (slowPercent / 100);
        return [.. runs.Take(Debrief.MaxLaps).Select(r =>
        {
            DebriefSectionLap[] inRun = [.. laps.Where(l => l.Lap >= r.FirstLap && l.Lap <= r.LastLap)];
            double?[] limits = [.. Enumerable.Range(0, sections).Select(k =>
                Briefing.Median([.. inRun.Select(l => k < l.TimesS.Length ? l.TimesS[k] : null).OfType<double>()]) * factor)];
            return new DebriefSectionRun(r.FirstLap, r.LastLap, r.MedianS * factor, limits);
        })];
    }
}
