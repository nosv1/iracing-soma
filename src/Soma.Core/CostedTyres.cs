namespace Soma;

/// <summary>What a lap costs on top of the typical lap (12-29, his: the costed strategies): seconds a lap per kg of fuel aboard,
/// and seconds a lap per lap on the set. Both against his baseline, half the tank as filled and mid-stint ("half tank, mid stint
/// as a baseline"), so a costed total reads beside its plain twin; the baseline never changes which costed strategy wins.</summary>
internal sealed record LapCosts(double FuelSPerKg, double TyreSPerLap)
{
    /// <summary>iRacing's GT3 fuel, kg a litre (as the Debrief's runs; not yet kept per car).</summary>
    public const double KgPerLitre = 0.75;

    /// <summary>Usable: finite, the fuel cost not below zero, a falloff below zero read as none (a set doesn't get quicker
    /// with age; Ricard's -0.091 was the warm-up, 12-19).</summary>
    public static LapCosts? Of(double fuelSPerKg, double? tyreSPerLap) =>
        double.IsFinite(fuelSPerKg) && fuelSPerKg >= 0
            ? new LapCosts(fuelSPerKg, tyreSPerLap is { } t && double.IsFinite(t) ? Math.Max(0, t) : 0)
            : null;
}

/// <summary>A stop in the tyre choice: what tyres add to it there (seconds; 0 when they go on free with the fuel), and the green
/// laps of the stint after it.</summary>
internal sealed record TyreStop(double TyresS, int LapsAfter);

/// <summary>The tyre choice from a stop on (12-29): the set's green laps and litres at the first of <see cref="Stops"/>, his
/// falloff (seconds a lap per lap on the set), his burn, and the set's life in green litres (0: no limit).</summary>
internal sealed record TyreChoice(int AgeLaps, double AgeL, IReadOnlyList<TyreStop> Stops, double TyreSPerLap)
{
    public double PerLap { get; init; }

    public double LifeL { get; init; }
}

/// <summary>Tyres by price (12-29, his: "if we show that the tires cost more than a stop, then we choose to not or to change
/// tires"): every combination of tyres or not at each stop, the set's wear (laps × age × falloff) plus each stop's tyre seconds,
/// the cheapest kept. Not stop by stop: a set fitted at the first stop pays in the third too. A set past its life is never a
/// choice. Ties go to the fresher set (free tyres are taken). As his old sheet did with driver orders (`scratch.gs`): every
/// combination, the impossible dropped, the best kept.</summary>
internal static class CostedTyres
{
    /// <summary>Rule 2: stops priced together, 64 combinations; more, and the caller keeps the life rule.</summary>
    public const int MaxStops = 6;

    /// <summary>Doubles' rounding, in seconds and litres.</summary>
    private const double Tolerance = 1e-9;

    /// <summary>Tyres or not at each stop, cheapest first; null with more than <see cref="MaxStops"/> stops. No combination
    /// keeps every set inside its life: tyres at every stop, the closest there is.</summary>
    public static bool[]? Cheapest(TyreChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        int stops = choice.Stops.Count;
        if (stops > MaxStops)
        {
            return null;
        }
        int best = -1;
        (double Seconds, double AgeLaps) bestPrice = (double.MaxValue, double.MaxValue);
        for (int mask = 0; mask < 1 << stops; mask++)
        {
            if (Price(choice, mask) is { } price && Cheaper(price, bestPrice))
            {
                best = mask;
                bestPrice = price;
            }
        }
        int pick = best >= 0 ? best : (1 << stops) - 1;
        return [.. Enumerable.Range(0, stops).Select(i => (pick & (1 << i)) != 0)];
    }

    /// <summary>Less time, or the same time on fresher tyres.</summary>
    private static bool Cheaper((double Seconds, double AgeLaps) price, (double Seconds, double AgeLaps) best) =>
        price.Seconds < best.Seconds - Tolerance
        || (Math.Abs(price.Seconds - best.Seconds) <= Tolerance && price.AgeLaps < best.AgeLaps - Tolerance);

    /// <summary>One combination (bit i: tyres at stop i): the tyre seconds plus the wear, and the laps of age run; null when a
    /// set passes its life.</summary>
    private static (double Seconds, double AgeLaps)? Price(TyreChoice choice, int mask)
    {
        double seconds = 0, ageRun = 0, ageL = choice.AgeL;
        int age = choice.AgeLaps;
        for (int i = 0; i < choice.Stops.Count; i++)
        {
            TyreStop stop = choice.Stops[i];
            if ((mask & (1 << i)) != 0)
            {
                seconds += stop.TyresS;
                age = 0;
                ageL = 0;
            }
            int n = Math.Max(0, stop.LapsAfter);
            ageL += n * choice.PerLap;
            if (choice.LifeL > 0 && ageL > choice.LifeL + Tolerance)
            {
                return null;
            }
            seconds += WearS(age, n, choice.TyreSPerLap);
            ageRun += AgeLapsRun(age, n);
            age += n;
        }
        return (seconds, ageRun);
    }

    /// <summary>A stint's wear: <paramref name="laps"/> laps on a set <paramref name="age"/> laps old at its start, each lap
    /// its age × the falloff.</summary>
    public static double WearS(int age, int laps, double tyreSPerLap) => tyreSPerLap * AgeLapsRun(age, laps);

    /// <summary>The ages summed over a stint's laps: age, age + 1, ... age + laps − 1.</summary>
    private static double AgeLapsRun(int age, int laps) => laps <= 0 ? 0 : (laps * (double)Math.Max(0, age)) + (laps * (laps - 1) / 2.0);
}
