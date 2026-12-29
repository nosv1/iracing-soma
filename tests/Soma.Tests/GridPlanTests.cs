namespace Soma.Tests;

/// <summary>The plan on the grid when none is saved (his, 12-19): Full tanks from the fuel in the car.</summary>
public class GridPlanTests
{
    private static readonly TyreRule Road30 = new(Oval: false, FullTankL: 106, LifePercent: 30, TyresS: 21);
    private static readonly TyreRule Road150 = Road30 with { LifePercent = 150 };

    /// <summary>The box call's reserve by default: 0.3 laps spare, 3 % over the burn on the laps after a stop.</summary>
    private static readonly StopReserve BoxCalls = new(0.3, 3);

    /// <summary>Ricard 12-19, his pit test: 15 L, 3.58 L a lap, 10 laps, 1 L margin: 3 laps, then one stop fills the 7
    /// left; a set lasting 30 % (31.8 L) runs out in 35.8 L, so tyres.</summary>
    [Fact]
    public void RicardPitTest()
    {
        RacePlanFact plan = GridPlan.FromFuel(15, 106, 3.58, 10, 1.0, Road30)!;
        Assert.Equal([3], plan.StopLaps);
        Assert.Equal("Plan: Full tanks, one stop, lap 3, 4 tyres", plan.ToSpeech());
        Assert.Equal("Plan: Full tanks, one stop, lap 3, fuel only", GridPlan.FromFuel(15, 106, 3.58, 10, 1.0, Road150)!.ToSpeech());
    }

    /// <summary>Full tank for a race it covers: no stop, never Save a stop.</summary>
    [Fact]
    public void FullTankNoStop() =>
        Assert.Equal("Plan: Full tanks, no stop, fuel to the end", GridPlan.FromFuel(106, 106, 3.58, 20, 1.0, Road150)!.ToSpeech());

    /// <summary>The Glen 90 min (12-15): 84.8 L, 3.39 L a lap, 54 laps: 24 laps a tank with the margin, so laps 24 and 48;
    /// the second stop's fill is the 6 laps left and the margin. A set lasting 150 % of 106 L (159 L) would run 163 L
    /// over the first two stints, so tyres at the first stop, as his saved Glen plan had.</summary>
    [Fact]
    public void TwoFullTanksThenTheRest()
    {
        RacePlanFact plan = GridPlan.FromFuel(84.8, 84.8, 3.39, 54, 1.0, Road150)!;
        Assert.Equal([24, 48], plan.StopLaps);
        Assert.Equal([true, false], plan.StopTyres);
    }

    /// <summary>Full, then even with spare (his default, 12-27), the same Glen race with 10 minutes spare (10 × 60 ÷ 102.6 × 3.39 =
    /// 19.8 L): lap 24 as before, arriving with 3.44 L. As the box call fills (12-29: the box call's reserve, 0.3 laps and 3 % over
    /// on the 30 laps after, and what he arrives with): 30 laps need 102.3 L more in two stops, 51.1 L each; the first takes 71 L
    /// with the spare (74.4 L in the tank), 21 laps with the margin, so lap 45 (lap 44 when the fill was taken as the whole tank).</summary>
    [Fact]
    public void FullThenEvenWithTheSpare()
    {
        RacePlanFact plan = GridPlan.FromFuel(84.8, 84.8, 3.39, 54, 1.0, Road150, Strategy.FullThenEvenSpare, 19.8, BoxCalls)!;
        Assert.Equal([24, 45], plan.StopLaps);
        Assert.StartsWith("Plan: Full, then even with spare, 2 stops", plan.ToSpeech(), StringComparison.Ordinal);
        Assert.Equal([24, 39], GridPlan.FromFuel(84.8, 84.8, 3.39, 54, 1.0, Road150, Strategy.AggressiveTwo, 19.8)!.StopLaps); // no spare, no reserve: 50 L on the 3.44 he arrives with, 15 laps
        Assert.Equal([24, 48], GridPlan.FromFuel(84.8, 84.8, 3.39, 54, 1.0, Road150, Strategy.OneStopFewer, 19.8)!.StopLaps); // Full tanks
    }

    /// <summary>Motegi 90 min, Full, then even (12-28): 51 laps at 3.316 L, 84.8 L, 20 L spare. Lap 25, arriving with 1.9 L; as the box
    /// call fills (12-29), 87.9 L more with its reserve, two stops: 64 L, 19 laps, so lap 44, then 7 laps. With a set lasting 155 %
    /// (164.3 L) the set runs out at the last stop (169.1 L by the flag): four tyres went on for the last 7 laps. A new set at lap 25
    /// runs 26 laps (86.2 L), so tyres there and the last stop fuel only (his old sheet's flex stint).</summary>
    [Fact]
    public void TyresAtTheStopBeforeAShortLastStint()
    {
        RacePlanFact plan = GridPlan.FromFuel(84.8, 84.8, 3.316, 51, 1.0, Road150 with { LifePercent = 155 }, Strategy.FullThenEvenSpare, 20, BoxCalls)!;
        Assert.Equal([25, 44], plan.StopLaps);
        Assert.Equal([true, false], plan.StopTyres);
    }

    /// <summary>Pocono's ARCA tank and burn (35.4 L, 2.04 L a lap, an oval's 1.1-lap margin; 12-29, the `20261209-195604` golden lost
    /// a stop): 33 laps from full, lap 16 the first stop, 17 laps left. A tank holds 17.3 laps, but not with the box call's reserve on
    /// an oval (0.3 spare, the overtime lap, 3 % over the 17: 18.8 laps), so the box call brims it and a splash follows. Counted on the
    /// tank alone the plan made it one stop; with the reserve, as the box call does, two.</summary>
    [Fact]
    public void TheLastStintHoldsTheBoxCallsReserve()
    {
        var oval = new TyreRule(Oval: true, FullTankL: 35.4, LifePercent: 150, TyresS: 21);
        Assert.Equal([16, 32], GridPlan.FromFuel(35.38, 35.38, 2.04, 33, 1.1 * 2.04, oval, Strategy.FullTanks, 0, new StopReserve(1.3, 3))!.StopLaps);
        Assert.Equal([16], GridPlan.FromFuel(35.38, 35.38, 2.04, 33, 1.1 * 2.04, oval)!.StopLaps); // no reserve: the tank holds the 17
    }

    /// <summary>Unknown burn, laps or tank: no plan.</summary>
    [Theory]
    [InlineData(15, 106, 0, 10)]
    [InlineData(15, 106, 3.58, 0)]
    [InlineData(15, 0, 3.58, 10)]
    public void NothingKnownNoPlan(double fuelL, double tankL, double perLap, int lapsLeft) =>
        Assert.Null(GridPlan.FromFuel(fuelL, tankL, perLap, lapsLeft, 1.0, Road150));
}
