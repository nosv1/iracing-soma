using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>The Debrief tab's sums (12-18, his: a session's data, test drives too; fuel cost a placeholder).</summary>
public class DebriefTests(ITestOutputHelper output)
{
    /// <summary>Worked by hand: 2 L a lap from 50 L, 0.75 kg/L at 0.035 s/kg = 0.02625 s a lap per litre on board.
    /// Built so the fuel-free lap is 100 + 0.1 × (run lap − 2): lap 2 has 47 L on average, 100 + 47 × 0.02625 = 101.23375,
    /// and so on. The raw times rise only 0.0475 s a lap; with the fuel out, the tyres cost 0.1.</summary>
    private static List<DebriefLap> SteadyRun() =>
    [
        new(1, 103.0, PitRoad: false, Caution: false, StintLap: 1, FuelL: 48, Incidents: 0),
        new(2, 101.23375, false, false, 2, 46, 0),
        new(3, 101.28125, false, false, 3, 44, 0),
        new(4, 101.32875, false, false, 4, 42, 0),
        new(5, 101.37625, false, false, 5, 40, 0),
    ];

    [Fact]
    public void TyreCostTakesTheFuelOut()
    {
        DebriefRun run = Assert.Single(Debrief.Runs(SteadyRun(), 0.035));

        Assert.Equal((1, 5, 4, 4), (run.FirstLap, run.LastLap, run.UsedLaps, run.RaceLaps));
        Assert.Equal(0.1, run.TyreCostS!.Value, 6);
        Assert.Equal(2.0, run.FuelPerLapL!.Value, 6);
        Assert.Equal((101.28125 + 101.32875) / 2, run.MedianS!.Value, 6);
    }

    [Fact]
    public void WithNoFuelCostTheTyresGetTheRawTrend()
    {
        DebriefRun run = Assert.Single(Debrief.Runs(SteadyRun(), 0));

        Assert.Equal(0.0475, run.TyreCostS!.Value, 6);
    }

    [Fact]
    public void APitLapEndsARunAndASlowLapIsLeftOut()
    {
        List<DebriefLap> laps =
        [
            new(1, 101.0, false, false, 1, 50, 0),
            new(2, 100.0, false, false, 2, 48, 0),
            new(3, 104.0, false, false, 3, 46, 1), // an off that cost 4 s: past 2 % of the median, 100.2
            new(4, 100.2, false, false, 4, 44, 1),
            new(5, 130.0, PitRoad: true, false, 5, 60, 1),
            new(6, 101.0, false, false, 1, 58, 1),
            new(7, 100.1, false, false, 2, 56, 1),
        ];

        List<DebriefRun> runs = Debrief.Runs(laps, 0.035);

        Assert.Equal([(1, 4, 2), (6, 7, 1)], runs.Select(r => (r.FirstLap, r.LastLap, r.UsedLaps)));
        Assert.Equal(100.1, runs[0].MedianS!.Value, 6);
        Assert.Null(runs[0].TyreCostS); // 2 used laps, under 4
        Assert.Equal(2.0, runs[1].FuelPerLapL!.Value, 6); // lap 6's burn crosses the stop: left out
    }

    /// <summary>His rule, 12-18: a track-limits lap pushing in practice is about as quick, so it stays in the sums; it
    /// isn't a race lap.</summary>
    [Fact]
    public void ATrackLimitsLapStaysInButIsntARaceLap()
    {
        List<DebriefLap> laps =
        [
            new(1, 101.0, false, false, 1, 50, 0),
            new(2, 100.0, false, false, 2, 48, 0),
            new(3, 99.9, false, false, 3, 46, 1), // off track, no time lost
            new(4, 100.1, false, false, 4, 44, 1),
            new(5, 100.0, false, false, 5, 42, 1),
        ];

        DebriefRun run = Assert.Single(Debrief.Runs(laps, 0.035));

        Assert.Equal((4, 3), (run.UsedLaps, run.RaceLaps));
    }

    [Fact]
    public void TypicalNeedsFiveLaps()
    {
        Assert.Null(Debrief.TypicalS([100, 101, 102, 103]));
        Assert.Equal(102, Debrief.TypicalS([100, 101, 102, 103, 120]));
    }

