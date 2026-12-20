namespace Soma.Tests;

/// <summary>Sections (his, 12-19): cut just before the braking at the end of long flat-out runs, never at the line.</summary>
public class SectionsTests
{
    /// <summary>One lap at 100 s, 10 Hz: flat out except braking from 0.21 to 0.25 and 0.61 to 0.66, and (on some laps)
    /// a lift at 0.40.</summary>
    private static void Lap(SectionFinder finder, double t0, bool lift)
    {
        for (int i = 0; i < 1000; i++)
        {
            double pct = i / 1000.0;
            bool braking = pct is >= 0.21 and < 0.25 or >= 0.61 and < 0.66;
            bool lifting = lift && pct is >= 0.40 and < 0.42;
            finder.Add(new PlayerTick(pct, 0, braking ? 0.8 : 0, braking || lifting ? 0 : 1, 60, false, false, 0), t0 + (i * 0.1));
        }
    }

    [Fact]
    public void CutJustBeforeTheBrakingNotAtTheLine()
    {
        var finder = new SectionFinder();
        for (int lap = 0; lap < 10; lap++)
        {
            Lap(finder, lap * 100, lift: lap < 3); // the lift on 3 laps of 10: not the end of a run
        }
        List<double> cuts = finder.Cuts();
        Assert.Equal(2, cuts.Count);
        Assert.Equal(0.205, cuts[0], 3); // a line (0.5 %) before the braking at 0.21
        Assert.Equal(0.605, cuts[1], 3);
    }

    [Fact]
    public void LiftOnMostLapsIsACut()
    {
        var finder = new SectionFinder();
        for (int lap = 0; lap < 10; lap++)
        {
            Lap(finder, lap * 100, lift: true);
        }
        Assert.Equal(3, finder.Cuts().Count);
    }

    /// <summary>Times through each section from the timing lines, listed with the lap they start in; the last section
    /// runs across the line, and a pass on pit road isn't clean.</summary>
    [Fact]
    public void SectionTimesWrapTheLine()
    {
        var lines = new TimingLines();
        for (int t = 0; t <= 300; t++)
        {
            lines.Update(t % 100 / 100.0, t, caution: false, onPitRoad: t is > 250 and < 260, lap: (t / 100) + 1);
        }
        var wrap = lines.LapPasses(TimingLines.LineAt(0.8), TimingLines.LineAt(0.2));
        Assert.Equal([1, 2], wrap.Select(p => p.FromLap));
        Assert.All(wrap, p => Assert.Equal(40, p.ToT - p.FromT, 3));
        var mid = lines.LapPasses(TimingLines.LineAt(0.2), TimingLines.LineAt(0.8));
        Assert.Equal([true, true, false], mid.Select(p => !p.Pit));
    }
}

/// <summary>The Debrief's sections (12-19): names from his turns, and each run's 2 % windows.</summary>
public class DebriefSectionsTests
{
    private static readonly double[] Ricard = [0.1075, 0.1325, 0.2225, 0.2425, 0.2625, 0.285, 0.325, 0.5075, 0.525, 0.675, 0.7625, 0.8275, 0.87, 0.92, 0.945];

    [Theory]
    [InlineData(0.080, 0.200, "T1–T2")]
    [InlineData(0.200, 0.475, "T3–T7")]
    [InlineData(0.475, 0.675, "T8–T9")]
    [InlineData(0.675, 0.805, "T10–T11")]
    [InlineData(0.890, 0.080, "T14–T15")] // across the line
    [InlineData(0.280, 0.300, "T6")]
    [InlineData(0.330, 0.500, "Straight")]
    public void NamedByHisTurns(double from, double to, string name) => Assert.Equal(name, DebriefSections.Name(from, to, Ricard));

    /// <summary>A run of laps 3–5 with a 100 s median: the lap window is 102 s at 2 %; a section's is its median + 2 %.</summary>
    [Fact]
    public void WindowsAreTheMedianPlusTheMargin()
    {
        var run = new DebriefRun(3, 5, 3, 3, 100, 3.6, null);
        DebriefSectionLap[] laps = [new(3, [20.0, 30.0]), new(4, [20.2, 31.0]), new(5, [19.8, 30.5]), new(6, [25.0, 25.0])];
        DebriefSectionRun w = Assert.Single(DebriefSections.Windows([run], laps, 2, 2));
        Assert.Equal(102, w.LapLimitS!.Value, 6);
        Assert.Equal(20.4, w.LimitsS[0]!.Value, 6);
        Assert.Equal(31.11, w.LimitsS[1]!.Value, 6);
    }
}
