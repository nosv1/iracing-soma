using Soma.App;

namespace Soma.Tests;

/// <summary>12-08: an older Soma read a newer settings file, failed on one unknown fact row,
/// fell back to defaults, and its next save wiped his track spots. Unknown rows are skipped and
/// an unreadable file is kept, never overwritten.</summary>
public sealed class SettingsStoreTests : IDisposable
{
    /// <summary>12-14: the qualifying countdown came up Off, missing from the defaults, so an older settings file never
    /// got it. Every call has a default.</summary>
    [Fact]
    public void EveryCallHasADefault()
    {
        Dictionary<FactKind, Moment[]> defaults = SomaSettings.DefaultFacts();
        Assert.All(Enum.GetValues<FactKind>(), k => Assert.True(defaults.ContainsKey(k), $"{k} has no default"));
    }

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

    /// <summary>12-20: a setting from a newer Soma (his sections, before the race build had them) is saved back as it was,
    /// not dropped by the next save.</summary>
    [Fact]
    public void ASettingFromANewerSomaSurvivesASave()
    {
        File.WriteAllText(FilePath, """
            { "engineerVoice": "bm_lewis", "trackSectionsFromTheFuture": [{ "trackId": 606, "pcts": [0.08, 0.2] }] }
            """);
        var store = new SettingsStore(FilePath);
        store.Update(store.Current with { EngineerVoice = "bf_emma" });
        string saved = File.ReadAllText(FilePath);
        Assert.Contains("\"trackSectionsFromTheFuture\"", saved, StringComparison.Ordinal);
        Assert.Contains("0.08", saved, StringComparison.Ordinal);
        Assert.Equal("bf_emma", new SettingsStore(FilePath).Current.EngineerVoice);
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
        Assert.Equal([FactKind.CaughtCall, FactKind.FastestBehind], loaded.LapPriority);
    }

    /// <summary>12-09: milestones moved to the line; a file with them on a spot keeps them on.</summary>
    [Fact]
    public void MilestonesOnASpotMoveToTheLine()
    {
        File.WriteAllText(FilePath, """
            { "facts": { "raceMilestone": ["spot2"] }, "lapPriority": ["raceMilestone", "caughtCall"] }
            """);
        SomaSettings loaded = new SettingsStore(FilePath).Current;
        Assert.Equal([Moment.OnChange], loaded.Facts[FactKind.RaceMilestone]);
        Assert.Equal([FactKind.CaughtCall, FactKind.FastestBehind], loaded.LapPriority);
    }

    /// <summary>12-09: his milestones, in range, each once, largest first.</summary>
    [Fact]
    public void MilestonesAreCheckedAndSorted()
    {
        File.WriteAllText(FilePath, """
            { "milestoneLaps": [5, 0, 10, 5, -1, 1000], "milestonePercents": [25, 150, 50] }
            """);
        SomaSettings loaded = new SettingsStore(FilePath).Current;
        Assert.Equal([10, 5], loaded.MilestoneLaps);
        Assert.Equal([50, 25], loaded.MilestonePercents);
        Assert.Equal(
            [new PercentRemainingMilestone(0.5), new PercentRemainingMilestone(0.25), new LapsRemainingMilestone(10), new LapsRemainingMilestone(5)],
            loaded.Milestones().RaceMilestones);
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
