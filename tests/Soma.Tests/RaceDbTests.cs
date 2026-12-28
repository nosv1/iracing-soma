using System.Globalization;
using Soma.App;

namespace Soma.Tests;

/// <summary>The race database (Chris, 12-10): laps, stops and their loss from hand-made ticks; the
/// database round trip; and the Pocono race (when the full recording is on this PC) against what the
/// transcript and his memory say.</summary>
public class RaceDbTests
{
    private const double Len = 1000; // m
    private static readonly LapExtras None = new(null, null, null, null, 0, null);

    /// <summary>The pit stretch for the hand-made stop below: braking at 0.45, pit road 0.50 to 0.62, braking at 0.70.</summary>
    private static readonly PitStretch Stretch = new(0.45, 0.70);

    /// <summary>A car at constant pace: 100 s laps, ticks every second, on track.</summary>
    private static CarTick At(double t, int laps, double lastLap = -1, bool pit = false, int surface = (int)TrackSurface.OnTrack) =>
        new(laps, ((t % 100) + 100) % 100 / 100, 1, pit, surface, lastLap, 0);

    private static CarTrack Drive(CarTrack track, double from, double to, Func<double, CarTick> tick, bool caution = false)
    {
        for (double t = from; t <= to; t += 1)
        {
            track.Update(tick(t), new TickContext(t, caution, Len), None);
        }
        return track;
    }

    [Fact]
    public void LapIsTimedByIRacingWhenItPostsTheTime()
    {
        // The start at 0 (-1 to 0), lap 1 crossed at 100; iRacing posts 99.9 two seconds later.
        var track = new CarTrack(1, 2, 5, LineGrid.For(5000));
        Drive(track, -2, 0.5, t => At(t, t < 0 ? -1 : 0));
        Drive(track, 1, 101, t => At(t, t < 100 ? 0 : 1));
        Drive(track, 102, 103, t => At(t, 1, lastLap: 99.9));
        track.Finish(Stretch);
        LapRow lap = Assert.Single(track.Laps);
        Assert.Equal((1, 99.9, true), (lap.Lap, lap.LapTimeS, lap.Official));
    }

    [Fact]
    public void LapIsTimedFromTheCrossingsWhenIRacingPostsNothing()
    {
        var track = new CarTrack(1, 2, 5, LineGrid.For(5000));
        Drive(track, -2, 0.5, t => At(t, t < 0 ? -1 : 0));
        Drive(track, 1, 115, t => At(t, t < 100 ? 0 : 1));
        track.Finish(Stretch);
        LapRow lap = Assert.Single(track.Laps);
        Assert.False(lap.Official);
        Assert.Equal(100, lap.LapTimeS!.Value, 3);
    }

    [Fact]
    public void FirstLapAfterJoiningIsNotTimed()
    {
        // Seen first mid-lap (in the pits, out on track): the crossing at 100 ends a partial lap.
        var track = new CarTrack(1, 0, 5, LineGrid.For(5000));
        Drive(track, 40, 115, t => At(t, t < 100 ? 0 : 1));
        track.Finish(Stretch);
        Assert.Null(Assert.Single(track.Laps).LapTimeS);
    }

    /// <summary>Green laps of 100 s; a stop on lap 3 (pit road 250..290 s, 10 s stopped) makes lap 3
    /// 125 s, so the laps cross at 100, 200, 325, 425.</summary>
    private static CarTrack StopOnLap3(bool caution = false, int entrySurface = (int)TrackSurface.OnTrack)
    {
        var track = new CarTrack(1, 2, 5, LineGrid.For(5000));
        Drive(track, -1, 0.5, t => At(t, t < 0 ? -1 : 0));
        Drive(track, 1, 249, t => At(t, (int)(t / 100)));
        track.Update(At(249.5, 2, surface: entrySurface), new TickContext(249.5, caution, Len), None);
        for (double t = 250; t <= 290; t += 1)
        {
            // Stopped 270..280 (same spot), else crawling forward.
            double pct = t < 270 ? 0.5 + ((t - 250) * 0.002) : t < 280 ? 0.54 : 0.54 + ((t - 280) * 0.002);
            track.Update(new CarTick(2, pct, 1, true, 1, -1, 0), new TickContext(t, caution, Len), None);
        }
        // Back on track at 291; lap 3 crosses at 325, lap 4 at 425 (100 s laps again).
        Drive(track, 291, 430, t => new CarTick(t < 325 ? 2 : t < 425 ? 3 : 4, (t - 225) % 100 / 100, 1, false, 3, -1, 0));
        track.Finish(Stretch);
        return track;
    }

