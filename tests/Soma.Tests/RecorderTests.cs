using System.Collections.Concurrent;
using Soma.App;

namespace Soma.Tests;

/// <summary>The recorder over a made-up evening (12-25): its files are what replay, races.db and the archive read.</summary>
public sealed class RecorderTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private readonly string _root = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "soma-recorder-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Every reading a second later than the last, so two events in one test don't share a folder name.</summary>
    private sealed class SteppingClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 25, 18, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => _now = _now.AddSeconds(1);
    }

    private static RecorderTick At(int tick, int yamlUpdate, string track = "Michigan", int session = 7) =>
        new(session, tick, $"WeekendInfo:\n TrackName: {track}\n Update: {yamlUpdate}\n", yamlUpdate, () => $$"""{"SessionTick":{{tick}}}""");

    /// <summary>The ticks in a recording's frames, and its YAML by tick, read as replay reads them.</summary>
    private static (List<int> Frames, SortedDictionary<int, string> Yaml) Read(string folder)
    {
        List<int> frames = [.. File.ReadLines(Path.Combine(folder, RecordingFiles.Frames))
            .Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement.GetProperty("SessionTick").GetInt32())];
        string yaml = Path.Combine(folder, "yaml_history");
        Dictionary<string, string> index = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(yaml, "index.json")))!;
        return (frames, new(index.ToDictionary(p => int.Parse(p.Key, System.Globalization.CultureInfo.InvariantCulture), p => File.ReadAllText(Path.Combine(yaml, p.Value)))));
    }

    /// <summary>Six ticks are one frame, and iRacing's YAML changes on any of them: it's saved with the next frame, never at a tick without
    /// one, which replay refuses.</summary>
    [Fact]
    public void EveryYamlTickIsAFrameTick()
    {
        using (var recorder = new Recorder(_root, clock: new SteppingClock()))
        {
            recorder.Connected();
            for (int tick = 1; tick <= 60; tick++)
            {
                recorder.OnTick(At(tick, yamlUpdate: tick < 9 ? 1 : tick < 31 ? 2 : 3)); // 9 is between frames, 31 is one
            }
        }

        (List<int> frames, SortedDictionary<int, string> yaml) = Read(Assert.Single(Directory.GetDirectories(_root)));
        Assert.Equal([1, 7, 13, 19, 25, 31, 37, 43, 49, 55], frames);
        Assert.Equal([1, 13, 31], yaml.Keys);
        Assert.Contains("Update: 2", yaml[13], StringComparison.Ordinal);
    }

    /// <summary>12-08, race 2: iRacing moved to the next event while recording, and both events' YAML shared one tick index. A tick that
    /// starts again is a new event: its own folder, with its own YAML even when iRacing's change count is the same.</summary>
    [Fact]
    public void ANewEventGetsItsOwnFolder()
    {
        using var ended = new BlockingCollection<string>();
        using (var recorder = new Recorder(_root, ended.Add, new SteppingClock()))
        {
            recorder.Connected();
            foreach (int tick in new[] { 9000, 9006, 9012 })
            {
                recorder.OnTick(At(tick, yamlUpdate: 4, "Langley"));
            }
            foreach (int tick in new[] { 20, 26 })
            {
                recorder.OnTick(At(tick, yamlUpdate: 4, "Michigan", session: 8));
            }
            Assert.True(ended.TryTake(out string? first, Wait), "told that the first event's recording ended");
            Assert.EndsWith("Michigan", TrackOf(recorder.Folder!), StringComparison.Ordinal);
            Assert.NotEqual(first, recorder.Folder);
        }

        List<string> folders = [.. Directory.GetDirectories(_root).Order(StringComparer.Ordinal)];
        Assert.Equal(2, folders.Count);
        Assert.Equal([9000, 9006, 9012], Read(folders[0]).Frames);
        Assert.Equal([9000], Read(folders[0]).Yaml.Keys);
        Assert.Equal([20, 26], Read(folders[1]).Frames);
        Assert.Equal([20], Read(folders[1]).Yaml.Keys);
        Assert.EndsWith("Langley", TrackOf(folders[0]), StringComparison.Ordinal);
        Assert.All(folders, f => Assert.True(File.Exists(Path.Combine(f, Recorder.FinishedFile))));
    }

    private static string TrackOf(string folder) =>
        File.ReadLines(Directory.GetFiles(Path.Combine(folder, "yaml_history"), "*.yaml").Single()).Single(l => l.Contains("TrackName", StringComparison.Ordinal));

    /// <summary>Nothing to record: iRacing not there yet, no session YAML, or a blip frame (session 0, tick 0, seen mid-race 12-08), which
    /// must not look like a new event either.</summary>
    [Fact]
    public void ABlipIsNeitherAFrameNorANewEvent()
    {
        using (var recorder = new Recorder(_root, clock: new SteppingClock()))
        {
            recorder.OnTick(At(100, 1)); // not connected
            recorder.Connected();
            recorder.OnTick(At(100, 1) with { Yaml = "" });
            Assert.Null(recorder.Folder);
            recorder.OnTick(At(106, 1));
            recorder.OnTick(At(0, 1, session: 0));
            recorder.OnTick(At(112, 1));
            recorder.End();
            recorder.OnTick(At(118, 1)); // one still on its way at the disconnect
            Assert.Null(recorder.Folder);
        }
        Assert.Equal([106, 112], Read(Assert.Single(Directory.GetDirectories(_root))).Frames);
    }
}
