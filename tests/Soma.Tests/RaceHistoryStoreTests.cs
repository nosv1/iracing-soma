using Soma.App;

namespace Soma.Tests;

/// <summary>history/races.json as it's saved (12-25: the re-read at start ended unseen in most starts, a races.json.tmp left behind).</summary>
public sealed class RaceHistoryStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("soma-history").FullName;

    private string File1 => Path.Combine(_dir, "races.json");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static RaceRecord Race(int id, int position) => new(id, "2026-12-25T08:00:00Z", 1, "Spa", 1, position, [new(5, "Smith", 2000, 1)]);

    private static readonly string s_spa = Path.Combine(Recordings.Root, "position_lag");

    /// <summary>Something reading the file: Windows refuses the rename over it.</summary>
    private FileStream Reading() => new(File1, FileMode.Open, FileAccess.Read, FileShare.Read);

    [Fact]
    public void ARefusedSaveEndsNeitherTheReReadNorTheLiveLoopAndIsSavedNextTime()
    {
        var store = new RaceHistoryStore(File1);
        store.Upsert(Race(1, 4));
        using (Reading())
        {
            store.SeedFrom([s_spa]);
            store.Upsert(Race(2, 7));
            Assert.Equal(3, store.All().Count);
        }
        Assert.Single(new RaceHistoryStore(File1).All());

        store.Upsert(Race(2, 7)); // nothing new in it

        Assert.Equal(3, new RaceHistoryStore(File1).All().Count);
    }

    [Fact]
    public void AFileInUseForAMomentIsWaitedFor()
    {
        File.WriteAllText(File1, "old");
        using FileStream reading = Reading();

        WholeFile.Write(File1, "new", wait: reading.Dispose);

        Assert.Equal("new", File.ReadAllText(File1));
        Assert.False(File.Exists(File1 + ".tmp"));
    }

    [Fact]
    public void AFileThatStaysInUseIsAnIOException()
    {
        File.WriteAllText(File1, "old");
        using FileStream reading = Reading();

        Assert.Throws<IOException>(() => WholeFile.Write(File1, "new"));
    }

    /// <summary>The first start time seen stays, and a second read changes nothing.</summary>
    [Fact]
    public void ReadAgainTheRecordingIsTheSameRace()
    {
        var store = new RaceHistoryStore(File1);
        store.SeedFrom([s_spa]);
        RaceRecord once = Assert.Single(store.All());
        store.SeedFrom([s_spa]);

        Assert.Same(once, Assert.Single(store.All()));
    }
}
