using Soma.App;

namespace Soma.Tests;

/// <summary>The data behind each briefing row (his ask, 12-11), on cases worked by hand.</summary>
public class BriefingEvidenceTests
{
    /// <summary>Tsukuba 12-08, his race: 27.50 L at the start, 26.7935 at the line after lap 1, a green lap the
    /// median of 0.6490, 0.6379, 0.6458, 0.6470, 0.6415 = 0.6458. (27.5 − 26.7935 − 0.6458) ÷ 0.6458 = 0.0607 ÷ 0.6458
    /// = 0.0940 laps: what the briefing showed as 0.1.</summary>
    [Fact]
    public void BeforeGreenWorkedOut()
    {
        var green = new GreenFuel(27.5, 26.7935, 0.6458, [0.6490, 0.6379, 0.6458, 0.6470, 0.6415]);
        Assert.Equal(0.0940, green.Laps, 4);
        BriefingFacts facts = Facts([Race(green)]);

        List<string> lines = BriefingEvidence.BeforeGreen(facts);

        Assert.Contains(lines, l => l.StartsWith("12-08 17:42: started 27.50 L, 26.79 L at the line after lap 1", StringComparison.Ordinal)
            && l.EndsWith("(27.50 − 26.79 − 0.646) ÷ 0.646 = 0.09 laps", StringComparison.Ordinal));
        Assert.Equal("Median 0.09 laps.", lines[^1]);
    }

    [Fact]
    public void WhenFromTheRecordingName()
    {
        Assert.Equal("12-08 17:42 Race", BriefingData.When("20261208-174230", "Race"));
        Assert.Equal("12-08 17:42", BriefingData.When("20261208-174230", ""));
        Assert.Equal("odd-name", BriefingData.When("odd-name", ""));
    }

    /// <summary>Pit lane at 24.0 s, this car into the box 1.8 s and launch 2.1 s: a stop 24.0 + 1.8 + 2.1 = 27.9 s. With
    /// no stop of this car's, no total (his rule, 12-11: no other car's data; it used a fixed 3.9 s before).</summary>
    [Fact]
    public void PitStopUsesThisCarsBoxOnly()
    {
        List<Point> lane = [new("12-08 17:42 Race", 10, 24.0)];
        BriefingFacts measured = Facts([], lane) with { Box = [("12-08 17:42 Race, lap 10", 1.8, 2.1)] };
        BriefingFacts unmeasured = Facts([], lane);

        string with = Assert.Single(BriefingRows.Checklist(measured), r => r.What == "Pit lane").Value;
        string without = Assert.Single(BriefingRows.Checklist(unmeasured), r => r.What == "Pit lane").Value;

        Assert.Equal("Drive-through 24.0 s · a stop 27.9 s + the fill", with);
        Assert.Equal("Drive-through 24.0 s · box in and out not measured for this car", without);
    }

    /// <summary>100 stops: the rule line, 100 stops, the median and the box line are 103 lines; capped at 80, the last
    /// one says how many more (103 − 79 = 24).</summary>
    [Fact]
    public void EvidenceIsCapped()
    {
        List<Point> lane = [.. Enumerable.Range(1, 100).Select(i => new Point("12-08 17:42 Race", i, 24.0))];

        List<string> lines = BriefingEvidence.PitLane(Facts([], lane));

        Assert.Equal(BriefingEvidence.MaxLines, lines.Count);
        Assert.Equal("… and 24 more", lines[^1]);
    }

