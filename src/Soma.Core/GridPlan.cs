namespace Soma;

/// <summary>The plan when none is saved (his, 12-19: "if there's no plan saved, someone should decide the strategy ... at
/// the moment I hit the grid button, read how much fuel's in the car, figure out how many stops"). Full tanks from the
/// fuel he starts with: he runs it down, then each stop fills what the rest needs, a tank at most; not Save a stop
/// for now (his: its estimate, about a litre a lap saved for a couple of seconds, isn't realistic; it comes back once a
/// fuel-save test in practice measures what saving costs in lap time). Each stop is at the last lap the fuel reaches the box with its margin (the
/// box call's rule); tyres by the box call's rule (a set's life, road courses only).</summary>
internal static class GridPlan
{
    /// <summary>The stops in the car's fuel, the tank and the burn, over his laps left; null when any is unknown.</summary>
    public static RacePlanFact? FullTanks(double fuelL, double tankL, double litresPerLap, int lapsLeft, double marginL, TyreRule tyres)
    {
        ArgumentNullException.ThrowIfNull(tyres);
        if (fuelL < 0 || tankL <= 0 || litresPerLap <= 0 || lapsLeft < 1 || marginL < 0)
        {
            return null;
        }
        var stops = new List<int>(Briefing.MaxStints);
        var withTyres = new List<bool>(Briefing.MaxStints);
        int stint = StintLaps(fuelL, litresPerLap, marginL);
        int lap = 0, lapsOnSet = 0;
        while (lap + stint < lapsLeft && stops.Count < Briefing.MaxStints) // rule 2: at most a stop a stint
        {
            lap += stint;
            lapsOnSet += stint;
            int rest = lapsLeft - lap;
            double fill = Math.Min(tankL, (rest * litresPerLap) + marginL); // the rest, and the margin to reach the box with
            stint = Math.Max(1, Math.Min(rest, StintLaps(fill, litresPerLap, marginL)));
            bool take = tyres.Take(lapsOnSet * litresPerLap, stint * litresPerLap);
            stops.Add(lap);
            withTyres.Add(take);
            lapsOnSet = take ? 0 : lapsOnSet;
        }
        return new RacePlanFact(Strategy.FullTanks, stops, withTyres);
    }

    /// <summary>Whole laps the fuel runs and still reaches the box with the margin; at least one.</summary>
    public static int StintLaps(double fuelL, double litresPerLap, double marginL) =>
        Math.Max(1, (int)Math.Floor((fuelL - marginL) / litresPerLap));
}

/// <summary>The box call's tyre rule as it stands (<see cref="BoxAheadWatch.Tyres"/>): ovals never.</summary>
internal sealed record TyreRule(bool Oval, double FullTankL, double LifePercent, double TyresS)
{
    public bool Take(double ageL, double nextL) => !Oval && BoxAheadWatch.Tyres(ageL, nextL, FullTankL, LifePercent, TyresS);
}
