using Soma.App;

namespace Soma.Tests;

/// <summary>The race plan on the grid (his, 12-14): the strategy he saved, the laps it stops on, its tyres.</summary>
public class RacePlanTests
{
    [Theory]
    [InlineData(Strategy.FullTanks, new[] { 24 }, new[] { true }, "Plan: Full tanks, one stop, lap 24, 4 tyres")]
    [InlineData(Strategy.FullTanks, new[] { 24 }, new[] { false }, "Plan: Full tanks, one stop, lap 24, fuel only")]
    [InlineData(Strategy.Aggressive, new[] { 18, 36 }, new[] { false, true }, "Plan: Even stints, 2 stops, laps 18 and 36, tyres at 36")]
    [InlineData(Strategy.AggressiveTwo, new[] { 24, 39 }, new[] { true, true }, "Plan: Full, then even, 2 stops, laps 24 and 39, tyres at each")]
    [InlineData(Strategy.OneStopFewer, new int[0], new bool[0], "Plan: Save a stop, no stop, fuel to the end")]
    internal void Says(Strategy strategy, int[] laps, bool[] tyres, string said) =>
        Assert.Equal(said, new RacePlanFact(strategy, laps, tyres).ToSpeech());

    /// <summary>Full, then even at the Glen (12-14 briefing): L1-24, L25-39, L40-54: stops at the end of laps 24 and 39.</summary>
    [Fact]
    public void StopsAreWhereStintsEnd()
    {
        var line = new StrategyLine(Strategy.AggressiveTwo, 102.6, [24, 15, 15], [84.8, 51.4, 51.4],
            [new StopCost(51.4, false, 52), new StopCost(51.4, true, 73)], 0);
        (int[] laps, bool[] tyres) = SavedRacePlan.StopsOf(line);
        Assert.Equal([24, 39], laps);
        Assert.Equal([false, true], tyres);
    }

    /// <summary>Said a day after saving, not after.</summary>
    [Fact]
    public void APlanHoldsADay()
    {
        var saved = new SavedRacePlan(435, 156, new DateTime(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc)) { StopLaps = [24], StopTyres = [true] };
        Assert.NotNull(saved.GridCall(saved.SavedUtc.AddHours(23)));
        Assert.Null(saved.GridCall(saved.SavedUtc.AddHours(25)));
        Assert.Null((saved with { StopLaps = [] }).GridCall(saved.SavedUtc));
    }
}
