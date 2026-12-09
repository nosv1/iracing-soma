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
}
