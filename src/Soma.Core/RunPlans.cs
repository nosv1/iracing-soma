namespace Soma;

/// <summary>One of his laps for the run plans: its session, lap time, fuel in the car, whether it counts (green, off pit
/// road, no incident), whether it was on pit road (a run's edge), and whether a new set of tyres went on at its stop.</summary>
internal sealed record RunLap(string Session, int Lap, double? TimeS, double? FuelL, bool Clean, bool PitRoad, bool NewTyres);

/// <summary>A run: laps between pit visits once settled; its median lap, mean fuel and laps on the set at its laps.</summary>
internal sealed record Run(string Session, double LapS, double FuelL, IReadOnlyList<(double TimeS, double FuelL, int TyreAge)> Laps);

/// <summary>The run plans' rules, each a setting (12-19, Claude's defaults): laps to settle after the out lap, counted laps
/// a run needs, the fuel gap between heavy and light, the laps a tyre run needs, and fuel's density.</summary>
internal sealed record RunPlanRules(int SettleLaps = 1, int MinLaps = 2, double MinGapKg = 30, int MinTyreLaps = 8, double KgPerLitre = 0.75);

/// <summary>Two practice run plans (his, 12-19: "two different plans, this one focuses on fuel differences, and another run
/// plan could focus on tires"). Fuel: heavy, light, heavy, tyres untouched; the light run against the mean of the heavy
/// runs either side cancels steady drift (tyre wear, the track, him getting quicker); seconds a lap per kg. Tyres: one
/// long run on a set, the fuel's weight taken out at the fuel cost, the lap time's slope against laps on the set; seconds
/// a lap per lap of age. A race stint counts as a tyre run. Each plan's strength is how many times he has done it.</summary>
internal static class RunPlans
{
    /// <summary>Rule 3: laps read, runs kept.</summary>
    public const int MaxLaps = 20_000;

    public const int MaxRuns = 2_000;

    /// <summary>His runs, in order: a run starts after a pit-road lap or a new session; the first
    /// <see cref="RunPlanRules.SettleLaps"/> laps after the out lap don't count; it needs <see cref="RunPlanRules.MinLaps"/>
    /// clean laps. Laps on the set count from the session's start or a new set.</summary>
    public static List<Run> Runs(IReadOnlyList<RunLap> laps, RunPlanRules rules)
    {
        ArgumentNullException.ThrowIfNull(laps);
        ArgumentNullException.ThrowIfNull(rules);
        var runs = new List<Run>();
        var current = new List<(double, double, int)>();
        string session = "";
        int sinceEdge = 0, tyreAge = 0;
        foreach (RunLap lap in laps.Take(MaxLaps))
        {
            if (lap.Session != session || lap.PitRoad)
            {
                Close(runs, session, current, rules);
                tyreAge = lap.Session != session || lap.NewTyres ? 0 : tyreAge;
                session = lap.Session;
                sinceEdge = 0;
            }
            tyreAge++;
            if (lap.PitRoad)
            {
                continue; // the out lap isn't a settle lap
            }
            sinceEdge++;
            if (sinceEdge > rules.SettleLaps && lap.Clean && lap is { TimeS: > 0 and { } t, FuelL: >= 0 and { } f })
            {
                current.Add((t, f, tyreAge));
            }
        }
        Close(runs, session, current, rules);
        return runs;
    }

    private static void Close(List<Run> runs, string session, List<(double T, double F, int Age)> laps, RunPlanRules rules)
    {
        if (laps.Count >= Math.Max(1, rules.MinLaps) && runs.Count < MaxRuns)
        {
            runs.Add(new Run(session, Briefing.Median([.. laps.Select(l => l.T)])!.Value, laps.Average(l => l.F), [.. laps]));
        }
        laps.Clear();
    }

    /// <summary>Seconds a lap per kg, one for each heavy-light-heavy (or light-heavy-light) set of runs in a row in one
    /// session, the middle run at least <see cref="RunPlanRules.MinGapKg"/> from each run beside it.</summary>
    public static List<double> FuelCosts(IReadOnlyList<Run> runs, RunPlanRules rules)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(rules);
        var costs = new List<double>();
        for (int i = 1; i + 1 < Math.Min(runs.Count, MaxRuns); i++)
        {
            Run a = runs[i - 1], b = runs[i], c = runs[i + 1];
            if (a.Session != b.Session || c.Session != b.Session)
            {
                continue;
            }
            double kgA = a.FuelL * rules.KgPerLitre, kgB = b.FuelL * rules.KgPerLitre, kgC = c.FuelL * rules.KgPerLitre;
            bool heavyLightHeavy = kgA - kgB >= rules.MinGapKg && kgC - kgB >= rules.MinGapKg;
            bool lightHeavyLight = kgB - kgA >= rules.MinGapKg && kgB - kgC >= rules.MinGapKg;
            if (heavyLightHeavy || lightHeavyLight)
            {
                costs.Add((((a.LapS + c.LapS) / 2) - b.LapS) / (((kgA + kgC) / 2) - kgB));
            }
        }
        return costs;
    }

    /// <summary>Seconds a lap lost per lap on the set, one for each run of <see cref="RunPlanRules.MinTyreLaps"/> clean laps
    /// or more: the least-squares slope of lap time, less the fuel's weight at <paramref name="fuelCostSPerKg"/>, against
    /// laps on the set.</summary>
    public static List<double> TyreFalloffs(IReadOnlyList<Run> runs, RunPlanRules rules, double fuelCostSPerKg)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(rules);
        var slopes = new List<double>();
        foreach (Run run in runs.Take(MaxRuns).Where(r => r.Laps.Count >= rules.MinTyreLaps))
        {
            double[] x = [.. run.Laps.Select(l => (double)l.TyreAge)];
            double[] y = [.. run.Laps.Select(l => l.TimeS - (l.FuelL * rules.KgPerLitre * fuelCostSPerKg))];
            if (Slope(x, y) is { } slope)
            {
                slopes.Add(slope);
            }
        }
        return slopes;
    }

    /// <summary>Least-squares slope of y on x; null when x doesn't vary.</summary>
    public static double? Slope(double[] x, double[] y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (x.Length != y.Length || x.Length < 2)
        {
            return null;
        }
        double mx = x.Average(), my = y.Average();
        double sxx = x.Sum(v => (v - mx) * (v - mx));
        return sxx > 0 ? x.Zip(y).Sum(p => (p.First - mx) * (p.Second - my)) / sxx : null;
    }
}