    /// <summary>The car's full tank beside the race's (12-30, his): the Merc (car 156) at the Nordschleife (249) with a
    /// 26.5 L tank, and 106 L somewhere else; not in a session, so the biggest races.db has had: 26.5 of 106, 25 %.</summary>
    [Fact]
    public void TheCarsFullTankBesideTheRaces()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-full-tank-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new RaceDb(path))
            {
                db.Run("INSERT INTO events (recording, subsession_id, track_id, car_id, my_car_idx, fuel_max_l, started_utc) VALUES ('20270101-080148', 1, 249, 156, 0, 26.5, '2027-01-01T14:01:48Z')");
                db.Run("INSERT INTO events (recording, subsession_id, track_id, car_id, my_car_idx, fuel_max_l, started_utc) VALUES ('20261229-190919', 2, 166, 156, 0, 106.0, '2026-12-30T01:09:19Z')");
            }

            BriefingReport report = new BriefingSource(path).Report(new BriefingAsk(249, 156, null, null), new SomaSettings());

            Assert.Equal((26.5, 106.0), (report.TankL, report.FullTankL));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>The Nordschleife 01-01 (his: "it says no races here yet ... yes there was"): a 3-lap race, so no car ran the
    /// 5 green laps from lap 2 that judge a leader. The estimate stays (his: "the rule's fine"); the words say why.</summary>
    [Fact]
    public void AShortRaceHereIsNotNoRaces()
    {
        RaceStats shortRace = new(new DbRace("20270101-010727", 1, 0, null, 3, null, 16, 40, null, "Road", 20832), null, null, null, null);

        BriefingRow none = Assert.Single(BriefingRows.Checklist(Facts([])), r => r.What == "Leaders' pace");
        BriefingRow one = Assert.Single(BriefingRows.Checklist(Facts([shortRace])), r => r.What == "Leaders' pace");

        Assert.Equal("no races here yet", none.Source);
        Assert.Equal("1 race here, too few dry laps", one.Source);
        Assert.StartsWith("1 race here, none with 5 dry green laps from lap 2 to judge the leaders, so an estimate", one.Why, StringComparison.Ordinal);
        Assert.StartsWith("1 race here, none with 5", BriefingEvidence.Leaders(Facts([shortRace]))[0], StringComparison.Ordinal);
    }

    /// <summary>The Nordschleife 01-01: the race (20270101-010727, his 3 laps) and, 5 min after the flag, 19 s back on the
    /// finished server (20270101-013741, other cars' laps, none of his). One race, the one with his laps; the rating
    /// history already kept one per server.</summary>
    [Fact]
    public void OneServerInTwoRecordingsIsOneRace()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-one-server-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new RaceDb(path))
            {
                AddServer(db, 91170051, cars: 3, laps: 3, "20270101-010727");
                AddServer(db, 91170051, cars: 0, laps: 0, "20270101-013741");
                db.Run("INSERT INTO laps (recording, subsession_id, session_num, car_idx, lap, lap_time_s) VALUES ('20270101-013741', 91170051, 2, 5, 3, 400.0)");

                List<DbRace> races = BriefingData.Races(db, 191, 198);

                Assert.Equal("20270101-010727", Assert.Single(races).Recording);
                Assert.Single(BriefingData.Races(db, 0, 0));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    private static RaceStats Race(GreenFuel green) =>
        new(new DbRace("20261208-174230", 2, 0, green.StartL, null, 1200, 3, 12, 10.0, "Road", 2045), null, null, null, green.Laps)
        {
            Green = green,
        };

    /// <summary>Only a measured stop times the fill (his rule, 12-13): driven in from the track, stopped once in the box,
    /// driven out, nothing repaired. Pocono 12-09 (ARCA, car 198) logged eight fuel-only stops of his: the two box misses
    /// he backed up from (lap 8, 7.7 s; lap 38, 18.0 s) and the two with optional repairs (lap 58, 72.2 s for 35.2 L;
    /// lap 70, 85.3 s; lap 75, 0.015 s left when he drove off with the damage still showing) timed something else,
    /// leaving five of 4.1-5.6 s. Charlotte 12-11 (Trucks, car 111) logged his sit in
    /// the stall before the start as a lap-1 stop (4.5 L, 88.5 s). Full recordings, this PC only.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void OnlyAMeasuredStopTimesTheFill()
    {
        Dictionary<string, string> full = Recordings.Full();
        if (!full.TryGetValue("20261209-195604", out string? pocono) || !full.TryGetValue("20261211-230419", out string? charlotte))
        {
            return; // full recordings are local only
        }
        string path = Path.Combine(Path.GetTempPath(), $"soma-fuelstops-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new RaceDb(path))
            {
                db.Import("20261209-195604", RaceLogBuilder.FromRecording(pocono));
                db.Import("20261211-230419", RaceLogBuilder.FromRecording(charlotte));

                List<(string When, double Litres, double StoppedS)> arca = BriefingData.FuelStops(db, 198);

                Assert.Equal(5, arca.Count);
                Assert.All(arca, s => Assert.InRange(s.StoppedS, 4.0, 6.0));
                Assert.Empty(BriefingData.FuelStops(db, 111));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>The Glen on 12-15 (his screenshot: every stop 20 s dearer than two hours before): his four and five of
    /// others' from a race with damaged cars, whose repairs aren't recorded. With under 3 of his, every car's.</summary>
    [Fact]
    public void TheLaneIsHisOnceHeHasThreeStops()
    {
        static (Point, bool) Stop(double s, bool mine) => (new Point(mine ? "you" : "other", 1, s), mine);
        (Point, bool)[] his = [Stop(28.0, true), Stop(29.0, true), Stop(65.9, true), Stop(28.9, true)];
        (Point, bool)[] theirs = [Stop(51.0, false), Stop(49.4, false), Stop(21.3, false), Stop(158.1, false), Stop(462.6, false)];

        Assert.Equal(28.95, Briefing.Median([.. BriefingData.OwnFirst([.. his, .. theirs]).Select(p => p.Value)])!.Value, 2);
        Assert.Equal(7, BriefingData.OwnFirst([.. his.Take(2), .. theirs]).Count);
    }

    /// <summary>One recording, two servers, both raced as session 2 (12-27, 20261208-213203: subsession 90678312 at track 191,
    /// 23 cars; 90678447 at track 605, 7 cars). The briefing read a race's laps and cars by recording and session number,
    /// so each race got both servers'. Here the two servers share track and car, so his own laps would mix too.</summary>
    [Fact]
    public void TwoServersInOneRecordingStayApart()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-two-servers-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new RaceDb(path))
            {
                AddServer(db, 90678312, cars: 23, laps: 1);
                AddServer(db, 90678447, cars: 7, laps: 12);

                List<DbRace> races = BriefingData.Races(db, 191, 198);

                Assert.Equal([90678312, 90678447], races.Select(r => r.SubsessionId).Order());
                DbRace big = races.Single(r => r.SubsessionId == 90678312), small = races.Single(r => r.SubsessionId == 90678447);
                Assert.Equal(23, BriefingData.RaceLaps(db, big).Count);
                Assert.Equal(7 * 12, BriefingData.RaceLaps(db, small).Count);
                Assert.All(BriefingData.RaceLaps(db, small), l => Assert.Equal(90678447, l.SubsessionId));
                Assert.Equal(23, BriefingData.RaceCars(db, big).Count);
                Assert.Equal(7, BriefingData.RaceCars(db, small).Count);
                Assert.Equal(2, BriefingData.RunLaps(db, 191, 198).Count);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>A server in a recording (20261208-213203 unless named): its event, its race (session 2), and each car's laps;
    /// his car is 0.</summary>
    private static void AddServer(RaceDb db, int subsession, int cars, int laps, string rec = "20261208-213203")
    {
        db.Run("INSERT INTO events (recording, subsession_id, track_id, car_id, my_car_idx, started_utc) VALUES ($p0, $p1, 191, 198, 0, $p2)",
            rec, subsession, $"2026-12-09T03:{subsession % 60:00}:00Z");
        db.Run("INSERT INTO sessions (recording, subsession_id, session_num, type) VALUES ($p0, $p1, 2, 'Race')", rec, subsession);
        for (int car = 0; car < cars; car++)
        {
            db.Run("INSERT INTO drivers (recording, subsession_id, session_num, car_idx, car) VALUES ($p0, $p1, 2, $p2, 'Merc')", rec, subsession, car);
            for (int lap = 1; lap <= laps; lap++)
            {
                db.Run("INSERT INTO laps (recording, subsession_id, session_num, car_idx, lap, lap_time_s) VALUES ($p0, $p1, 2, $p2, $p3, 100.0)",
                    rec, subsession, car, lap);
            }
        }
    }

    private static BriefingFacts Facts(List<RaceStats> here, List<Point>? lane = null) =>
        new(new MyLaps([], []), here, here, lane ?? [], 0, "road", SpotsSet: false);
}
