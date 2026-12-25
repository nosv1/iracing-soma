namespace Soma;

/// <summary>A car over the line at the end of a lap, <paramref name="AtS"/> on the session's clock.</summary>
internal sealed record ClassLap(int Car, int Lap, double AtS, double? TimeS);

/// <summary>A car's place as it finished a lap; null on a lap it didn't drive (a tow to the pits counts as one).</summary>
internal sealed record LapPlace(int Lap, double AtS, int? Place);

/// <summary>A tow to the pits counts as a lap and gets a time (Southern National 12-12: 3.8 s of 16, his best lap and P1 for a lap).</summary>
internal static class TowLap
{
    /// <summary>The share of a car's middle lap under which it wasn't driven.</summary>
    private const double Share = 0.5;

    /// <summary>A lap of this car under this many seconds was a tow; 0 without a timed lap.</summary>
    public static double UnderS(IEnumerable<double?> times)
    {
        ArgumentNullException.ThrowIfNull(times);
        List<double> timed = [.. times.Where(t => t > 0).Select(t => t!.Value).Order()];
        return timed.Count == 0 ? 0 : Share * timed[timed.Count / 2];
    }
}

/// <summary>Place by lap (12-25, his), counted from the line crossings of one class: iRacing's own place at the line is still the lap
/// before's (Michigan 12-25: P9 on its lap 1, he crossed 12th), and is over every class.</summary>
internal static class PlaceByLap
{
    public const int MaxCrossings = 64 * 1000;

    /// <summary>His laps in order, each with one more than the cars that had done that lap before him.</summary>
    public static List<LapPlace> Of(IReadOnlyList<ClassLap> crossings, int car)
    {
        ArgumentNullException.ThrowIfNull(crossings);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(crossings.Count, MaxCrossings);
        Dictionary<int, List<ClassLap>> driven = crossings.GroupBy(c => c.Car).ToDictionary(g => g.Key, g => Driven([.. g]));
        HashSet<ClassLap> his = [.. driven.GetValueOrDefault(car, [])];
        return [.. crossings.Where(c => c.Car == car).OrderBy(c => c.AtS)
            .Select(m => new LapPlace(m.Lap, m.AtS, his.Contains(m) ? 1 + driven.Values.Count(d => Ahead(d, m)) : null))];
    }

    private static List<ClassLap> Driven(List<ClassLap> laps)
    {
        double tow = TowLap.UnderS(laps.Select(l => l.TimeS));
        return [.. laps.Where(c => !(c.TimeS < tow))];
    }

    private static bool Ahead(List<ClassLap> other, ClassLap mine) =>
        other.Exists(o => o.Car != mine.Car && o.Lap >= mine.Lap && o.AtS < mine.AtS);
}
