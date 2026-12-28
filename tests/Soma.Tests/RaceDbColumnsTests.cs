using Soma.App;

namespace Soma.Tests;

/// <summary>Inserts name their columns (12-27): the builder-13 races.db, with a column more in events and drivers, failed every
/// import of the released builder-12 Soma ("table events has 15 columns but 14 values were supplied").</summary>
public class RaceDbColumnsTests
{
    /// <summary>Each table's list is a new database's columns, in order (generated ones, like events.offline, left out).</summary>
    [Fact]
    public void EveryListIsTheTablesColumns()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-columns-{Guid.NewGuid():N}.db");
        try
        {
            using var db = new RaceDb(path);
            foreach (RowTable table in RaceDbSchema.RowTables)
            {
                List<string> columns = [.. db.Rows($"SELECT name FROM pragma_table_xinfo('{table.Name}') WHERE hidden = 0").Select(r => (string)r[0]!)];
                Assert.Equal(columns, table.Columns);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>A database from a newer builder, a column more in every table: an older Soma's rows still go in, the new column NULL.</summary>
    [Fact]
    public void ANewerDatabaseTakesTheRows()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-newer-{Guid.NewGuid():N}.db");
        try
        {
            using var db = new RaceDb(path);
            foreach (RowTable table in RaceDbSchema.RowTables)
            {
                db.Run($"ALTER TABLE {table.Name} ADD COLUMN from_a_newer_builder TEXT");
            }
            db.Import("michigan_incidents_unposted", RaceLogBuilder.FromRecording(Path.Combine(Recordings.Root, "michigan_incidents_unposted")));
            Assert.True(db.Count("laps") > 0);
            Assert.True(db.Count("drivers") > 0);
            Assert.Equal(0L, (long)db.Rows("SELECT COUNT(*) FROM events WHERE from_a_newer_builder IS NOT NULL")[0][0]!);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>12-27 at 10:41 and 11:00: Soma opened races.db for the import and the practice watch at once, both dropped and
    /// made the rating views, and the practice read failed ("view irating_by_category already exists"). Opens at the same
    /// moment, 8 at a time, 60 rounds: every one succeeds. Each on its own thread (12-27): on the shared pool, a full test run
    /// left the 8 waiting for threads (90 s), and after 10 s they went ahead one by one, not at the same moment.</summary>
    [Fact]
    [Trait("Category", "Slow")] // 60 rounds to catch a race that shows only sometimes: before a merge, not on every change
    public async Task OpensAtTheSameMomentAllSucceed()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-opens-{Guid.NewGuid():N}.db");
        try
        {
            using (new RaceDb(path)) { } // the tables exist; the race is on the views and columns each open makes again
            for (int round = 0; round < 60; round++)
            {
                using var start = new Barrier(8);
                Task[] opens = [.. Enumerable.Range(0, 8).Select(_ => Task.Factory.StartNew(() =>
                {
                    Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(10)), "the 8 opens didn't start together");
                    using var db = new RaceDb(path);
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))];
                await Task.WhenAll(opens).WaitAsync(TimeSpan.FromSeconds(60)); // throws the first failed open's exception
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
