namespace Soma.Tests;

/// <summary>The costed strategies (12-29, his): the same strategies again, priced with the fuel's weight and the tyres' wear,
/// listed below the plain ones; the tyres chosen by price, every combination, a set's life a hard limit.</summary>
public class CostedStrategiesTests
{
    /// <summary>Motegi, his 90 min plan (12-28): 51 laps at 3.316 L, 84.8 L tank, the Merc's 106 L as built, tyres after fuel at 21 s.</summary>
    private static readonly RacePlan Motegi = new(51, null, false, 51, 171.0, 2, 0, 51);

    private static StopModel MotegiStop(double lifePercent = 160) =>
        new(23.2, 2.6, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: lifePercent);

    private static List<StrategyLine> MotegiLines(LapCosts costs, double lifePercent = 160) =>
        Briefing.Compare(Motegi, 84.8, 108.65, 3.316, MotegiStop(lifePercent), new FuelRun(0.27, 1.0) { SpareL = 20 }, costs);

    /// <summary>Motegi after practice (12-28): his falloff read about zero at the measured fuel cost; 21 s of tyres buys nothing.</summary>
    [Fact]
    public void NoFalloffNoTyres()
    {
        bool[]? tyres = CostedTyres.Cheapest(new TyreChoice(25, 82.9, [new TyreStop(21, 26)], 0) { PerLap = 3.316, LifeL = 169.6 });
        Assert.Equal([false], tyres ?? []);
    }

    /// <summary>The example he was given (12-29): 0.05 s a lap per lap, a set 25 laps old and 26 to go. Kept: 0.05 × (26 × 25 + 325)
    /// = 48.75 s of wear; changed: 21 s and 0.05 × 325 = 16.25 s. The new set gains 32.5 s against 21 s in the box.</summary>
    [Fact]
    public void AWornSetIsChangedWhenItPays()
    {
        bool[]? tyres = CostedTyres.Cheapest(new TyreChoice(25, 82.9, [new TyreStop(21, 26)], 0.05) { PerLap = 3.316, LifeL = 0 });
        Assert.Equal([true], tyres ?? []);
        Assert.Equal(48.75, CostedTyres.WearS(25, 26, 0.05), 6);
        Assert.Equal(16.25, CostedTyres.WearS(0, 26, 0.05), 6);
    }

    /// <summary>A set's life is a hard limit: no falloff, but 80 L on the set and 30 L to go past a 100 L life takes the tyres.</summary>
    [Fact]
    public void ASetPastItsLifeIsNeverAChoice()
    {
        bool[]? tyres = CostedTyres.Cheapest(new TyreChoice(24, 80, [new TyreStop(21, 9)], 0) { PerLap = 3.3, LifeL = 100 });
        Assert.Equal([true], tyres ?? []);
    }

    /// <summary>Every combination is priced (12-29), not stop by stop: a 30-lap set, then stints of 20, 1 and 30 at 0.1 s a lap per
    /// lap and 21 s a change. The pick is the cheapest of all eight: tyres at stops 1 and 3, 42 + 0.1 × (190 + 20 + 435) = 106.5 s,
    /// against 107.5 s at stops 1 and 2 (the one-lap stint on the new set ages the last) and 148.5 s for one change.</summary>
    [Fact]
    public void EveryCombinationIsPriced()
    {
        var choice = new TyreChoice(30, 0, [new TyreStop(21, 20), new TyreStop(21, 1), new TyreStop(21, 30)], 0.1) { PerLap = 3, LifeL = 0 };
        bool[]? tyres = CostedTyres.Cheapest(choice);
        Assert.NotNull(tyres);
        Assert.Equal([true, false, true], tyres);
        double Total(bool[] pick)
        {
            double s = 0;
            int age = choice.AgeLaps;
            for (int i = 0; i < pick.Length; i++)
            {
                s += pick[i] ? choice.Stops[i].TyresS : 0;
                age = pick[i] ? 0 : age;
                s += CostedTyres.WearS(age, choice.Stops[i].LapsAfter, choice.TyreSPerLap);
                age += choice.Stops[i].LapsAfter;
            }
            return s;
        }
        bool[][] all = [.. Enumerable.Range(0, 8).Select(m => Enumerable.Range(0, 3).Select(i => (m & (1 << i)) != 0).ToArray())];
        Assert.Equal(all.Min(Total), Total(tyres), 6);
    }

    /// <summary>Free tyres (fuel and tyres together, the fill outlasting them) are taken: the same time on a fresher set.</summary>
    [Fact]
    public void FreeTyresAreTaken()
    {
        bool[]? tyres = CostedTyres.Cheapest(new TyreChoice(25, 82.9, [new TyreStop(0, 26)], 0) { PerLap = 3.316, LifeL = 0 });
        Assert.Equal([true], tyres ?? []);
    }

