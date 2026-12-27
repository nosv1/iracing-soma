using Microsoft.Data.Sqlite;
using Soma.App;

namespace Soma.Tests;

/// <summary>His rating history (12-27, his: "can I reach 2000?" should be easy to answer next time, and future proof; store
/// everyone's licence, not just his). races.db keeps whether an event was official and every driver's licence; the views
/// rating_history and irating_by_category answer from them.</summary>
public class RatingHistoryTests
{
    /// <summary>Michigan ARCA 12-26 (committed fixture): an official oval race, his licence B 1.76 at 1723, and a licence for
    /// every driver in it.</summary>
    [Fact]
    public void ARecordingKeepsOfficialAndEveryLicence()
    {
        RaceLog log = RaceLogBuilder.FromRecording(Path.Combine(Recordings.Root, "michigan_incidents_unposted"));
        EventRow ev = Assert.Single(log.Events);
        Assert.True(ev.Official);
        DriverRow me = log.Drivers.Single(d => d.CarIdx == ev.MyCarIdx);
        Assert.Equal(("B 1.76", 1723), (me.Licence, me.IRating));
        Assert.All(log.Drivers, d => Assert.Matches(@"^[RDCBAP] \d\.\d\d$", d.Licence));
    }

    [Fact]
    public void TheYamlSaysOfficialOnlyWhenItSaysOne()
    {
        const string Head = "WeekendInfo:\n TrackID: 1\n";
        const string Drivers = "DriverInfo:\n Drivers:\n - CarIdx: 1\n   LicString: A 3.45\n - CarIdx: 2\n";
        EventYaml ev = RaceDbYaml.Parse(Head + " Official: 1\n" + Drivers);
        Assert.True(ev.Official);
        Assert.Equal(["A 3.45", ""], ev.Drivers.Select(d => d.LicString));
        Assert.False(RaceDbYaml.Parse(Head + " Official: 0\n" + Drivers).Official);
        Assert.False(RaceDbYaml.Parse(Head + Drivers).Official);
    }

    /// <summary>Three sports car events and an oval one: the first read from two recordings (Soma restarted), the second a
    /// hosted race whose estimate doesn't count. irating_next is the rating at the next event in the same category.</summary>
    [Fact]
    public void TheHistoryAnswersPerCategory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-ratings-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new RaceDb(path))
            {
                db.Import("20261201-100000", Event(1, "SportsCar", official: true, 1900, "A 3.10", (8, 6, 40.0)));
                db.Import("20261201-110000", Event(1, "SportsCar", official: true, 1900, "A 3.10", (8, 6, 40.0)));
                db.Import("20261202-100000", Event(2, "SportsCar", official: false, 1940, "A 3.10", (10, 3, 30.0)));
                db.Import("20261203-100000", Event(3, "Oval", official: true, 1600, "B 2.40", (9, 12, -20.0)));
                db.Import("20261204-100000", Event(4, "SportsCar", official: true, 1940, "A 3.22", (7, 9, -15.0)));
            }
            Assert.Equal(
                ["1 SportsCar 1900 A 3.10 3.1 40.0 1940", "2 SportsCar 1940 A 3.10 3.1 - 1940", "3 Oval 1600 B 2.40 2.4 -20.0 -",
                    "4 SportsCar 1940 A 3.22 3.22 -15.0 -"],
                Rows(path, """
                    SELECT subsession_id || ' ' || category || ' ' || irating || ' ' || licence || ' ' || safety_rating || ' '
                        || COALESCE(CAST(irating_change_est AS TEXT), '-') || ' ' || COALESCE(irating_next, '-')
                    FROM rating_history ORDER BY recording
                    """));
            // Sports car: three events, two official races, one at or ahead of the line; now 1940 - 15 = 1925.
            Assert.Equal(
                ["Oval 1 1 0 1600 1600 1580 B 2.40", "SportsCar 3 2 1 1900 1940 1925 A 3.22"],
                Rows(path, """
                    SELECT category || ' ' || events || ' ' || official_races || ' ' || at_or_ahead_of_line || ' ' || first_irating
                        || ' ' || peak_irating || ' ' || CAST(now_irating AS INTEGER) || ' ' || licence
                    FROM irating_by_category ORDER BY category
                    """));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void ADatabaseFromBeforeGetsTheColumnsAndViews()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-ratings-{Guid.NewGuid():N}.db");
        try
        {
            using (var old = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                old.Open();
                using SqliteCommand cmd = old.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE events (
                        recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_id INTEGER, series_id INTEGER,
                        track_id INTEGER, track TEXT, track_config TEXT, category TEXT, track_length_m REAL, car TEXT,
                        car_id INTEGER, my_car_idx INTEGER, fuel_max_l REAL, started_utc TEXT,
                        offline INTEGER GENERATED ALWAYS AS (subsession_id = 0) VIRTUAL);
                    CREATE TABLE drivers (
                        recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL,
                        car_idx INTEGER NOT NULL, user_id INTEGER, name TEXT, irating INTEGER, car_class_id INTEGER, car TEXT,
                        start_position INTEGER, finish_position INTEGER, laps_complete INTEGER, best_lap_s REAL,
                        incidents INTEGER, reason_out TEXT);
                    """;
                cmd.ExecuteNonQuery();
            }
            using (var db = new RaceDb(path))
            {
                Assert.True(db.HasColumn("events", "official"));
                Assert.True(db.HasColumn("drivers", "licence"));
                db.Import("20261204-100000", Event(4, "Formula", official: true, 1800, "A 2.90", (6, 1, 80.0)));
            }
            Assert.Equal(["Formula 1800 A 2.90"], Rows(path, "SELECT category || ' ' || irating || ' ' || licence FROM rating_history"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>One event: him at car 0 in a race, with his line, class finish and estimate.</summary>
    private static RaceLog Event(int sub, string category, bool official, int irating, string licence, (int Line, int Finish, double Est) race)
    {
        var log = new RaceLog();
        log.Events.Add(new EventRow(sub, 1, 1, 1, "T", "", category, 1000, "Car", 1, 0, 100, "", "") { Official = official });
        log.Sessions.Add(new SessionRow(sub, 2, "Race")
        {
            LapsComplete = 20, MyIRating = irating, IRatingLine = race.Line, FinishClassPosition = race.Finish, IRatingChangeEst = race.Est,
        });
        log.Drivers.Add(new DriverRow(sub, 2, 0, 1, "Him", irating, 1, "Car", 1, race.Finish, 20, null, null, "") { Licence = licence });
        return log;
    }

    private static List<string> Rows(string path, string sql)
    {
        using var read = new SqliteConnection($"Data Source={path};Pooling=False");
        read.Open();
        using SqliteCommand q = read.CreateCommand();
#pragma warning disable CA2100 // the test's own SQL
        q.CommandText = sql;
#pragma warning restore CA2100
        using SqliteDataReader r = q.ExecuteReader();
        var rows = new List<string>();
        while (r.Read() && rows.Count < 100)
        {
            rows.Add(r.GetString(0));
        }
        return rows;
    }
}
