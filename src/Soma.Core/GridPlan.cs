namespace Soma;

/// <summary>The plan when none is saved (his, 12-19: "if there's no plan saved, someone should decide the strategy ... at
/// the moment I hit the grid button, read how much fuel's in the car, figure out how many stops"). Full tanks from the
/// fuel he starts with: he runs it down, then each stop fills what the rest needs, a tank at most; not Save a stop
/// for now (his: its estimate, about a litre a lap saved for a couple of seconds, isn't realistic; it comes back once a
/// fuel-save test in practice measures what saving costs in lap time). Each stop is at the last lap the fuel reaches the box with its margin (the
/// box call's rule); tyres by the box call's rule (a set's life, road courses only; at the stop before a last stint no longer
/// when a new set there reaches the flag, 12-28). Full, then even (the default since
/// 12-27, his) fills each stop as the box call does (<see cref="BoxAheadWatch.Fill"/>): the even part of the rest and the
/// spare when another stop is to come.</summary>
internal static class GridPlan
{
    /// <summary>The stops in the car's fuel, the tank and the burn, over his laps left; null when any is unknown.
    /// <paramref name="spareL"/> is Full, then even's spare; any other strategy plans Full tanks. Each stop puts in what the box
    /// call would set there (<see cref="BoxAheadWatch.StopLitres"/> with <paramref name="reserve"/>, its reserve; 12-29, his: the plan
    /// should match what's done in the race).</summary>
    public static RacePlanFact? FromFuel(double fuelL, double tankL, double litresPerLap, int lapsLeft, double marginL, TyreRule tyres,
        Strategy strategy = Strategy.FullTanks, double spareL = 0, StopReserve? reserve = null)
    {
        ArgumentNullException.ThrowIfNull(tyres);
        if (fuelL < 0 || tankL <= 0 || litresPerLap <= 0 || lapsLeft < 1 || marginL < 0 || !(spareL >= 0))
        {
            return null;
        }
        Strategy plan = strategy is Strategy.AggressiveTwo or Strategy.FullThenEvenSpare ? strategy : Strategy.FullTanks;
        var stops = new List<int>(Briefing.MaxStints);
        var withTyres = new List<bool>(Briefing.MaxStints);
        StopReserve held = reserve ?? StopReserve.None;
        double tank = fuelL;
        int stint = StintLaps(tank, litresPerLap, marginL);
        int lap = 0, lapsOnSet = 0;
        while (lap + stint < lapsLeft && stops.Count < Briefing.MaxStints) // rule 2: at most a stop a stint
        {
            lap += stint;
            lapsOnSet += stint;
            tank -= stint * litresPerLap; // arriving in the box
            int rest = lapsLeft - lap;
            double needed = ((rest + held.Laps(rest)) * litresPerLap) - tank;
            double add = Math.Min(BoxAheadWatch.StopLitres(needed, tank, tankL, plan, spareL), Math.Max(0, tankL - tank));
            tank += add;
            // To the flag when the stop put in all the box call wanted, its reserve too (12-29: on a tank that held the laps but not
            // the reserve, Pocono's plan lost a stop the box call makes); else the laps to the box with the margin.
            stint = add >= needed - 1e-6 ? rest : Math.Max(1, Math.Min(rest, StintLaps(tank, litresPerLap, marginL)));
            int after = rest - stint; // laps left after the next stop: one stop covers them when they fit in a tank
            bool beforeLast = after > 0 && (after * litresPerLap) + marginL <= tankL;
            bool take = tyres.Take(lapsOnSet * litresPerLap, stint * litresPerLap)
                || (beforeLast && tyres.TakeBeforeShortLast(lapsOnSet * litresPerLap, rest * litresPerLap, after <= stint));
            stops.Add(lap);
            withTyres.Add(take);
            lapsOnSet = take ? 0 : lapsOnSet;
        }
        // With under two stops it's the same plan as Full tanks, and said so ("Full, then even, no stop" reads as a different plan).
        return new RacePlanFact(stops.Count >= 2 ? plan : Strategy.FullTanks, stops, withTyres);
    }

    /// <summary>Whole laps the fuel runs and still reaches the box with the margin; at least one. A fill of exactly n laps
    /// and the margin is n laps, not n - 1: (5 × 3.394 + 1 - 1) / 3.394 comes out 4.9999... in doubles (12-20, the
    /// fuel call's test found a 1 lap splash planned at the end), so a millionth of a lap is forgiven.</summary>
    public static int StintLaps(double fuelL, double litresPerLap, double marginL) =>
        Math.Max(1, (int)Math.Floor(((fuelL - marginL) / litresPerLap) + RoundingLaps));

    /// <summary>Doubles' rounding, in laps: far below any real fuel difference (a millionth of a lap is a few mL).</summary>
    private const double RoundingLaps = 1e-6;
}

/// <summary>The box call's road tyre rule (<see cref="BoxAheadWatch.Tyres"/>); ovals never in the plan (live, the box call goes by
/// the caution call's share, 12-28, which the grid can't know yet); free ones always
/// (<see cref="BoxAheadWatch.Free"/>, with the fill rate known).</summary>
internal sealed record TyreRule(bool Oval, double FullTankL, double LifePercent, double TyresS, PitRule Rule = PitRule.FuelThenTyres,
    double LitresPerS = 0)
{
    public bool Take(double ageL, double nextL) => !Oval
        && ((LitresPerS > 0 && BoxAheadWatch.Free(Rule, nextL / LitresPerS, TyresS))
            || BoxAheadWatch.Tyres(ageL, nextL, FullTankL, LifePercent, TyresS));

    /// <summary>At the stop before the last: the tyres a short last stint would have (<see cref="BoxAheadWatch.TyresBeforeShortLast"/>).</summary>
    public bool TakeBeforeShortLast(double ageL, double toFlagL, bool lastNotLonger) => !Oval
        && BoxAheadWatch.TyresBeforeShortLast(ageL, toFlagL, lastNotLonger, FullTankL, LifePercent, TyresS);
}
