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
        List<VersusPart> thirds = Versus.Parts(Run(12, 10, 10, 10, 11, 12, 12, 12, 13), Run(12, 10, 10, 10, 10, 10, 11, 11, 11, 11));
        Assert.Equal([(1, 3), (4, 6), (7, 9)], thirds.Select(t => (t.FromLap, t.ToLap)));
        Assert.Equal((null, 2), (thirds[0].MineS, thirds[0].MineLaps));
        Assert.Equal((11.0, 10.0, 1.0), (thirds[1].MineS, thirds[1].TheirsS, thirds[1].GapS));
        Assert.Equal((1, 4), (Assert.Single(Versus.Parts(Run(10, 10, 10, 10), [])).FromLap, 4));
        Assert.Empty(Versus.Parts([], []));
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
        Assert.Equal([17.4117, 17.7172, 17.7792], louis.Parts.Select(p => Math.Round(p.MineS!.Value, 4)));
        Assert.Equal([17.0347, 17.369, 17.5476], louis.Parts.Select(p => Math.Round(p.TheirsS!.Value, 4)));
        Assert.Equal(0.456, louis.Rows[7].GapS!.Value, 0.002); // lap 8: 17.490 against 17.034
        Assert.Null(source.Against("20261225-151753", 91012258, 2, 2)); // himself
        Assert.Null(source.Against("20261225-151753", 91012258, 2, 63));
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
        Assert.Equal([102.984, 102.738, 102.937], cesare.Parts.Select(p => Math.Round(p.MineS!.Value, 3)));
        Assert.Equal([100.440, 100.905, 101.393], cesare.Parts.Select(p => Math.Round(p.TheirsS!.Value, 3)));
        Assert.Equal(45, Assert.Single(cesare.Rows, r => r.Lap == 43).Theirs!.Lap);
        Assert.Null(Assert.Single(cesare.Rows, r => r.Lap == 29).GapS); // his stop
    }

    private void Print(DebriefVersus versus)
    {
        foreach (VersusPart p in versus.Parts)
        {
            output.WriteLine($"{p} {p.GapS}");
        }
    }
}
