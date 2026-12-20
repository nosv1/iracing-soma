namespace Soma.Tests;

/// <summary>The plan on the grid when none is saved (his, 12-19): Full tanks from the fuel in the car.</summary>
public class GridPlanTests
{
    private static readonly TyreRule Road30 = new(Oval: false, FullTankL: 106, LifePercent: 30, TyresS: 21);
    private static readonly TyreRule Road150 = Road30 with { LifePercent = 150 };

    /// <summary>Ricard 12-19, his pit test: 15 L, 3.58 L a lap, 10 laps, 1 L margin: 3 laps, then one stop fills the 7
    /// left; a set lasting 30 % (31.8 L) runs out in 35.8 L, so tyres.</summary>
    [Fact]
    public void RicardPitTest()
    {
        RacePlanFact plan = GridPlan.FullTanks(15, 106, 3.58, 10, 1.0, Road30)!;
        Assert.Equal([3], plan.StopLaps);
        Assert.Equal("Plan: Full tanks, one stop, lap 3, 4 tyres", plan.ToSpeech());
        Assert.Equal("Plan: Full tanks, one stop, lap 3, fuel only", GridPlan.FullTanks(15, 106, 3.58, 10, 1.0, Road150)!.ToSpeech());
    }

    /// <summary>Full tank for a race it covers: no stop, never Save a stop.</summary>
    [Fact]
    public void FullTankNoStop() =>
        Assert.Equal("Plan: Full tanks, no stop, fuel to the end", GridPlan.FullTanks(106, 106, 3.58, 20, 1.0, Road150)!.ToSpeech());

    /// <summary>The Glen 90 min (12-15): 84.8 L, 3.39 L a lap, 54 laps: 24 laps a tank with the margin, so laps 24 and 48;
    /// the second stop's fill is the 6 laps left and the margin. A set lasting 150 % of 106 L (159 L) would run 163 L
    /// over the first two stints, so tyres at the first stop, as his saved Glen plan had.</summary>
    [Fact]
    public void TwoFullTanksThenTheRest()
    {
        RacePlanFact plan = GridPlan.FullTanks(84.8, 84.8, 3.39, 54, 1.0, Road150)!;
        Assert.Equal([24, 48], plan.StopLaps);
        Assert.Equal([true, false], plan.StopTyres);
    }

    /// <summary>Unknown burn, laps or tank: no plan.</summary>
    [Theory]
    [InlineData(15, 106, 0, 10)]
    [InlineData(15, 106, 3.58, 0)]
    [InlineData(15, 0, 3.58, 10)]
    public void NothingKnownNoPlan(double fuelL, double tankL, double perLap, int lapsLeft) =>
        Assert.Null(GridPlan.FullTanks(fuelL, tankL, perLap, lapsLeft, 1.0, Road150));
}
