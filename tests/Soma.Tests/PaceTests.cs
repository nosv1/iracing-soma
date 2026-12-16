namespace Soma.Tests;

/// <summary>Catching or managing (Chris, 12-09): after 3 laps without a catch the car-ahead calls
/// fall silent until a catch; the fastest car behind is said, falling silent after 3 laps of nobody
/// gaining.</summary>
public class PaceTests
{
    /// <summary>12-10, his: "you're pulling away from the guy behind you", and getting lapped said like fastest behind.</summary>
    [Fact]
    public void PullingAwayAndBeingLapped()
    {
        Assert.Equal("You're pulling away from P10", new PullingAwayFact(10, 3).ToSpeech());
        Assert.Equal("At this pace, the leader will lap you in 6 laps", new LappedFact(1, 0, 6).ToSpeech());
        Assert.Equal("At this pace, the leader will lap you next lap", new LappedFact(1, 0, 1).ToSpeech());
    }

    [Fact]
    public void AheadFallsSilentAfterThreeLapsUntilACatch()
    {
        var pace = new PaceWatch();
        Assert.Equal([true, true, true, false, false], Enumerable.Range(0, 5).Select(_ => pace.StillCatching()).ToList());
        pace.Caught();
        Assert.True(pace.StillCatching());
    }

    [Fact]
    public void QuietAfterIsASetting()
    {
        var pace = new PaceWatch { QuietAfterLaps = 1 };
        Assert.True(pace.StillCatching());
        Assert.False(pace.StillCatching());
    }

    [Theory]
    [InlineData(0.4, 1.8, "P5 behind is faster than you by 0.4 seconds a lap")]
    [InlineData(-0.2, 3.0, "Fastest behind is P5, 0.2 slower")]
    [InlineData(0.01, 3.0, "Fastest behind is P5, 0.0 slower")]
    public void BehindWording(double gained, double gap, string said) =>
        Assert.Equal(said, new BehindFact(5, gained, gap).ToSpeech());

    /// <summary>12-09: after a pass, the total iRating for finishing in the place ahead. 12-10: the gap only when
    /// he can't see it, and his pace against theirs.</summary>
    [Theory]
    [InlineData(4, 4.6, 0.3, 14.2, "Gap to P4 ahead is 4.6 seconds, you're 0.3 a lap quicker, plus 14 iRating available")]
    [InlineData(4, null, -0.2, 14.2, "P4 ahead, they're 0.2 a lap quicker, plus 14 iRating available")]
    [InlineData(2, null, 0.02, 14.2, "P2 to P4 group ahead, even pace with P4, plus 14 iRating available")]
    [InlineData(4, null, null, -4.8, "P4 ahead, still minus 5 iRating there")]
    public void PassSaysPaceAndTheIRatingAvailable(int front, double? gap, double? pace, double iRating, string said) =>
        Assert.Equal(said, new PassFact(4, front, gap, pace, IRatingAvailable: iRating).ToSpeech());

    /// <summary>The catch rule (Chris, 12-09): said only if the gain, kept up, closes the gap by the flag.</summary>
    [Theory]
    [InlineData(8.0, 0.1, 10, false)]  // 0.1 a lap on a car 8 s up, 10 to go: never reached
    [InlineData(0.4, 0.05, 15, true)]  // 0.05 a lap on a car 0.4 s up, 15 to go: reached
    [InlineData(1.0, 0.1, 10, true)]   // exactly at the flag
    [InlineData(1.0, 0.0, 99, false)]  // no gain
    [InlineData(1.0, -0.2, 99, false)] // pulling away
    public void CatchesBeforeFlag(double gapS, double gainS, int lapsLeft, bool said) =>
        Assert.Equal(said, Handler.CatchesBeforeFlag(gapS, gainS, lapsLeft));

    [Fact]
    public void UnknownLapsLeftAnyGainCounts() =>
        Assert.True(Handler.CatchesBeforeFlag(30, 0.01, null));

    /// <summary>The catch projection (Chris, 12-09): laps until the gap is down to "within".</summary>
    [Theory]
    [InlineData(2.5, 0.5, 10, 1.0, 3, 1.0)] // 1.5 s to make up at 0.5 a lap: 3 laps
    [InlineData(0.8, 0.2, 10, 1.0, 4, 0.0)] // already within 1 s: on them in 4
    [InlineData(2.0, 0.5, 10, 0.0, 4, 0.0)] // within 0 = catch: 4 laps
    [InlineData(2.0, 0.3, 4, 1.0, 4, 1.0)]  // just makes it on the last lap
    public void ProjectsLaps(double gapS, double gainS, int lapsLeft, double withinS, int laps, double target) =>
        Assert.Equal(new CatchProjection(laps, target, withinS), Handler.Project(gapS, gainS, lapsLeft, withinS));

    [Fact]
    public void NoProjectionPastTheFlag() => Assert.Null(Handler.Project(5, 0.5, 4, 1));

    [Fact]
    public void NoProjectionWithoutLapsLeft() => Assert.Null(Handler.Project(2, 0.5, null, 1));

    [Fact]
    public void CaughtCallSaysWhenHeGetsThere() =>
        Assert.Equal("Faster than P5 by 0.5 seconds\nGap to P5 ahead is 2.5 seconds\nYou'll catch them in 3 laps",
            new CaughtFact(5, 0.5, new GapFact(5, 2.5), new CatchProjection(3, 1)).ToSpeech());

    [Fact]
    public void BehindSaysWhenTheyGetThere()
    {
        Assert.Equal("P8 behind is faster than you by 0.4 seconds a lap\nThey'll catch you in 5 laps",
            new BehindFact(8, 0.4, 1.8, Projection: new CatchProjection(5, 0)).ToSpeech());
        Assert.Equal("P8 behind is faster than you by 0.4 seconds a lap\nThey'll catch you next lap",
            new BehindFact(8, 0.4, 1.8, Projection: new CatchProjection(1, 0.5)).ToSpeech());
    }
}
