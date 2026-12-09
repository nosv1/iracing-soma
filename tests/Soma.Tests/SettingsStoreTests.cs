using Soma.App;

namespace Soma.Tests;

/// <summary>12-08: an older Soma read a newer settings file, failed on one unknown fact row,
/// fell back to defaults, and its next save wiped his track spots. Unknown rows are skipped and
/// an unreadable file is kept, never overwritten.</summary>
public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "soma-settings-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "settings.json");

    public SettingsStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void AFactRowFromANewerSomaIsSkippedAndTheRestKept()
    {
        File.WriteAllText(FilePath, """
            {
              "engineerVoice": "bm_lewis",
              "facts": { "caughtCall": ["spot2"], "someFutureFact": ["joining"], "flags": ["onChange", "someFutureMoment"] },
              "trackSpots": { "523": { "spot1": 0.15, "spot2": 0.62 } }
            }
            """);
        SomaSettings loaded = new SettingsStore(FilePath).Current;
        Assert.Equal("bm_lewis", loaded.EngineerVoice);
        Assert.Equal([Moment.Spot2], loaded.MomentsOf(FactKind.CaughtCall));
        Assert.Equal([Moment.OnChange], loaded.MomentsOf(FactKind.Flags));
        Assert.Equal(new TrackSpots(0.15, 0.62), loaded.SpotsFor(523));
    }

    /// <summary>12-09: his lap call order is kept; a kind from a newer Soma or a non-lap kind is
    /// dropped, a missing lap kind goes last.</summary>
    [Fact]
    public void LapPriorityKeepsHisOrderAndFillsTheRest()
    {
        File.WriteAllText(FilePath, """
            { "lapPriority": ["gapAhead", "someFutureFact", "flags", "caughtCall", "gapAhead"] }
            """);
        SomaSettings loaded = new SettingsStore(FilePath).Current;
        Assert.Equal(
            [FactKind.GapAhead, FactKind.CaughtCall, FactKind.RaceMilestone, FactKind.SlowestAhead],
            loaded.LapPriority);
    }

    [Fact]
    public void AnUnreadableFileIsKeptBeforeAnythingIsSaved()
    {
        File.WriteAllText(FilePath, "{ this is not json");
        var store = new SettingsStore(FilePath);
        store.Update(store.Current with { Volume = 0.5 });
        Assert.Equal("{ this is not json", File.ReadAllText(FilePath + ".bad"));
    }
}
