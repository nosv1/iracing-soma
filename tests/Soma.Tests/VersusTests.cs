using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>His laps against another driver's in the Debrief (his, 12-25: "how these paces change during the race, me compared to
/// them"). The recorded numbers were worked out apart from this code, by a script on races.db.</summary>
public class VersusTests(ITestOutputHelper output)
{
    /// <summary>Laps one after another from 0 s; the first is a run's first.</summary>
    private static List<VersusLap> Run(params double[] times)
    {
        double at = 0;
        return [.. times.Select((t, i) => new VersusLap(i + 1, at += t, t, PitRoad: false, Caution: false, StintLap: i + 1))];
    }

    /// <summary>He laps in 10 s, the other in 8: at his lap 5 (40 to 50 s) the other is on lap 6 (40 to 48), a lap further on.</summary>
    [Fact]
    public void BesideHisLapTheOneTheOtherWasOn()
    {
        List<VersusRow> rows = Versus.Rows(Run(10, 10, 10, 10, 10), Run(8, 8, 8, 8, 8, 8, 8));
        Assert.Equal([1, 2, 4, 5, 6], rows.Select(r => r.Theirs!.Lap)); // his lap 3, 20 to 30 s: 4 s of lap 3 (to 24), 6 of lap 4
        Assert.Equal([null, 2.0, 2.0, 2.0, 2.0], rows.Select(r => r.GapS)); // lap 1 is a start, not pace
    }

    [Fact]
    public void PitAndCautionLapsHaveNoGap()
    {
        List<VersusLap> his = Run(10, 10, 10, 10), other = Run(10, 10, 10, 10);
        other[1] = other[1] with { PitRoad = true };
        his[2] = his[2] with { Caution = true };
        Assert.Equal([null, null, null, 0.0], Versus.Rows(his, other).Select(r => r.GapS));
    }

    /// <summary>The other driver parked after lap 2: nothing beside his later laps.</summary>
    [Fact]
    public void NobodyBesideALapTheOtherDidntDrive() =>
        Assert.Equal([1, 2, null, null], Versus.Rows(Run(10, 10, 10, 10), Run(10, 10)).Select(r => r.Theirs?.Lap));

    /// <summary>Nine laps are three thirds; the first has two pace laps (lap 1 is the start), too few for a median.</summary>
    [Fact]
    public void ThirdsOnceThereAreEnoughLaps()
    {
        VersusSplit split = Versus.Split(Run(12, 10, 10, 10, 11, 12, 12, 12, 13), Run(12, 10, 10, 10, 10, 10, 11, 11, 11, 11), [], []);
        Assert.False(split.ByStop);
        IReadOnlyList<VersusPart> thirds = split.Parts;
        Assert.Equal([(1, 3), (4, 6), (7, 9)], thirds.Select(t => (t.FromLap, t.ToLap)));
        Assert.Equal((null, 2), (thirds[0].MineS, thirds[0].MineLaps));
        Assert.Equal((11.0, 10.0, 1.0), (thirds[1].MineS, thirds[1].TheirsS, thirds[1].GapS));
        Assert.Equal((1, 4), (Assert.Single(Versus.Split(Run(10, 10, 10, 10), [], [], []).Parts).FromLap, 4));
        Assert.Empty(Versus.Split([], [], [], []).Parts);
    }

    /// <summary>12 laps of 10 s, in the pits on laps 6 and 7 (50 to 70 s).</summary>
    private static List<VersusLap> WithAStop() =>
        [.. Run(Enumerable.Repeat(10.0, 12).ToArray()).Select(l => l.Lap is 6 or 7 ? l with { PitRoad = true } : l.Lap > 7 ? l with { StintLap = l.Lap - 6 } : l)];

    [Fact]
    public void SplitAtHisStop()
    {
        VersusSplit split = Versus.Split(WithAStop(), Run(Enumerable.Repeat(9.0, 13).ToArray()), [new VersusStop(6, 58, 64, 5)], []);
        Assert.True(split.ByStop);
        Assert.Equal([(1, 5, 4), (8, 12, 5)], split.Parts.Select(p => (p.FromLap, p.ToLap, p.MineLaps)));
        Assert.All(split.Parts, p => Assert.Equal(1.0, p.GapS));
    }

    /// <summary>A drive through the pits, and waiting in his box before the start, split nothing: thirds.</summary>
    [Theory]
    [InlineData(58, 64, 0)]
    [InlineData(2, 9, 6)]
    public void NotAStop(double inS, double outS, double stoppedS)
    {
        VersusSplit split = Versus.Split(WithAStop(), [], [new VersusStop(6, inS, outS, stoppedS)], []);
        Assert.False(split.ByStop);
        Assert.Equal([(1, 4), (5, 8), (9, 12)], split.Parts.Select(p => (p.FromLap, p.ToLap)));
    }

    /// <summary>In again two laps after the first stop: a stint of one lap, shown without a median.</summary>
    [Fact]
    public void AStintTooShortForAMedian()
    {
        List<VersusLap> his = [.. WithAStop().Select(l => l.Lap == 9 ? l with { PitRoad = true } : l)];
        VersusSplit split = Versus.Split(his, [], [new VersusStop(6, 58, 64, 5), new VersusStop(9, 83, 88, 4)], []);
        Assert.Equal([(1, 5), (8, 8), (10, 12)], split.Parts.Select(p => (p.FromLap, p.ToLap)));
        Assert.Null(split.Parts[1].MineS);
    }

