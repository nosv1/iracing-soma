namespace Soma.Tests;

/// <summary>Catching or managing (Chris, 12-09): after 3 laps without a catch the car-ahead calls
/// fall silent until a catch; the fastest car behind is said, falling silent after 3 laps of nobody
/// gaining.</summary>
public class PaceTests
{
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
    [InlineData(0.4, 1.8, "P5 gained 0.4, 1.8 behind")]
    [InlineData(-0.2, 3.0, "Fastest behind is P5, 0.2 slower")]
    [InlineData(0.01, 3.0, "Fastest behind is P5, 0.0 slower")]
    public void BehindWording(double gained, double gap, string said) =>
        Assert.Equal(said, new BehindFact(5, gained, gap).ToSpeech());

    /// <summary>12-09: after a pass, the total iRating for finishing in the place ahead.</summary>
    [Fact]
    public void PassSaysTheIRatingAvailable() =>
        Assert.Equal("Gap to P4 is 2.0 seconds, their last lap was a 1:30.2, plus 14 iRating available",
            new PassFact(4, 4, 2.0, 90.2, IRatingAvailable: 14.2).ToSpeech());

    [Fact]
    public void PassSaysWhenThePlaceAheadStillLoses() =>
        Assert.Equal("Gap to P9 is 1.0 seconds, still minus 5 iRating there",
            new PassFact(9, 9, 1.0, null, IRatingAvailable: -4.8).ToSpeech());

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
}
