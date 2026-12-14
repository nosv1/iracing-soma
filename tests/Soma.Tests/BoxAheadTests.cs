namespace Soma.Tests;

/// <summary>Box ahead of the class leader (Chris, 12-13, from his old endurance sheet).</summary>
public class BoxAheadTests
{
    [Theory]
    [InlineData(BoxAheadCall.Within, 3, "Box within 3 laps to stay ahead of the leader")]
    [InlineData(BoxAheadCall.Within, 1, "Box this lap to stay ahead of the leader")]
    [InlineData(BoxAheadCall.Missed, 0, "Too late to box ahead of the leader. Stay out till they're by")]
    [InlineData(BoxAheadCall.LeaderBy, 0, "Leader's by. Box this lap")]
    internal void Says(BoxAheadCall call, int laps, string said) => Assert.Equal(said, new BoxAheadFact(call, laps).ToSpeech());

    /// <summary>The leader 60 s back on the road, a 40 s stop, 3 s clear: 17 s of cushion, gone at 6 s a lap in 3 laps.</summary>
    [Theory]
    [InlineData(60, 40, 3, 6.0, 3)]
    [InlineData(60, 40, 3, 17.0, 1)]
    [InlineData(60, 40, 3, 100.0, 1)]
    [InlineData(43, 40, 3, 6.0, 0)] // no cushion left: too late
    [InlineData(30, 40, 3, 6.0, 0)]
    internal void LapsUntilTheWindowCloses(double behindS, double stopS, double marginS, double gainS, int laps) =>
        Assert.Equal(laps, BoxAheadWatch.LapsLeft(behindS, stopS, marginS, gainS));

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-0.5)] // he's the quicker one
    internal void NotClosingIsNoCall(double? gainS) => Assert.Null(BoxAheadWatch.LapsLeft(60, 40, 3, gainS));

    [Fact]
    public void AnUnknownStopIsNoCall() => Assert.Null(BoxAheadWatch.LapsLeft(60, double.NaN, 3, 6));

    /// <summary>The Glen in the Merc (12-13): 29 s lane + 1.0 box in + 1.4 launch + 1.3 fill fixed, 2.6 L/s; 52 L and tyres.</summary>
    [Fact]
    public void AStopIsTheFixedPartTheFillAndTheTyres() =>
        Assert.Equal(32.7 + 20 + 21, BoxAheadWatch.StopSeconds(new StopPrior(32.7, 2.6), 52, 21), 6);

    [Fact]
    public void FuelOnlyLeavesTheTyresOut() =>
        Assert.Equal(32.7 + 20, BoxAheadWatch.StopSeconds(new StopPrior(32.7, 2.6), 52, 0), 6);
}

/// <summary>Lap by lap with a stop due (12-13, his): every lap from 3 out; missed, once, then once when the leader is by.</summary>
public class BoxAheadStepTests
{
    private static List<string> Said(BoxAheadWatch watch, params (bool By, int? Laps)[] laps) =>
        laps.Select(l => watch.Step(l.By, l.Laps, lapsOfFuel: 10)?.ToSpeech()).OfType<string>().ToList();

    [Fact]
    public void EveryLapFromThreeOut() =>
        Assert.Equal(["Box within 3 laps to stay ahead of the leader", "Box within 2 laps to stay ahead of the leader",
            "Box this lap to stay ahead of the leader"],
            Said(new BoxAheadWatch(), (false, 5), (false, 4), (false, 3), (false, 2), (false, 1)));

    [Fact]
    public void MissedItStaysOutUntilTheLeaderIsBy() =>
        Assert.Equal(["Box this lap to stay ahead of the leader", "Too late to box ahead of the leader. Stay out till they're by",
            "Leader's by. Box this lap"],
            Said(new BoxAheadWatch(), (false, 1), (false, 0), (false, 0), (false, 0), (true, null), (true, null)));

    [Fact]
    public void TheLeaderAlreadyByWithNoMissIsQuiet() =>
        Assert.Empty(Said(new BoxAheadWatch(), (true, null), (true, null)));

    /// <summary>The leader pits: the cushion comes back, and so does the countdown.</summary>
    [Fact]
    public void TheCushionComingBackStartsItAgain() =>
        Assert.Equal(["Too late to box ahead of the leader. Stay out till they're by", "Box within 2 laps to stay ahead of the leader"],
            Said(new BoxAheadWatch(), (false, 0), (false, 20), (false, 2)));

    [Fact]
    public void FuelRunningOutFirstIsTheFuelCalls() =>
        Assert.Null(new BoxAheadWatch().Step(false, 3, lapsOfFuel: 2.4));

    [Fact]
    public void ItsASetting() =>
        Assert.Equal("Box within 5 laps to stay ahead of the leader", new BoxAheadWatch { WithinLaps = 5 }.Step(false, 5, 10)?.ToSpeech());
}