    /// <summary>His stops every third lap of 30: ten stints of two laps, eight shown.</summary>
    [Fact]
    public void NoMoreStintsThanFit()
    {
        List<VersusLap> his = [.. Run(Enumerable.Repeat(10.0, 30).ToArray()).Select(l => l.Lap % 3 == 0 ? l with { PitRoad = true } : l)];
        VersusSplit split = Versus.Split(his, [], [.. Enumerable.Range(1, 10).Select(n => new VersusStop(3 * n, (30 * n) - 8, (30 * n) - 2, 4))], []);
        Assert.Equal((Versus.MaxParts, 2), (split.Parts.Count, split.LeftOut));
        Assert.Equal(split.Parts.OrderBy(p => p.FromLap), split.Parts);
    }

    /// <summary>The other driver's stop is named only when it splits his laps in the part: not one just before it.</summary>
    [Fact]
    public void TheOthersStopInsideAPart()
    {
        VersusSplit split = Versus.Split(WithAStop(), WithAStop(), [], [new VersusStop(6, 53, 56, 3), new VersusStop(6, 58, 64, 5)]); // twice on one lap: named once
        Assert.Equal([[], [6], []], split.Parts.Select(p => p.TheirStops));
        Assert.All(Versus.Split(WithAStop(), WithAStop(), [new VersusStop(6, 58, 64, 5)], [new VersusStop(6, 58, 64, 5)]).Parts, p => Assert.Empty(p.TheirStops));
    }

    /// <summary>Langley 12-25: he's P5, the winner Louis. By hand from races.db: his thirds 17.412, 17.717, 17.779; Louis's 17.035, 17.369
    /// and 17.548. Louis's lap 36, his way back to the pits, isn't in it.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void LangleyAgainstTheWinner()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        var source = new DebriefSource(path);
        List<DebriefRival> rivals = source.Report("20261225-151753", 91012258, 2, 0.035)!.Rivals;
        Assert.Equal(["Drew Louis", "Jason Turner15", "Guy Christensen", "Camden Fresn", "Kaysen Parker"], rivals.Take(5).Select(r => r.Name));
        Assert.Equal([1, 2, 3, 4, 6], rivals.Take(5).Select(r => r.Place!.Value));
        Assert.Equal(12, rivals.Count); // 14 in it, him and one who never drove a lap out
        DebriefVersus louis = source.Against("20261225-151753", 91012258, 2, rivals[0].CarIdx)!;
        Print(louis);
        Assert.Equal((35, 35), (louis.Mine.Count, louis.Theirs.Count));
        Assert.False(louis.Split.ByStop); // nobody stopped: thirds
        Assert.Equal([17.4117, 17.7172, 17.7792], louis.Split.Parts.Select(p => Math.Round(p.MineS!.Value, 4)));
        Assert.Equal([17.0347, 17.369, 17.5476], louis.Split.Parts.Select(p => Math.Round(p.TheirsS!.Value, 4)));
        Assert.Equal(0.456, louis.Rows[7].GapS!.Value, 0.002); // lap 8: 17.490 against 17.034
        Assert.Null(source.Against("20261225-151753", 91012258, 2, 2)); // himself
        Assert.Null(source.Against("20261225-151753", 91012258, 2, 63));
    }

    /// <summary>Where he finished and started (his, 12-25). By hand from races.db: Michigan P13 from P9 of 20; the Glen 12-15 P21 of 37 GT3s
    /// from P27, 30th over all; Langley's qualifying isn't a race.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void WhereHeFinishedAndStarted()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        var source = new DebriefSource(path);
        DebriefFinish michigan = source.Report("20261225-154637", 91012737, 2, 0.035)!.Finish!;
        Assert.Equal((13, 9, 20, null), (michigan.Place, michigan.Started, michigan.Of, michigan.Overall));
        Assert.Equal(-21.7, michigan.IRatingChange!.Value, 0.05);
        DebriefFinish glen = source.Report("20261215-193922", 90773313, 2, 0.035)!.Finish!;
        Assert.Equal((21, 27, 37, 30), (glen.Place, glen.Started, glen.Of, glen.Overall));
        Assert.Null(source.Report("20261225-151753", 91012258, 1, 0.035)!.Finish);
    }

    /// <summary>The Glen 12-15, two classes: the GT3 winner Cesare was P10 over all, 2 laps up at the end, so beside his lap 43 is Cesare's 45.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void GlenAgainstHisClassWinner()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        var source = new DebriefSource(path);
        DebriefRival winner = source.Report("20261215-193922", 90773313, 2, 0.035)!.Rivals[0];
        Assert.Equal((1, "Kyle Cesare"), (winner.Place, winner.Name));
        DebriefVersus cesare = source.Against("20261215-193922", 90773313, 2, winner.CarIdx)!;
        Print(cesare);
        Assert.True(cesare.Split.ByStop); // his stops on laps 24 and 29
        Assert.Equal([(1, 23, 20, 21), (26, 28, 3, 2), (31, 50, 20, 21)], cesare.Split.Parts.Select(p => (p.FromLap, p.ToLap, p.MineLaps, p.TheirLaps)));
        Assert.Equal([102.859, 102.809, 102.850], cesare.Split.Parts.Select(p => Math.Round(p.MineS!.Value, 3)));
        Assert.Equal([100.442, null, 101.429], cesare.Split.Parts.Select(p => p.TheirsS is { } s ? Math.Round(s, 3) : (double?)null));
        Assert.All(cesare.Split.Parts, p => Assert.Empty(p.TheirStops)); // Cesare's own stop fell while he was in the pits
        Assert.Equal(45, Assert.Single(cesare.Rows, r => r.Lap == 43).Theirs!.Lap);
        Assert.Null(Assert.Single(cesare.Rows, r => r.Lap == 29).GapS); // his stop
    }

    private void Print(DebriefVersus versus)
    {
        foreach (VersusPart p in versus.Split.Parts)
        {
            output.WriteLine($"{p} {p.GapS} stops {string.Join(", ", p.TheirStops)}");
        }
    }
}
