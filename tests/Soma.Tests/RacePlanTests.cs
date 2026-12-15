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

    /// <summary>12-14, his AI test: confirming another track's strategy (the Nordschleife, still in the briefing) undid
    /// the Glen's, so Soma never set the service. A saved plan confirms its own track and car.</summary>
    [Fact]
    public void APlanConfirmsItsOwnTrackAndCar()
    {
        DateTime at = new(2026, 12, 14, 18, 59, 0, DateTimeKind.Utc);
        SavedRacePlan[] plans = [new(435, 156, at), new(252, 208, at.AddMinutes(1))];
        Assert.Equal(435, SavedRacePlan.For(plans, 435, 156, at.AddMinutes(10))?.TrackId);
        Assert.Null(SavedRacePlan.For(plans, 435, 999, at.AddMinutes(10)));
        Assert.Null(SavedRacePlan.For(plans, 435, 156, at.AddHours(25)));
    }

    /// <summary>12-14: he pitted first, so no car had taught pit entry and "Box, box" never came. races.db's is the prior
    /// until 3 cars pit live.</summary>
    [Fact]
    public void PitEntryFallsBackToRacesDb()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        Assert.Null(session.PitEntryPct);
        session.PriorPitEntryPct = 0.9534;
        Assert.Equal(0.9534, session.PitEntryPct);
        Assert.Equal(0.9534, Session.MedianPct([0.0376, 0.9532, 0.9534, 0.9534, 0.9535])!.Value, 6);
    }

    /// <summary>12-14: pit exit's clock (Leave or lose a lap, through the corners) from the exits on record until 3 cars
    /// leave live.</summary>
    [Fact]
    public void PitExitClockFallsBackToRacesDb()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        Assert.Null(session.PitExitEstS);
        session.PriorPitExitEstS = 4.2;
        Assert.Equal(4.2, session.PitExitEstS);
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