    /// <summary>12-19, Southern National: two frames on pit road (an apron) aren't a stop, a pit lap or a new stint.</summary>
    [Fact]
    public void ABlipOntoPitRoadIsNotAStop()
    {
        var track = new CarTrack(1, 2, 5, LineGrid.For(5000));
        Drive(track, -1, 0.5, t => At(t, t < 0 ? -1 : 0));
        Drive(track, 1, 249, t => At(t, (int)(t / 100)));
        track.Update(At(250, 2, pit: true), new TickContext(250, false, Len), None);
        track.Update(At(250.2, 2, pit: true), new TickContext(250.2, false, Len), None);
        Drive(track, 251, 430, t => At(t, (int)(t / 100)));
        track.Finish(Stretch);
        Assert.Empty(track.Stops);
        Assert.DoesNotContain(track.Laps, l => l.PitRoad);
        Assert.Equal([1, 2, 3, 4], track.Laps.Select(l => l.StintLap));
    }

    [Fact]
    public void StopKeepsLaneTimeStoppedTimeAndLoss()
    {
        StopRow stop = Assert.Single(StopOnLap3().Stops);
        Assert.Equal(3, stop.Lap);
        Assert.True(stop.FromTrack);
        Assert.Equal(41, stop.LaneS, 1);
        Assert.Equal(10, stop.StoppedS, 0);
        Assert.Equal(25, stop.LossS!.Value, 1); // 0.45 to 0.70 took 50 s through the pits against 25 s green (12-19)
        Assert.Equal(15, stop.DriveThroughS!.Value, 0);
    }

    [Fact]
    public void StintLapCountsFromThePitExit()
    {
        CarTrack track = StopOnLap3();
        Assert.Equal([1, 2, 1, 2], track.Laps.Select(l => l.StintLap));
        Assert.Equal([false, false, true, false], track.Laps.Select(l => l.PitRoad));
    }

    [Fact]
    public void CautionStopHasNoLoss() => Assert.Null(Assert.Single(StopOnLap3(caution: true).Stops).LossS);

    [Fact]
    public void TowIntoTheStallIsNotADrivenStop()
    {
        StopRow stop = Assert.Single(StopOnLap3(entrySurface: (int)TrackSurface.NotInWorld).Stops);
        Assert.False(stop.FromTrack);
        Assert.Null(stop.LossS);
    }

