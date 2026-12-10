namespace Soma.Tests;

/// <summary>Chris, 12-08: never "percent to go". A percentage milestone is said as what's left in
/// the race's own terms: time in a timed race, laps in a lap race.</summary>
public class MilestoneSpeechTests
{
    private static string Say(RaceDistanceMilestone milestone, DurationType type, double? timeLeftS, int? lapsLeft) =>
        new MilestoneFact(milestone, type, timeLeftS, lapsLeft).ToSpeech();

    [Fact]
    public void QuarterLeftInATimedRaceIsMinutes() =>
        Assert.Equal("15 minutes left", Say(new PercentRemainingMilestone(0.25), DurationType.Timed, 15 * 60 - 20, 9));

    [Fact]
    public void QuarterLeftInALapRaceIsLaps() =>
        Assert.Equal("25 laps to go", Say(new PercentRemainingMilestone(0.25), DurationType.Laps, 2400, 25));

    [Fact]
    public void HalfwayIsSaidAsHalfway()
    {
        Assert.Equal("Halfway home, 30 minutes left", Say(new PercentRemainingMilestone(0.5), DurationType.Timed, 30 * 60 + 10, 20));
        Assert.Equal("Halfway home, 20 laps to go", Say(new PercentRemainingMilestone(0.5), DurationType.Laps, 4000, 20));
        Assert.Equal("12 laps to go", Say(new PercentRemainingMilestone(0.25), DurationType.Laps, 4000, 12));
    }

    [Fact]
    public void OneOfEach()
    {
        Assert.Equal("1 minute left", Say(new PercentRemainingMilestone(0.1), DurationType.Timed, 70, 1));
        Assert.Equal("Last lap", Say(new PercentRemainingMilestone(0.1), DurationType.Laps, 90, 1));
        Assert.Equal("Last lap", Say(new LapsRemainingMilestone(1), DurationType.Timed, 90, 1));
        Assert.Equal("5 laps to go", Say(new LapsRemainingMilestone(5), DurationType.Timed, 400, 5));
    }

    [Fact]
    public void NothingToSayWithoutTheNumber() =>
        Assert.Null(MilestoneFact.From(new PercentRemainingMilestone(0.25), DurationType.Timed, null, null));
}