    /// <summary>His BWRL practice at the Glen, 12-15 (recording 20261215-183357, on this PC's races.db), worked by hand
    /// from its laps: run 1 is laps 1–14 (lap 15 on pit road), no incident on 2, 4, 5, 7, 9, 11, 13, 14 (incidents on 3, 6, 8, 10,
    /// 12; those stay in, his 12-18), 13 timed laps 2–14 with median 103.193, lap 8's 105.145 inside 2 % (105.257), so
    /// 13 used and 8 race laps; fuel (77.91 − 34.05) ÷ 13 = 3.374 L; run 2 laps 16–19, all used and race laps,
    /// median (102.777 + 102.912) ÷ 2 = 102.845, fuel (11.38 − 1.20) ÷ 3 = 3.393 L.</summary>
    /// <summary>The Glen race, 12-20 (wet to dry): the track went from lightly wet to very lightly wet on lap 21, and very
    /// lightly wet is dry (his, 12-20), so laps 1 to 20 are wet by the track; he stayed on wets to his stop on lap 29, so
    /// laps 21 to 28 are wet by his tyres (builder 9). The spin's stop had 252 s of optional repair on offer and
    /// none required (his: "no repair s?").</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void GlenRaceSplitsWetFromDryAndShowsOptionalRepairs()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        DebriefReport report = new DebriefSource(path).Report("20261220-080353", 90884322, 2, 0.035)!;

        Assert.Equal(Enumerable.Range(1, 28), report.Laps.Where(l => l.Wet).Select(l => l.Lap));
        DebriefStop spin = Assert.Single(report.Stops, s => s.Lap == 37);
        Assert.Equal((0.0, 252.0), (spin.RepairS, Math.Round(spin.OptRepairS!.Value)));
        Assert.Equal(218.0, Math.Round(spin.OptRepairDoneS!.Value));
    }

    /// <summary>The second server of 12-08 (`20261208-213203`, found 01-02): its lone qualifying counted 1 and Soma logged none, so the
    /// tile read 0x. It reads the session's count now. (The backlog's case, the Glen 12-15, is a second recording of one server;
    /// the Debrief lists the first, whose log has all 7.)</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void TheIncidentsTileCountsWhatHeStartedWith()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        var source = new DebriefSource(path);
        DebriefSession lq = Assert.Single(source.Sessions(), s => s is { Recording: "20261208-213203", SubsessionId: 90678447, SessionNum: 1 });
        DebriefReport report = source.Report(lq.Recording, lq.SubsessionId, lq.SessionNum, 0.035)!;
        Assert.Empty(report.Incidents);
        Assert.Equal(1, report.IncidentsTotal);
    }

    [Fact]
    [Trait("Category", "Golden")]
    public void GlenPractice()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        var source = new DebriefSource(path);
        DebriefSession glen = Assert.Single(source.Sessions(), s => s is { Recording: "20261215-183357", SessionNum: 0 });
        DebriefReport report = source.Report(glen.Recording, glen.SubsessionId, glen.SessionNum, 0.035)!;
        foreach (DebriefRun r in report.Runs)
        {
            output.WriteLine($"{r}");
        }
        output.WriteLine($"{report.Pace with { Board = [] }}");

        Assert.Equal(19, report.Laps.Count);
        Assert.Equal([(1, 14, 13, 8), (16, 19, 4, 4)], report.Runs.Select(r => (r.FirstLap, r.LastLap, r.UsedLaps, r.RaceLaps)));
        Assert.Equal(103.193, report.Runs[0].MedianS!.Value, 0.002);
        Assert.Equal(102.845, report.Runs[1].MedianS!.Value, 0.002);
        Assert.Equal(3.374, report.Runs[0].FuelPerLapL!.Value, 0.002);
        Assert.Equal(3.393, report.Runs[1].FuelPerLapL!.Value, 0.002);
        Assert.Equal(7, report.Incidents.Count);
        Assert.Equal(report.Incidents[^1].Total, report.IncidentsTotal);
        Assert.Equal(3, report.Stops.Count);
        Assert.Equal(102.434, report.Pace.MyBestS!.Value, 0.002);
    }

    /// <summary>The class board (12-22, his: "show it as a leaderboard"), on the Ricard league race: every car with a typical
    /// lap by name, quickest first, his row where his place says.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void RicardRaceBoardListsHisClassByName()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        DebriefPace pace = new DebriefSource(path).Report("20261222-191902", 90945313, 2, 0.035)!.Pace;
        foreach (DebriefTypical r in pace.Board)
        {
            output.WriteLine($"{r}");
        }

        Assert.Equal(pace.TypicalOf, pace.Board.Count);
        Assert.Equal(pace.Board.OrderBy(r => r.TypicalS).Select(r => r.TypicalS), pace.Board.Select(r => r.TypicalS));
        DebriefTypical me = Assert.Single(pace.Board, r => r.Me);
        Assert.Equal(pace.MyTypicalS, me.TypicalS);
        Assert.Equal(pace.TypicalPlace, pace.Board.IndexOf(me) + 1);
        Assert.All(pace.Board, r => Assert.False(r.Name.StartsWith("Car ", StringComparison.Ordinal)));
        Assert.All(pace.Board, r => Assert.True(r.Laps >= 1));
    }
}
