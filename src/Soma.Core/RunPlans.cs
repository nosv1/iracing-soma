namespace Soma;

/// <summary>The run plans' rules, each a setting (12-19, Claude's defaults): the used laps a fuel-plan run needs, the fuel
/// gap between heavy and light, and the used laps a tyre-plan run needs.</summary>
internal sealed record RunPlanRules(int MinLaps = 2, double MinGapKg = 30, int MinTyreLaps = 8);

/// <summary>Two practice run plans (his, 12-19: "two different plans, this one focuses on fuel differences, and another run
/// plan could focus on tires"), on the Debrief's runs so a run means one thing everywhere (<see cref="Debrief"/>: laps
/// between visits to pit road, the out lap and laps over the slow margin left out, incident laps kept). Fuel: heavy,
/// light, heavy, tyres untouched; the light run against the mean of the heavy runs either side cancels steady drift (tyre
/// wear, the track, him getting quicker); seconds a lap per kg. Tyres: the Debrief's tyre cost of each long run; a race
/// stint counts. Each plan's strength is how many times he has done it.</summary>
internal static class RunPlans
{
    /// <summary>Rule 3: runs read.</summary>
    public const int MaxRuns = 2_000;

    /// <summary>Seconds a lap per kg, one for each heavy-light-heavy (or light-heavy-light) set of runs in a row in one
    /// session (runs too short to count left out), the middle run at least <see cref="RunPlanRules.MinGapKg"/> from each
    /// run beside it.</summary>
    public static List<double> FuelCosts(IReadOnlyList<IReadOnlyList<DebriefRun>> sessions, RunPlanRules rules)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(rules);
        var costs = new List<double>();
        foreach (IReadOnlyList<DebriefRun> session in sessions.Take(MaxRuns))
        {
            List<(double LapS, double Kg)> runs = [.. session.Take(MaxRuns)
                .Where(r => r.UsedLaps >= rules.MinLaps && r is { MedianS: > 0, FuelL: >= 0 })
                .Select(r => (r.MedianS!.Value, r.FuelL!.Value * Debrief.FuelKgPerL))];
            for (int i = 1; i + 1 < runs.Count; i++)
            {
                var (a, b, c) = (runs[i - 1], runs[i], runs[i + 1]);
                bool heavyLightHeavy = a.Kg - b.Kg >= rules.MinGapKg && c.Kg - b.Kg >= rules.MinGapKg;
                bool lightHeavyLight = b.Kg - a.Kg >= rules.MinGapKg && b.Kg - c.Kg >= rules.MinGapKg;
                if (heavyLightHeavy || lightHeavyLight)
                {
                    costs.Add((((a.LapS + c.LapS) / 2) - b.LapS) / (((a.Kg + c.Kg) / 2) - b.Kg));
                }
            }
        }
        return costs;
    }

    /// <summary>Seconds a lap lost per lap on the tyres: the Debrief's tyre cost of each run with
    /// <see cref="RunPlanRules.MinTyreLaps"/> used laps or more.</summary>
    public static List<double> TyreFalloffs(IReadOnlyList<IReadOnlyList<DebriefRun>> sessions, RunPlanRules rules)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(rules);
        return [.. sessions.Take(MaxRuns).SelectMany(s => s.Take(MaxRuns))
            .Where(r => r.UsedLaps >= Math.Max(rules.MinTyreLaps, Debrief.MinTyreLaps) && r.TyreCostS is not null)
            .Select(r => r.TyreCostS!.Value)];
    }
}
