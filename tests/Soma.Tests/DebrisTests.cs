namespace Soma.Tests;

/// <summary>"Debris" once per section (01-01, his: "there can be debris in multiple corners let's just do it once per section";
/// Motegi: "Debris" five times in two minutes as the flag blinked past the same debris).</summary>
public class DebrisTests
{
    private static readonly double[] Cuts = [0.2, 0.5, 0.8]; // four sections: 0.8 to 0.2 across the line, then three

    [Theory]
    [InlineData(0.1, 3)] // before the first cut: the one running across the line
    [InlineData(0.9, 3)]
    [InlineData(0.2, 1)]
    [InlineData(0.6, 2)]
    public void TheSectionOfAPlace(double pct, int section) => Assert.Equal(section, DebrisWatch.SectionOf(Cuts, pct));

    /// <summary>A lap of 100 s. Debris in section 1 at 10 s, blinking at 14 s and again a lap later (110 s): said once. Debris in
    /// section 2 at 30 s: said. Section 1 clear from 110 s, flag back at 300 s (over 1.5 laps clear): said again.</summary>
    [Fact]
    public void SaidOnceASectionUntilItsClearForALapAndAHalf()
    {
        var watch = new DebrisWatch();
        bool[] said =
        [
            watch.Note(1, 10, 100, cameOn: true),
            watch.Note(1, 14, 100, cameOn: true),
            watch.Note(2, 30, 100, cameOn: true),
            watch.Note(1, 110, 100, cameOn: true),
            watch.Note(1, 300, 100, cameOn: true),
        ];
        Assert.Equal([true, false, true, false, true], said);
    }

    /// <summary>With no sections the lap is one: said once until it's been clear for a lap and a half.</summary>
    [Fact]
    public void NoSectionsIsOneSection() => Assert.Equal(0, DebrisWatch.SectionOf([], 0.42));
}
