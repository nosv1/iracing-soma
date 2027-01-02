namespace Soma.Tests;

/// <summary>Sections (his, 12-19): cut just before the braking at the end of long flat-out runs, never at the line.</summary>
public class SectionsTests
{
    /// <summary>A 5 km track: 200 lines 25 m apart, a line every 0.5 % of the lap.</summary>
    private static readonly LineGrid Grid = LineGrid.For(5000);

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
        var finder = new SectionFinder(Grid);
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
        var finder = new SectionFinder(Grid);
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
        var lines = new TimingLines(Grid);
        for (int t = 0; t <= 300; t++)
        {
            lines.Update(t % 100 / 100.0, t, caution: false, onPitRoad: t is > 250 and < 260, lap: (t / 100) + 1);
        }
        var wrap = TimingLines.LapPasses(lines.Crossings, Grid.LineAt(0.8), Grid.LineAt(0.2));
        Assert.Equal([1, 2], wrap.Select(p => p.FromLap));
        Assert.All(wrap, p => Assert.Equal(40, p.ToT - p.FromT, 3));
        var mid = TimingLines.LapPasses(lines.Crossings, Grid.LineAt(0.2), Grid.LineAt(0.8));
        Assert.Equal([true, true, false], mid.Select(p => !p.Pit));
    }
}

/// <summary>Timing lines 25 m apart at every track (his, 12-20: braking boards are 50 m apart).</summary>
public class LineGridTests
{
    [Theory]
    [InlineData(5741.1, 230)] // Paul Ricard
    [InlineData(506, 20)] // Lanier
    [InlineData(25176, 1007)] // the Nürburgring 24h
    [InlineData(50, LineGrid.MinCount)]
    [InlineData(0, LineGrid.UnknownCount)] // no length known
    [InlineData(double.NaN, LineGrid.UnknownCount)]
    public void LinesAre25MetresApart(double lengthM, int lines) => Assert.Equal(lines, LineGrid.For(lengthM).Count);

    /// <summary>The section rules are metres: 50 m is two lines at Ricard, two at the 24h, not 2 % of either.</summary>
    [Fact]
    public void RulesInMetresAreTheSameAtEveryTrack()
    {
        Assert.Equal(2, LineGrid.For(5741.1).LinesIn(SectionFinder.GroupM));
        Assert.Equal(2, LineGrid.For(25176).LinesIn(SectionFinder.GroupM));
        Assert.Equal(6, LineGrid.For(25176).LinesIn(SectionFinder.BrakeOnM));
    }

    /// <summary>A kilometre in a tenth of a second at the 24h is a tow, not driving (it was 4 % of the lap, under the old
    /// 5 % a frame).</summary>
    [Fact]
    public void ATowAtALongTrackCrossesNothing()
    {
        var lines = new TimingLines(LineGrid.For(25176));
        lines.Update(0.10, 0.0, caution: false, onPitRoad: false);
        lines.Update(0.14, 0.1, caution: false, onPitRoad: false);
        Assert.Empty(lines.Crossings);
        lines.Update(0.1405, 0.2, caution: false, onPitRoad: false); // 12.6 m: driving, across line 141
        Assert.Equal(141, Assert.Single(lines.Crossings).Line);
    }
}

/// <summary>A track's sections from all its sessions (12-20: "a standard per track").</summary>
public class TrackSectionsTests
{
    private static readonly LineGrid Grid = LineGrid.For(5000);

    /// <summary>As <see cref="SectionsTests"/>: 100 s laps at 10 Hz, braking at 0.21 and 0.61, a lift at 0.40 on some.</summary>
    private static SectionFinder Session(int laps, bool lift)
    {
        var finder = new SectionFinder(Grid);
        for (int lap = 0; lap < laps; lap++)
        {
            for (int i = 0; i < 1000; i++)
            {
                double pct = i / 1000.0;
                bool braking = pct is >= 0.21 and < 0.25 or >= 0.61 and < 0.66;
                bool lifting = lift && pct is >= 0.40 and < 0.42;
                finder.Add(new PlayerTick(pct, 0, braking ? 0.8 : 0, braking || lifting ? 0 : 1, 60, false, false, 0), (lap * 100) + (i * 0.1));
            }
        }
        return finder;
    }

    private static List<double> Pooled(params SectionFinder[] sessions)
    {
        int[] ends = new int[Grid.Count], brakes = new int[Grid.Count];
        int laps = 0;
        foreach (SectionFinder s in sessions)
        {
            List<SectionMarkRow> marks = s.Marks(1, 0);
            laps += marks.Count > 0 ? marks[0].Laps : 0;
            foreach (SectionMarkRow m in marks)
            {
                ends[m.Line] += m.Ends;
                brakes[m.Line] += m.Brakes;
            }
        }
        return SectionFinder.Cuts(Grid, laps, ends, brakes);
    }

