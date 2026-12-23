namespace Soma.Tests;

/// <summary>Pit rules (his, 12-15: "need a pit rules option"; built 12-23): iRacing's default fuels, then changes tyres;
/// IMSA, NEC and DTM do both at once, so a stop is the longer of the two, and tyres are taken whenever the fill outlasts
/// them (his, 12-23: "change tires when they're free").</summary>
public class PitRuleTests
{
    [Theory]
    [InlineData("IMSA", PitRule.Together)]
    [InlineData("nec", PitRule.Together)]
    [InlineData(" DTM ", PitRule.Together)]
    [InlineData("", PitRule.FuelThenTyres)]
    [InlineData(null, PitRule.FuelThenTyres)]
    [InlineData("ROOKIE", PitRule.FuelThenTyres)]
    internal void TheSeriesTagNamesTheRule(string? tag, PitRule rule) => Assert.Equal(rule, PitRules.From(tag));

    /// <summary>The 12-20 IMSA race at the Glen says IMSA in its session info; the 10-20 hosted race says nothing.</summary>
    [Theory]
    [InlineData("glen_estimate_steps_back", PitRule.Together)]
    [InlineData("went_off", PitRule.FuelThenTyres)]
    internal void ReadFromTheSession(string fixture, PitRule rule) =>
        Assert.Equal(rule, Recordings.Loader(fixture).Frames().First().Info.Weekend.PitRule);

    /// <summary>The Glen 12-20, stop 3: 4 tyres done at 11.7 s, the 57 L at 2.6 L/s at 21.9 s. Together the stop is the fill;
    /// one after the other it's both.</summary>
    [Theory]
    [InlineData(PitRule.Together, 30 + (57 / 2.6))]
    [InlineData(PitRule.FuelThenTyres, 30 + (57 / 2.6) + 11.7)]
    internal void AStopIsTheLongerOrTheSum(PitRule rule, double seconds) =>
        Assert.Equal(seconds, BoxAheadWatch.StopSeconds(new StopPrior(30, 2.6), 57, 11.7, rule), 6);

    /// <summary>Free from 30.4 L at 2.6 L/s (11.7 s of fill), under IMSA rules only.</summary>
    [Theory]
    [InlineData(PitRule.Together, 21.9, 11.7, true)]
    [InlineData(PitRule.Together, 11.7, 11.7, true)]
    [InlineData(PitRule.Together, 10.0, 11.7, false)]
    [InlineData(PitRule.FuelThenTyres, 21.9, 11.7, false)]
    [InlineData(PitRule.Together, 21.9, 0, false)] // 0 = never tyres
    internal void TyresAreFreeWhenTheFillOutlastsThem(PitRule rule, double fillS, double tyresS, bool free) =>
        Assert.Equal(free, BoxAheadWatch.Free(rule, fillS, tyresS));

    /// <summary>The Glen's strategies (as <see cref="StrategyCompareTests.TheGlen"/>) under IMSA rules: Even stints' two stops
    /// each fill about 51 L (19.6 s), so both take the free tyres (one after the other, only the second did) and cost only
    /// their fill. Full tanks' last stop, a splash, is under 11.7 s of fill: tyres only by the set's life, as before.</summary>
    [Fact]
    public void TheGlenUnderImsaRules()
    {
        var plan = new RacePlan(54, null, false, 54, 187.6, 2, 0, 54);
        var stop = new StopModel(32.7, 2.6, 11.7, TyresHere: true, FullTankL: 106, TyreLifePercent: 150, PitRule.Together);
        List<StrategyLine> lines = Briefing.Compare(plan, 84.8, 102.6, 3.394, stop);
        StrategyLine even = lines.Single(l => l.Strategy == Strategy.Aggressive), full = lines.Single(l => l.Strategy == Strategy.FullTanks);
        Assert.Equal([true, true], even.Stops.Select(s => s.Tyres));
        Assert.All(even.Stops, s => Assert.Equal(32.7 + (s.Litres / 2.6), s.Seconds, 6));
        Assert.Equal([true, false], full.Stops.Select(s => s.Tyres));
        Assert.Equal(32.7 + (full.Stops[0].Litres / 2.6), full.Stops[0].Seconds, 6);
    }
}
