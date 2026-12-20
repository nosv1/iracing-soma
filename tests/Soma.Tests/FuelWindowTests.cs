namespace Soma.Tests;

/// <summary>The fuel window and the laps spare to stop early (his, 12-20, the Glen IMSA race: 106 L tank, 3.26 L a lap on
/// drys, a full tank 32 laps with the 1 L margin, 85 laps).</summary>
public class FuelWindowTests
{
    /// <summary>On the grid, full: 32 + 2 × 32 = 96 laps for 85, 2 stops, 11 laps spare. After stop 1 on lap 29 (56 left):
    /// 32 + 32 − 56 = 8. After the spin stop on lap 37 filled him again (48 left): 32 + 32 − 48 = 16. On lap 21 with 12
    /// laps of fuel (65 left): 12 + 64 − 65 = 11, the window's first lap.</summary>
    [Theory]
    [InlineData(32, 85, 2, 11)]
    [InlineData(32, 56, 1, 8)]
    [InlineData(32, 48, 1, 16)]
    [InlineData(12, 65, 2, 11)]
    public void PotAtTheGlen(int fuelLaps, int lapsLeft, int stops, int spare) =>
        Assert.Equal((stops, spare), FuelWindowWatch.Pot(new StintCounts(1, fuelLaps, 32, lapsLeft)));

    /// <summary>The error bar: the spare at the highest burn to the lowest's; no lowest yet, the bar is the one number;
    /// the lowest needing fewer stops straddles a stop count, so nothing is certain.</summary>
    [Fact]
    public void RangeFromTheHighestBurnToTheLowest()
    {
        Assert.Equal((2, 11, 14), FuelWindowWatch.Range(new StintCounts(1, 32, 32, 85), new StintCounts(1, 33, 33, 85), out bool split));
        Assert.False(split);
        Assert.Equal((2, 11, 11), FuelWindowWatch.Range(new StintCounts(1, 32, 32, 85), null, out split));
        Assert.False(split);
        Assert.Equal((3, 29, 29), FuelWindowWatch.Range(new StintCounts(1, 30, 30, 91), new StintCounts(1, 31, 31, 91), out split));
        Assert.True(split); // 91 laps: 3 stops at 30 laps a tank, 2 at 31
    }

    [Fact]
    public void NoPotWhenTheFuelReachesTheEnd() => Assert.Null(FuelWindowWatch.Pot(new StintCounts(1, 30, 32, 30)));

    /// <summary>The window and the box call's "boxing now adds a stop" are one rule: boxing at the end of this lap adds no
    /// stop exactly when the spare covers the laps of fuel left unrun (all but this one).</summary>
    [Fact]
    public void WindowOpenIsBoxingNowAddsNoStop()
    {
        for (int tank = 10; tank <= 40; tank += 3)
        {
            for (int fuel = 2; fuel <= tank; fuel++)
            {
                for (int left = fuel + 1; left <= 150; left++)
                {
                    var pot = FuelWindowWatch.Pot(new StintCounts(1, fuel, tank, left))!.Value;
                    Assert.Equal(!BoxAheadWatch.Compare(1, fuel, tank, left).AddsAStop, pot.Spare >= fuel - 1);
                }
            }
        }
    }

    [Fact]
    public void Says()
    {
        Assert.Equal("Fuel window open, box by lap 31", new FuelWindowFact(31).ToSpeech());
        Assert.Equal("Box up to 9 laps early now, was 12", new SpareFact(9, 12, 61).ToSpeech());
        Assert.Equal("Box up to 1 lap early now, was 3", new SpareFact(1, 3, 61).ToSpeech());
        Assert.Equal("No room to box early, box on lap 61", new SpareFact(0, 2, 61).ToSpeech());
        Assert.Equal("2 stops now, box up to 30 laps early", new SpareFact(30, 1, 40, 2).ToSpeech());
        Assert.Equal("One stop now, box up to 5 laps early", new SpareFact(5, 0, 40, 1).ToSpeech());
        Assert.Equal("This stint will be 59 minutes, box up to 8 laps early",
            new Stint(false, Minutes: 59, Leaving: true) { SpareLaps = 8 }.Say());
        Assert.Equal("Plan: Full tanks, 2 stops, laps 31 and 63, tyres at each. You can box up to 11 laps early",
            new RacePlanFact(Strategy.FullTanks, [31, 63], [true, true]) { SpareLaps = 11 }.ToSpeech());
    }
}