    [Fact]
    public void ImportingARecordingAgainReplacesItsRows()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-racedb-{Guid.NewGuid():N}.db");
        try
        {
            var log = new RaceLog();
            log.Laps.AddRange(StopOnLap3().Laps);
            log.Stops.AddRange(StopOnLap3().Stops);
            log.Sessions.Add(new SessionRow(1, 2, "Race") { GreenLaps = 4, DeclaredWet = true });
            using (var db = new RaceDb(path))
            {
                db.Import("rec-a", log);
                db.Import("rec-a", log);
                Assert.True(db.Has("rec-a"));
                Assert.False(db.Has("rec-b"));
                Assert.Equal((4L, 1L, 1L, 1L), (db.Count("laps"), db.Count("stops"), db.Count("sessions"), db.Count("recordings")));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void AnOfflineTestDriveIsTaggedEvenInADatabaseFromBefore()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-racedb-{Guid.NewGuid():N}.db");
        try
        {
            using (var old = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False"))
            {
                old.Open();
                using Microsoft.Data.Sqlite.SqliteCommand cmd = old.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE events (
                        recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_id INTEGER, series_id INTEGER,
                        track_id INTEGER, track TEXT, track_config TEXT, category TEXT, track_length_m REAL, car TEXT,
                        car_id INTEGER, my_car_idx INTEGER, fuel_max_l REAL, started_utc TEXT);
                    INSERT INTO events (recording, subsession_id) VALUES ('test', 0), ('race', 90686798);
                    """;
                cmd.ExecuteNonQuery();
            }
            using var db = new RaceDb(path);
            Assert.True(db.HasColumn("events", "offline"));
            db.Import("race2", Log(new EventRow(5, 1, 1, 191, "T", "", "Oval", 1000, "Car", 1, 0, 70, "", "race2")));
            using var read = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False");
            read.Open();
            using Microsoft.Data.Sqlite.SqliteCommand q = read.CreateCommand();
            q.CommandText = "SELECT group_concat(recording || '=' || offline, ' ') FROM (SELECT * FROM events ORDER BY recording)";
            Assert.Equal("race=0 race2=0 test=1", q.ExecuteScalar());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    private static RaceLog Log(EventRow e)
    {
        var log = new RaceLog();
        log.Events.Add(e);
        return log;
    }

    [Fact]
    public void ARecordingStillBeingWrittenWaits()
    {
        string root = Path.Combine(Path.GetTempPath(), $"soma-recs-{Guid.NewGuid():N}");
        string path = root + ".db";
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "20990101-000000", "yaml_history"));
            File.WriteAllText(Path.Combine(root, "20990101-000000", "frames.txt"), "");
            using var db = new RaceDb(path);
            Assert.Equal(0, db.ImportAll(RecordingFiles.Find(root, null)));
            Assert.Equal(0, db.Count("recordings"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            File.Delete(path);
        }
    }

    /// <summary>12-09 Pocono, 1 h ARCA race (full recording, this PC only): 8 cautions of ~340 s in the
    /// transcript; 11 stops of his, the first from the stall before the start.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void PoconoRaceAsHeRanIt()
    {
        if (!Recordings.Full().TryGetValue("20261209-195604", out string? dir))
        {
            return; // full recordings are local only
        }
        RaceLog log = RaceLogBuilder.FromRecording(dir);
        EventRow ev = log.Events.Single(e => e.Track == "Pocono Raceway");
        SessionRow race = log.Sessions.Single(s => s.SubSessionId == ev.SubSessionId && s.Type == "Race");
        Assert.Equal(("ARCA Chevrolet SS", 87, 52), (ev.Car, race.LapsComplete, race.CautionLaps));
        StopRow[] mine = [.. log.Stops.Where(s => s.SubSessionId == ev.SubSessionId && s.SessionNum == race.SessionNum && s.CarIdx == ev.MyCarIdx)];
        Assert.Equal(11, mine.Length);
        Assert.False(mine[0].FromTrack);
        Assert.All(mine.Skip(1), s => Assert.True(s.FromTrack));
        Assert.Equal(143, mine.Max(s => s.OptRepairS!.Value), 0);
        // Box in and launch (12-11, per car): the clean caution stops near tonight's scan (in 1.6-2.0 s, out 1.7-2.6 s);
        // the two box misses he backed up from (726.6 s, 3444.3 s) get neither.
        StopRow[] measured = [.. mine.Where(s => s.BoxInS is not null)];
        Assert.InRange(measured.Length, 5, 8);
        Assert.InRange(Briefing.Median([.. measured.Select(s => s.BoxInS!.Value)])!.Value, 1.2, 2.6);
        Assert.InRange(Briefing.Median([.. measured.Select(s => s.LaunchS!.Value)])!.Value, 1.4, 2.8);
        Assert.All(mine.Where(s => Math.Abs(s.InAtS - 726.6) < 1 || Math.Abs(s.InAtS - 3444.3) < 1), s => Assert.Null(s.BoxInS));
    }
}

/// <summary>The Glen IMSA race, 12-20 (E1 to E4): what races.db got wrong about his stops and laps.</summary>
public class RaceDbGlenTests
{
    private const double Len = 1000;
    private static readonly LapExtras None = new(null, null, null, null, 0, null);

    /// <summary>E2: at the line iRacing gave his place on the lap as -0.00002 for one frame, and the open stop was dropped (lane
    /// 12.2 s, stopped 0.0; really 67.7 and 38.0). Only -1 is out of the world.</summary>
    [Fact]
    public void AHairUnderZeroAtTheLineKeepsTheStop()
    {
        var track = new CarTrack(1, 2, 5, LineGrid.For(5000));
        for (double t = -1; t <= 249; t += 1)
        {
            track.Update(new CarTick(t < 0 ? -1 : (int)(t / 100), ((t % 100) + 100) % 100 / 100, 1, false, 3, -1, 0), new TickContext(t, false, Len), None);
        }
        for (double t = 250; t <= 290; t += 1)
        {
            // Stopped 270..280 just before the line, the line's frame read as a hair under zero.
            double pct = t < 270 ? 0.98 + ((t - 250) * 0.0009) : t < 280 ? 0.998 : t == 284 ? -0.00002 : (t - 280) * 0.002;
            track.Update(new CarTick(t < 284 ? 2 : 3, pct, 1, true, 1, -1, 0), new TickContext(t, false, Len), None);
        }
        track.Update(new CarTick(3, 0.03, 1, false, 3, -1, 0), new TickContext(291, false, Len), None);
        StopRow stop = Assert.Single(track.Stops);
        Assert.Equal((41, 10), ((int)Math.Round(stop.LaneS), (int)Math.Round(stop.StoppedS)));
    }

    private static readonly string[] Corners = ["LF", "RF", "LR", "RR"];

    private static System.Text.Json.JsonElement Frame(bool stall, double odometer, double wear, double optional, int used = 1, double fuel = 20) =>
        System.Text.Json.JsonElement.Parse(string.Join(",", Corners
            .Select(c => $"\"{c}TiresUsed\":{used},\"{c}odometer\":{odometer},\"{c}wearL\":{wear},\"{c}wearM\":{wear},\"{c}wearR\":{wear}")
            .Prepend("{\"PlayerCarInPitStall\":" + (stall ? "true" : "false") + $",\"PitOptRepairLeft\":{optional},\"PitRepairLeft\":0,\"FuelLevel\":{fuel}")) + "}");

    private static StopRow Stop(params System.Text.Json.JsonElement[] frames)
    {
        var watch = new PlayerStopWatch();
        foreach (System.Text.Json.JsonElement f in frames[..^1])
        {
            watch.Update(f, onPitRoad: true);
        }
        return watch.Amend(new StopRow(1, 2, 5, 69, 8310, 8366, 45, false, true, 0.95, 0.04), frames[^1]);
    }

    /// <summary>Stop 3: tread updated on reaching the box (stale 96 % from stop 2 on pit road, 73 % there), held after the new
    /// set; each odometer reset (the set count stayed at 1); 34.4 s of optional repair on offer, 10.7 s left as he pulled away.</summary>
    [Fact]
    public void Stop3ReadsTreadInTheBoxTyresByOdometerAndRepairsDone()
    {
        StopRow stop = Stop(Frame(false, 216400, 0.96, 0), Frame(true, 216600, 0.73, 34.4), Frame(true, 0, 0.73, 20),
            Frame(true, 0, 0.73, 10.7), Frame(true, 0, 0.73, 0), Frame(false, 0, 0.73, 0, fuel: 77));
        Assert.Equal((4, 73.0, 34.4, 23.7), (stop.TyresChanged ?? -1, Math.Round(stop.WearLf!.Value), stop.OptRepairS ?? 0, Math.Round(stop.OptRepairDoneS!.Value, 1)));
    }

    /// <summary>His, 12-23 ("do we not have the tire wear data from end of race?"): iRacing updates the tread in the box and
    /// when the car leaves the track, never on it. Ricard 12-22: 79 % at the lap 21 stop, 53 % (the LF's three strips 65, 48,
    /// 46) read at 5912 s as his car left the track after the flag. The session keeps the last reading.</summary>
    [Fact]
    public void TheSessionKeepsTheTreadAfterTheFlag()
    {
        var conditions = new SessionConditions();
        conditions.Update(Frame(true, 0, 0.79, 0), isRace: true);
        conditions.Update(Frame(false, 0, 0.79, 0), isRace: true);
        conditions.Update(System.Text.Json.JsonElement.Parse("""{"LFwearL":0.65,"LFwearM":0.48,"LFwearR":0.46}"""), isRace: true);
        conditions.Update(System.Text.Json.JsonElement.Parse("{}"), isRace: true); // no tread in the frame: the last one stands
        Assert.Equal(53.0, Math.Round(conditions.TreadEnd[0]!.Value));
        Assert.Equal(79.0, Math.Round(conditions.TreadEnd[1]!.Value));
    }

    /// <summary>Builder 12 (his, 12-23: "inner middle and outer wear"): iRacing's strips run left to right across the car.
    /// Ricard 12-22 at the flag: LF left 65, middle 48, right 46 is outer 65, inner 46 (the debrief's 46 / 48 / 65, front
    /// camber wearing the inside); RF left 53, right 75 is inner 53, outer 75 (the debrief's 53 / 57 / 75).</summary>
    [Fact]
    public void TreadStripsAreInnerMiddleOuterBySide()
    {
        var root = System.Text.Json.JsonElement.Parse(
            """{"LFwearL":0.65,"LFwearM":0.48,"LFwearR":0.46,"RFwearL":0.53,"RFwearM":0.57,"RFwearR":0.75}""");
        Assert.Equal(new TreadStrips(46, 48, 65), Rounded(TreadStrips.Read(root, "LF")));
        Assert.Equal(new TreadStrips(53, 57, 75), Rounded(TreadStrips.Read(root, "RF")));
        Assert.Null(TreadStrips.Read(root, "LR"));
        var conditions = new SessionConditions();
        conditions.Update(root, isRace: true);
        conditions.Update(System.Text.Json.JsonElement.Parse("{}"), isRace: true); // the last reading stands
        Assert.Equal(new TreadStrips(46, 48, 65), Rounded(conditions.TreadEndStrips[0]));
    }

    private static TreadStrips? Rounded(TreadStrips? t) =>
        t is null ? null : new TreadStrips(Math.Round(t.Inner), Math.Round(t.Middle), Math.Round(t.Outer));

    /// <summary>E3: a drive-through never reaches the box, so no tread (it used to show the last stop's).</summary>
    [Fact]
    public void ADriveThroughHasNoTread()
    {
        StopRow stop = Stop(Frame(false, 59400, 0.96, 0), Frame(false, 59600, 0.96, 0), Frame(false, 59800, 0.96, 0));
        Assert.Equal((0, (double?)null, (double?)null), (stop.TyresChanged ?? -1, stop.WearLf, stop.OptRepairDoneS));
    }

    /// <summary>C6 (12-21), BWRL at the Glen 12-15 (`20261215-193922`): he sat in the stall before the race with 18 L and the
    /// odometers at 0, a pit road visit that's no stop. The lap 24 stop read against it: 67 L added (the tank went 5 to 85) and
    /// no tyres (all four changed after the fuel), which put the car's fill at 1.32 L/s. Each visit to pit road reads afresh.</summary>
    [Fact]
    public void EachPitRoadVisitReadsAfresh()
    {
        var watch = new PlayerStopWatch();
        watch.Update(Frame(true, 0, 0.94, 0, fuel: 18), onPitRoad: true);
        watch.Update(Frame(false, 0, 0.94, 0, fuel: 18), onPitRoad: true);
        watch.Update(Frame(false, 135900, 0.76, 0, fuel: 6), onPitRoad: false);
        watch.Update(Frame(false, 135900, 0.76, 0, fuel: 5.12), onPitRoad: true);
        watch.Update(Frame(true, 135900, 0.76, 0, fuel: 84.8), onPitRoad: true);
        watch.Update(Frame(true, 0, 0.76, 0, fuel: 84.8), onPitRoad: true);
        StopRow stop = watch.Amend(new StopRow(1, 2, 5, 24, 3050, 3120, 52.6, false, true, 0.95, 0.04), Frame(false, 0, 0.76, 0, fuel: 84.7));
        Assert.Equal((4, 79.6), (stop.TyresChanged ?? -1, Math.Round(stop.FuelAddedL ?? 0, 1)));
    }
}

/// <summary>His incidents in a session (12-26): races.db said 0 for 30 of his 79 races. iRacing keeps its results' count at 0 until it
/// posts the official results, mostly after the recording has ended; the count is the one Soma saw.</summary>
public class RaceDbIncidentTests
{
    /// <summary>Michigan ARCA 12-26, lap 13: his count goes from 2 to 6 at 680.1 s while iRacing's results say 0 for every car.</summary>
    [Fact]
    public void ARaceKeepsTheCountHeHadNotTheResultsZero()
    {
        RaceLog log = RaceLogBuilder.FromRecording(Path.Combine(Recordings.Root, "michigan_incidents_unposted"));
        SessionRow race = Assert.Single(log.Sessions);
        Assert.Equal(("Race", 6), (race.Type, race.Incidents));
        Assert.Equal((4, 6), (Assert.Single(log.Incidents).Added, log.Incidents[0].Total));
        // The drivers table keeps iRacing's results as they were: 0 for him too until they're posted.
        Assert.Equal(0, log.Drivers.Single(d => d.CarIdx == log.Events[0].MyCarIdx).Incidents);
    }

    [Theory]
    [InlineData(6, 0, 6)] // the results not posted yet
    [InlineData(7, 7, 7)] // posted (Glen practice 12-15: the recording began with his count at 7)
    [InlineData(2, 5, 5)] // posted, with what came after the recording stopped
    [InlineData(null, 3, 3)] // no count from the telemetry
    [InlineData(4, null, 4)] // no result of his: a practice without a timed lap
    [InlineData(null, null, null)]
    public void TheCountSeenUnlessTheResultsSayMore(int? counted, int? posted, int? expected) =>
        Assert.Equal(expected, RaceLogSummary.HisIncidents(counted, posted));

    /// <summary>The same race in full (this PC only): 6 in the race; 0 in qualifying, and 0 in the practice, where he drove out of
    /// the stall as it ended and iRacing has no result of his (null before).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void MichiganInFull()
    {
        if (!Recordings.Full().TryGetValue("20261226-174651", out string? dir))
        {
            return; // full recordings are local only
        }
        RaceLog log = RaceLogBuilder.FromRecording(dir);
        Assert.Equal("0: 0, 1: 0, 2: 6", string.Join(", ", log.Sessions.Select(s => $"{s.SessionNum}: {s.Incidents?.ToString(CultureInfo.InvariantCulture) ?? "none"}")));
    }
}