    /// <summary>The marks a session saves give its own cuts back.</summary>
    [Fact]
    public void MarksGiveTheSessionsCuts()
    {
        SectionFinder one = Session(10, lift: true);
        Assert.Equal(one.Cuts(), Pooled(one));
        Assert.Equal(3, one.Cuts().Count);
    }

    /// <summary>A session lifting at 0.40 on all 5 of its laps cuts there alone; with a 12-lap session that didn't, the lift
    /// is 5 of 17 laps and the track keeps 2 sections.</summary>
    [Fact]
    public void ALiftInOneSessionIsNotTheTracksCut()
    {
        Assert.Equal(3, Session(5, lift: true).Cuts().Count);
        Assert.Equal([0.205, 0.605], Pooled(Session(5, lift: true), Session(12, lift: false)).Select(c => Math.Round(c, 3)));
    }

    /// <summary>Section times from his line crossings: the last section across the line, the out lap left out, and a pass
    /// on pit road no time.</summary>
    [Fact]
    public void TimesFromTheCrossings()
    {
        var lines = new TimingLines(Grid);
        for (int t = 0; t <= 420; t++)
        {
            lines.Update(t % 100 / 100.0, t, caution: false, onPitRoad: t is > 250 and < 260, lap: t / 100); // lap 0 is the out lap
        }
        List<DebriefSection> sections = DebriefSections.Of([0.2, 0.8], []);
        List<DebriefSectionLap> laps = DebriefSections.Laps(lines.Crossings, Grid, sections);
        Assert.Equal([1, 2, 3], laps.Select(l => l.Lap));
        Assert.All(laps, l => Assert.Equal(40, l.TimesS[1]!.Value, 3)); // 0.8 to 0.2, across the line
        Assert.Equal(60, laps[0].TimesS[0]!.Value, 3);
        Assert.Null(laps[1].TimesS[0]); // through pit road (lap 2, 250-260 s)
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

/// <summary>Where the sections go, from per-line counts (01-02, mutation testing's holes: run alone, 58 %). A 5 km lap: 200 lines 25 m
/// apart; ends group within 2 lines (50 m), braking is looked for 2 lines back and 6 on (150 m).</summary>
public class SectionCutsTests
{
    private static readonly LineGrid Grid = LineGrid.For(5000);

    private static List<double> Cuts(int laps, (int Line, int Count)[] ends, params int[] brakeLines)
    {
        int[] e = new int[Grid.Count], b = new int[Grid.Count];
        foreach ((int line, int count) in ends)
        {
            e[line] = count;
        }
        foreach (int line in brakeLines)
        {
            b[line] = 1;
        }
        return SectionFinder.Cuts(Grid, laps, e, b);
    }

    /// <summary>A group's most used line: 3, 7 and 2 ends on lines 50 to 52 are one place, cut at 51; 8 at 150 another.</summary>
    [Fact]
    public void AGroupIsCutAtItsMostUsedLine() =>
        Assert.Equal([Grid.PctOf(51), Grid.PctOf(150)], Cuts(10, [(50, 3), (51, 7), (52, 2), (150, 8)]));

    /// <summary>On fewer than half his laps it's a lift now and then, not a run's end: 4 ends in 10 laps at line 100 isn't a cut.</summary>
    [Fact]
    public void ARareEndIsNoCut() =>
        Assert.Equal([Grid.PctOf(51), Grid.PctOf(150)], Cuts(10, [(51, 7), (100, 4), (150, 8)]));

    /// <summary>Exactly half his laps is enough: 5 ends in 10 laps at line 100 is a cut.</summary>
    [Fact]
    public void HalfHisLapsIsACut() =>
        Assert.Equal([Grid.PctOf(51), Grid.PctOf(100), Grid.PctOf(150)], Cuts(10, [(51, 7), (100, 5), (150, 8)]));

    /// <summary>Within 50 m is one place: 4 ends at 50 and 3 at 53 (two empty lines between) group to 7 of the 5 needed, cut at the
    /// more used, 50; at 50 and 54 they're two places, each too few, and one place left is no sections.</summary>
    [Theory]
    [InlineData(53, new[] { 50, 150 })]
    [InlineData(54, new int[0])]
    public void EndsWithin50MetresAreOnePlace(int second, int[] cutLines)
    {
        ArgumentNullException.ThrowIfNull(cutLines);
        Assert.Equal(cutLines.Select(Grid.PctOf), Cuts(10, [(50, 4), (second, 3), (150, 8)]));
    }

    /// <summary>One place is no sections: under two cuts, none.</summary>
    [Fact]
    public void OnePlaceIsNoSections() => Assert.Empty(Cuts(10, [(51, 7)]));

    /// <summary>A line before the earliest braking near the end: braking 2 lines back (49) and 2 on (53) cut at 48; braking only 6
    /// lines on (57, 150 m) cuts at 56; further on, the end itself.</summary>
    [Theory]
    [InlineData(new[] { 49, 53 }, 48)]
    [InlineData(new[] { 57 }, 56)]
    [InlineData(new[] { 58 }, 51)]
    public void CutBeforeTheEarliestBrakingNear(int[] brakeLines, int cut)
    {
        ArgumentNullException.ThrowIfNull(brakeLines);
        Assert.Equal([Grid.PctOf(cut), Grid.PctOf(150)], Cuts(10, [(51, 7), (150, 8)], brakeLines));
    }

    /// <summary>A group across the line stays whole: 4 ends at 199 and 4 at 0, in 8 laps, are one place (8 of the 4 needed), cut at
    /// the first of its most used lines.</summary>
    [Fact]
    public void AGroupAcrossTheLineStaysWhole() =>
        Assert.Equal([Grid.PctOf(100), Grid.PctOf(199)], Cuts(8, [(199, 4), (0, 4), (100, 8)]));

    /// <summary>Ends on every line: no distinct place. Counts for another grid: refused.</summary>
    [Fact]
    public void EndsEverywhereOrTheWrongGrid()
    {
        Assert.Empty(SectionFinder.Cuts(Grid, 10, Enumerable.Repeat(5, Grid.Count).ToArray(), new int[Grid.Count]));
        Assert.Throws<ArgumentException>(() => SectionFinder.Cuts(Grid, 10, new int[Grid.Count], new int[3]));
    }
}

/// <summary>A session's marks from his frames (01-02, mutation testing's holes): 10 Hz on a 100 s lap, a 5 km track (lines 25 m
/// apart, 0.001 of the lap a frame).</summary>
public class SectionFinderTests
{
    private static readonly LineGrid Grid = LineGrid.For(5000);

    /// <summary>Flat out from 0.100 for <paramref name="flatFrames"/> frames, then braking for 10.</summary>
    private static SectionFinder Run(int flatFrames, bool caution = false, bool pit = false)
    {
        var finder = new SectionFinder(Grid);
        for (int i = 0; i < flatFrames + 10; i++)
        {
            bool braking = i >= flatFrames;
            finder.Add(new PlayerTick(0.100 + (i * 0.001), 0, braking ? 0.8 : 0, braking ? 0 : 1, 60, pit, caution, 0), i * 0.1);
        }
        return finder;
    }

    /// <summary>A run of 4 s flat out ends where it ended (the last flat frame, 0.139, line 28); 3.9 s isn't a long run. The braking
    /// counts once, where it starts (0.140 or 0.139, line 28), however long it lasts.</summary>
    [Theory]
    [InlineData(40, 1)]
    [InlineData(39, 0)]
    public void AFourSecondRunEndsWhereItEnds(int flatFrames, int ends)
    {
        List<SectionMarkRow> marks = Run(flatFrames).Marks(1, 2);
        Assert.Equal(ends, marks.Sum(m => m.Ends));
        Assert.Equal(1, marks.Sum(m => m.Brakes));
        Assert.Equal(28, marks.Single(m => m.Brakes == 1).Line);
    }

    /// <summary>Under a caution or on pit road it's neither a run nor a braking.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ACautionOrPitRoadIsNeither(bool caution, bool pit) => Assert.Empty(Run(40, caution, pit).Marks(1, 2));

    /// <summary>Laps counted as he crosses the line on track: three laps are two crossings; one under a caution isn't.</summary>
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void LapsAreCrossingsOnTrack(bool cautionAtTheSecond, int laps)
    {
        var finder = new SectionFinder(Grid);
        for (int i = 0; i < 3000; i++)
        {
            double pct = i % 1000 / 1000.0;
            bool braking = pct is >= 0.5 and < 0.55;
            bool caution = cautionAtTheSecond && i is >= 1995 and < 2005;
            finder.Add(new PlayerTick(pct, 0, braking ? 0.8 : 0, braking ? 0 : 1, 60, false, caution, 0), i * 0.1);
        }
        Assert.All(finder.Marks(1, 2), m => Assert.Equal(laps, m.Laps));
    }

    /// <summary>A frame without the pedals is skipped: no braking from it.</summary>
    [Fact]
    public void AFrameWithoutThePedalsIsSkipped()
    {
        var finder = new SectionFinder(Grid);
        finder.Add(new PlayerTick(0.1, 0, 0, 1, 60, false, false, 0), 0);
        finder.Add(new PlayerTick(0.101, 0, double.NaN, 0, 60, false, false, 0), 0.1);
        finder.Add(new PlayerTick(0.102, 0, 0.8, double.NaN, 60, false, false, 0), 0.2);
        Assert.Empty(finder.Marks(1, 2));
    }
}