    /// <summary>Rule 2: more than six stops priced together is past the bound; the caller keeps the life rule.</summary>
    [Fact]
    public void PastSixStopsTheLifeRuleStays()
    {
        var stops = Enumerable.Repeat(new TyreStop(21, 10), CostedTyres.MaxStops + 1).ToList();
        Assert.Null(CostedTyres.Cheapest(new TyreChoice(10, 30, stops, 0.05) { PerLap = 3, LifeL = 0 }));
    }

    /// <summary>A falloff below zero (Ricard's warm-up, 12-19) reads as none; a fuel cost below zero isn't usable.</summary>
    [Fact]
    public void CostsAreChecked()
    {
        Assert.Equal(new LapCosts(0.01, 0), LapCosts.Of(0.01, -0.091));
        Assert.Equal(new LapCosts(0.01, 0), LapCosts.Of(0.01, null));
        Assert.Null(LapCosts.Of(-0.01, 0.05));
        Assert.Null(LapCosts.Of(double.NaN, 0.05));
    }

    /// <summary>Motegi (his, 12-29: "list them below the existing strategies"): five plain lines, then their five costed twins in
    /// the same order, the same stints and fuel. No falloff: each costed total is its twin's and the fuel's weight, as the tyres
    /// are the same (his 160 % fits the race).</summary>
    [Fact]
    public void TheCostedLinesFollowThePlainOnes()
    {
        List<StrategyLine> lines = MotegiLines(new LapCosts(0.01, 0));
        Assert.Equal(10, lines.Count);
        Assert.All(lines.Take(5), l => Assert.False(l.Costed));
        Assert.All(lines.Skip(5), l => Assert.True(l.Costed));
        Assert.Equal(lines.Take(5).Select(l => l.Strategy), lines.Skip(5).Select(l => l.Strategy));
        foreach ((StrategyLine plain, StrategyLine costed) in lines.Take(5).Zip(lines.Skip(5)))
        {
            Assert.Equal(plain.StintLaps, costed.StintLaps);
            Assert.Equal(plain.FuelL, costed.FuelL);
            Assert.Equal(plain.Stops.Select(s => s.Tyres), costed.Stops.Select(s => s.Tyres));
            Assert.Equal(plain.TotalS + costed.FuelS, costed.TotalS, 6);
            Assert.Equal(0, costed.WearS, 6);
        }
    }

    /// <summary>The baseline, half the tank as filled (42.4 L) and mid-stint (his, 12-29). Full tanks, 25, 25 and 1 laps from 83.9 L at
    /// the green: the first stint averages 42.5 L (+0.05 L), the second 43.4 (+0.96), the last lap 3.3 (−39.1): −13.9 L-laps × 0.75
    /// kg × 0.01 s, about −0.1 s. Even stints carry less on an average lap than full tanks.</summary>
    [Fact]
    public void FuelWeightAgainstHalfTheTank()
    {
        List<StrategyLine> lines = MotegiLines(new LapCosts(0.01, 0));
        StrategyLine full = lines.Single(l => l.Costed && l.Strategy == Strategy.FullTanks);
        StrategyLine even = lines.Single(l => l.Costed && l.Strategy == Strategy.Aggressive);
        Assert.InRange(full.FuelS, -0.2, 0);
        Assert.True(even.FuelS < full.FuelS);
    }

    /// <summary>The life alone (mutation testing's holes, 01-02): no wear, so price never asks for tyres, but at 155 % (164.3 L of the
    /// Merc's 106 L as built) the race's 169.1 L is past a set's life, and Even stints changes once.</summary>
    [Fact]
    public void TheLifeAloneForcesAChange()
    {
        StrategyLine even = MotegiLines(new LapCosts(0.01, 0), lifePercent: 155).Single(l => l.Costed && l.Strategy == Strategy.Aggressive);
        Assert.Equal(1, even.Stops.Count(s => s.Tyres));
    }

    /// <summary>Tyres by price at Motegi: with 155 % (164.3 L, the race's 169.1 L past it) Even stints (16, 17, 18) must change once.
    /// At 0.05 s a lap per lap, at stop 1: 21 + 6 + 6.8 + 22.95 = 56.75 s; at stop 2: 21 + 6 + 20.4 + 7.65 = 55.05 s; both: 62.45 s.
    /// Stop 2 is cheapest, as the life rule's choice. Its wear against mid-stint (a full tank's 25 laps halved, 12.5):
    /// 34.05 − 51 × 12.5 × 0.05 = 2.175 s.</summary>
    [Fact]
    public void TheCostedTyresAtMotegi()
    {
        List<StrategyLine> lines = MotegiLines(new LapCosts(0.01, 0.05), lifePercent: 155);
        StrategyLine even = lines.Single(l => l.Costed && l.Strategy == Strategy.Aggressive);
        Assert.Equal([16, 17, 18], even.StintLaps);
        Assert.Equal([false, true], even.Stops.Select(s => s.Tyres));
        Assert.Equal(6 + 20.4 + 7.65 - (51 * 12.5 * 0.05), even.WearS, 6);
    }
}
