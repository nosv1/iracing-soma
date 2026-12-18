namespace Soma;

/// <summary>One of his laps in a session, as races.db holds it (12-18, his: a Debrief tab filled from session data).
/// <paramref name="FuelL"/> is the tank at the line; <paramref name="Incidents"/> his count at the line.</summary>
internal sealed record DebriefLap(int Lap, double? TimeS, bool PitRoad, bool Caution, int StintLap, double? FuelL, int Incidents);

/// <summary>A run: his laps between visits to pit road. <paramref name="TyreCostS"/> is what each lap on the tyres cost
/// once fuel weight is taken out (null under <see cref="Debrief.MinTyreLaps"/> clean laps).</summary>
internal sealed record DebriefRun(int FirstLap, int LastLap, int CleanLaps, double? MedianS, double? FuelPerLapL, double? TyreCostS);

/// <summary>The debrief's sums (12-18). A clean lap: timed, off pit road, green, not the run's first, no incident.
/// Tyre cost: the straight line through (lap of the run, lap time − fuel kg × fuel cost) over the clean laps
/// (strategy-math, awaiting his sign-off).</summary>
internal static class Debrief
{
    /// <summary>His placeholder, 12-18 (Gemini's 0.03–0.04 s a lap per kg, unverified).</summary>
    public const double DefaultFuelCostSPerKg = 0.035;

    /// <summary>iRacing's fuel density for the GT3s (DriverCarFuelKgPerLtr, 0.750); not yet kept per car in races.db.</summary>
    public const double FuelKgPerL = 0.75;

    /// <summary>Rule 3: laps one debrief reads.</summary>
    public const int MaxLaps = 2000;

    /// <summary>Clean laps a run needs before its tyre cost is worked out.</summary>
    public const int MinTyreLaps = 4;

    /// <summary>A car's laps before its typical lap counts.</summary>
    public const int MinTypicalLaps = 5;

    public static bool Clean(DebriefLap lap, DebriefLap? before)
    {
        ArgumentNullException.ThrowIfNull(lap);
        return lap is { TimeS: > 0, PitRoad: false, Caution: false, StintLap: >= 2 }
            && before is not null && before.Lap == lap.Lap - 1 && before.Incidents == lap.Incidents;
    }

    /// <summary>His runs, in order: a lap on pit road ends one.</summary>
    public static List<DebriefRun> Runs(IReadOnlyList<DebriefLap> laps, double fuelCostSPerKg)
    {
        ArgumentNullException.ThrowIfNull(laps);
        ArgumentOutOfRangeException.ThrowIfNegative(fuelCostSPerKg);
        var runs = new List<DebriefRun>();
        var current = new List<(DebriefLap Lap, DebriefLap? Before)>();
        DebriefLap? before = null;
        foreach (DebriefLap lap in laps.Take(MaxLaps))
        {
            if (lap.PitRoad)
            {
                AddRun(runs, current, fuelCostSPerKg);
                current.Clear();
            }
            else
            {
                current.Add((lap, before));
            }
            before = lap;
        }
        AddRun(runs, current, fuelCostSPerKg);
        return runs;
    }

    private static void AddRun(List<DebriefRun> runs, List<(DebriefLap Lap, DebriefLap? Before)> laps, double fuelCostSPerKg)
    {
        if (laps.Count == 0)
        {
            return;
        }
        List<(DebriefLap Lap, DebriefLap? Before)> clean = [.. laps.Where(p => Clean(p.Lap, p.Before))];
        List<double> burns = [.. laps.Where(p => !p.Lap.PitRoad && p.Before is { PitRoad: false } b && b.Lap == p.Lap.Lap - 1)
            .Select(p => (p.Before!.FuelL ?? 0) - (p.Lap.FuelL ?? 0)).Where(l => l > 0)];
        runs.Add(new DebriefRun(laps[0].Lap.Lap, laps[^1].Lap.Lap, clean.Count,
            Briefing.Median([.. clean.Select(p => p.Lap.TimeS!.Value)]),
            burns.Count > 0 ? burns.Average() : null,
            clean.Count >= MinTyreLaps ? TyreCostS(clean, fuelCostSPerKg) : null));
    }

    /// <summary>Seconds a lap the tyres cost: the slope of the fuel-corrected lap times over the run's laps.</summary>
    private static double? TyreCostS(List<(DebriefLap Lap, DebriefLap? Before)> clean, double fuelCostSPerKg)
    {
        List<(double X, double Y)> points = [.. clean.Where(p => p.Lap.FuelL is not null && p.Before?.FuelL is not null)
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
