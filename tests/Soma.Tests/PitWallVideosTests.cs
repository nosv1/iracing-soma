using System.Text;
using System.Text.Json;
using Soma.App;

namespace Soma.Tests;

/// <summary>The pit wall's videos, saved in Soma (his, 12-30: "As soon as I paste that link into a recording, that needs to be
/// saved ... this link can be for multiple sessions"): a video covers several recordings, each session keeps its own sync point,
/// every list is capped, bad input is refused, and the file is never lost.</summary>
public sealed class PitWallVideosTests : IDisposable
{
    private const string Video = "ZWlNM5QX7qU", Other = "abc_DEF-123", Race = "20261229-190919", Practice = "20261229-180102";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "soma-videos-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "history", "videos.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private PitWallVideos Store() => new(FilePath);

    private static PitWallAnchorAsk Point(string key, int session, double? yt, double? rec) => new(Video, key, session, yt, rec);

    [Fact]
    public void AVideoCoversSeveralRecordingsAndComesBackAfterARestart()
    {
        PitWallVideos store = Store();
        store.Attach(Race, Video);
        PitWallVideo both = store.Attach(Practice, Video);
        Assert.Equal([Race, Practice], both.Recordings);
        store.SetAnchor(Point(Race, 2, 600, 1060));
        store.SetAnchor(Point(Practice, 0, 30, 412.5));

        PitWallVideos again = Store(); // Soma restarted
        PitWallVideo saved = Assert.Single(again.Of(Race));
        Assert.Equal([Race, Practice], saved.Recordings);
        Assert.Equal(new PitWallAnchor(600, 1060), saved.Anchors[$"{Race}|2"]);
        Assert.Equal(new PitWallAnchor(30, 412.5), saved.Anchors[$"{Practice}|0"]);
        Assert.Equal(1, again.Counts()[Practice]);
        Assert.False(File.Exists(FilePath + ".tmp")); // written beside it, then renamed over it
    }

    [Fact]
    public void ARecordingWithSeveralVideosShowsTheLatestFirst()
    {
        PitWallVideos store = Store();
        store.Attach(Race, Video);
        store.Attach(Race, Other);
        Assert.Equal([Other, Video], store.Of(Race).Select(v => v.Id));
        store.Attach(Race, Video); // pasted again: it's the one he's using
        Assert.Equal([Video, Other], store.Of(Race).Select(v => v.Id));
        Assert.Equal(2, store.Counts()[Race]);
    }

    [Fact]
    public void DetachingTakesThatRecordingsSyncPointsAndTheLastOneTheVideo()
    {
        PitWallVideos store = Store();
        store.SetAnchor(Point(Race, 2, 600, 1060)); // a sync point attaches the video
        store.SetAnchor(Point(Practice, 0, 30, 412));
        PitWallVideo left = store.Detach(Race, Video);
        Assert.Equal([Practice], left.Recordings);
        Assert.Equal([$"{Practice}|0"], left.Anchors.Keys);
        Assert.Empty(store.Of(Race));

        PitWallVideo gone = store.Detach(Practice, Video);
        Assert.Empty(gone.Recordings);
        Assert.Empty(Store().Counts());
    }

    [Fact]
    public void BothTimesNullClearsOneSessionsPoint()
    {
        PitWallVideos store = Store();
        store.SetAnchor(Point(Race, 1, 0, 1000));
        store.SetAnchor(Point(Race, 2, 600, 1060));
        PitWallVideo video = store.SetAnchor(Point(Race, 2, null, null));
        Assert.Equal([$"{Race}|1"], video.Anchors.Keys);
        Assert.Equal([Race], video.Recordings); // still attached
    }

    [Theory]
    [InlineData("""{"key":"20261229-190919","id":"short"}""")]
    [InlineData("""{"key":"20261229-190919","id":"ZWlNM5QX7q<"}""")]
    [InlineData("""{"key":"../settings","id":"ZWlNM5QX7qU"}""")]
    [InlineData("""{"key":"20261229-190919"}""")]
    [InlineData("""{"key":"20261229-190919","id":42}""")]
    [InlineData("""not json""")]
    [InlineData("""null""")]
    public void BadInputIsA400WithItsReason(string body)
    {
        PitWallVideos store = Store();
        PitWallAnswer answer = PitWallVideoRoutes.Post(store, PitWallVideoRoutes.Attach, body);
        Assert.Equal(400, answer.Code);
        Assert.False(string.IsNullOrWhiteSpace(ErrorOf(answer)));
        Assert.False(File.Exists(FilePath)); // nothing saved
    }

    [Theory]
    [InlineData("""{"id":"ZWlNM5QX7qU","key":"20261229-190919","session":2,"yt":600}""")]
    [InlineData("""{"id":"ZWlNM5QX7qU","key":"20261229-190919","session":2,"yt":-1,"rec":5}""")]
    [InlineData("""{"id":"ZWlNM5QX7qU","key":"20261229-190919","session":99,"yt":1,"rec":5}""")]
    [InlineData("""{"id":"ZWlNM5QX7qU","key":"20261229-190919","yt":1,"rec":5}""")]
    [InlineData("""{"id":"ZWlNM5QX7qU","key":"20261229-190919","session":2,"yt":1,"rec":1e12}""")]
    public void ABadSyncPointIsA400(string body) =>
        Assert.Equal(400, PitWallVideoRoutes.Post(Store(), PitWallVideoRoutes.Anchor, body).Code);

    [Fact]
    public void TheRoutesAnswerTheVideo()
    {
        PitWallVideos store = Store();
        PitWallAnswer attached = PitWallVideoRoutes.Post(store, PitWallVideoRoutes.Attach, $$"""{"key":"{{Race}}","id":"{{Video}}"}""");
        Assert.Equal(200, attached.Code);
        using (JsonDocument json = JsonDocument.Parse(attached.Body))
        {
            Assert.Equal(Video, json.RootElement.GetProperty("id").GetString());
            Assert.Equal(Race, json.RootElement.GetProperty("recordings")[0].GetString());
        }
        PitWallAnswer anchored = PitWallVideoRoutes.Post(store, PitWallVideoRoutes.Anchor,
            $$"""{"id":"{{Video}}","key":"{{Race}}","session":2,"yt":600.25,"rec":1060.5}""");
        using (JsonDocument json = JsonDocument.Parse(anchored.Body))
        {
            JsonElement point = json.RootElement.GetProperty("anchors").GetProperty($"{Race}|2");
            Assert.Equal(600.25, point.GetProperty("yt").GetDouble());
            Assert.Equal(1060.5, point.GetProperty("rec").GetDouble());
        }
        using (JsonDocument json = JsonDocument.Parse(PitWallVideoRoutes.Get(store, Race).Body))
        {
            Assert.Equal(1, json.RootElement.GetProperty("videos").GetArrayLength());
        }
        Assert.Equal(400, PitWallVideoRoutes.Get(store, "nope").Code);
        Assert.Equal(404, PitWallVideoRoutes.Post(store, PitWallVideoRoutes.Detach, $$"""{"key":"{{Race}}","id":"{{Other}}"}""").Code);
        Assert.Equal(404, PitWallVideoRoutes.Post(store, PitWallVideoRoutes.Anchor, $$"""{"id":"{{Other}}","key":"{{Race}}","session":2}""").Code);
    }

    [Fact]
    public void AVideoCoversAtMostTwelveRecordings()
    {
        PitWallVideos store = Store();
        for (int i = 0; i < PitWallVideos.MaxRecordingsPer; i++)
        {
            store.Attach($"2026120{i % 10}-1{i:D2}000", Video);
        }
        Assert.Throws<ArgumentException>(() => store.Attach(Race, Video));
        Assert.Throws<ArgumentException>(() => store.SetAnchor(Point(Race, 2, 1, 1)));
        Assert.Empty(store.Of(Race));
    }

    [Fact]
    public void AVideoKeepsAtMost48SyncPoints()
    {
        PitWallVideos store = Store();
        for (int i = 0; i < PitWallVideos.MaxAnchorsPer; i++)
        {
            store.SetAnchor(Point(Race, i, i, i));
        }
        Assert.Throws<ArgumentException>(() => store.SetAnchor(Point(Race, PitWallVideos.MaxAnchorsPer, 1, 1)));
        store.SetAnchor(Point(Race, 0, 5, 5)); // moving one that's there is fine
        Assert.Equal(PitWallVideos.MaxAnchorsPer, store.Of(Race)[0].Anchors.Count);
    }

    /// <summary>A full file: the least recently used video goes when one more is attached.</summary>
    [Fact]
    public void PastTheVideoCapTheLeastRecentlyUsedGoes()
    {
        DateTime t0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        PitWallVideo[] full = [.. Enumerable.Range(0, PitWallVideos.MaxVideos)
            .Select(i => new PitWallVideo($"v{i:D10}", [Race], [], t0.AddMinutes(i)))];
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new PitWallVideosFile(full), PitWallVideos.Json));
        PitWallVideos store = Store();
        Assert.Equal(PitWallVideos.MaxVideos, store.Counts()[Race]);
        store.Attach(Race, Video);
        PitWallVideo[] now = store.Of(Race);
        Assert.Equal(PitWallVideos.MaxVideos, now.Length);
        Assert.Equal(Video, now[0].Id);
        Assert.DoesNotContain(now, v => v.Id == "v0000000000");
    }

    /// <summary>A hand edit can break anything: what's usable is kept, the rest dropped.</summary>
    [Fact]
    public void AFileIsCleanedAsItsRead()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, $$"""
            { "videos": [
              { "id": "{{Video}}", "recordings": ["{{Race}}", "../x", "{{Race}}"], "usedUtc": "2026-12-30T10:00:00Z",
                "anchors": { "{{Race}}|2": { "yt": 600, "rec": 1060 }, "{{Practice}}|0": { "yt": 1, "rec": 2 }, "{{Race}}|x": { "yt": 1, "rec": 2 },
                             "{{Race}}|1": { "yt": -5, "rec": 2 } } },
              { "id": "not-an-id", "recordings": ["{{Race}}"] },
              { "id": "{{Other}}", "recordings": [] },
              null
            ] }
            """);
        PitWallVideo video = Assert.Single(Store().Of(Race));
        Assert.Equal([Race], video.Recordings);
        Assert.Equal([$"{Race}|2"], video.Anchors.Keys);
        Assert.Single(Store().Counts());
    }

    /// <summary>The settings file's rule (12-08: a save after a fallback wiped his spots): kept aside, never saved over.</summary>
    [Fact]
    public void AnUnreadableFileIsCopiedAsideAndNotLost()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ \"videos\": [ { \"id\": ");
        PitWallVideos store = Store();
        Assert.Empty(store.Counts());
        Assert.Equal("{ \"videos\": [ { \"id\": ", File.ReadAllText(FilePath + ".bad"));
        store.Attach(Race, Video);
        Assert.Single(Store().Of(Race));
        Assert.Equal("{ \"videos\": [ { \"id\": ", File.ReadAllText(FilePath + ".bad"));
    }

    /// <summary>A file Soma can't even open as it starts (held by another program): nothing is saved over it.</summary>
    [Fact]
    public void AFileThatCantBeOpenedIsNeverSavedOver()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{\"videos\":[]}");
        PitWallVideos store;
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store = Store();
        }
        PitWallAnswer answer = PitWallVideoRoutes.Post(store, PitWallVideoRoutes.Attach, $$"""{"key":"{{Race}}","id":"{{Video}}"}""");
        Assert.Equal(500, answer.Code);
        Assert.StartsWith("Not saved", ErrorOf(answer), StringComparison.Ordinal);
        Assert.Equal("{\"videos\":[]}", File.ReadAllText(FilePath));
    }

    /// <summary>A change is kept only once it's on disk: a write that fails leaves the store as it was, and says so.</summary>
    [Fact]
    public void AFailedWriteChangesNothing()
    {
        PitWallVideos store = Store();
        store.Attach(Race, Video);
        Directory.CreateDirectory(FilePath + ".tmp"); // the temp file can't be written: a folder is in its place
        PitWallAnswer answer = PitWallVideoRoutes.Post(store, PitWallVideoRoutes.Attach, $$"""{"key":"{{Race}}","id":"{{Other}}"}""");
        Assert.Equal(500, answer.Code);
        Assert.Equal([Video], store.Of(Race).Select(v => v.Id));
        Directory.Delete(FilePath + ".tmp");
        Assert.Equal([Video], Store().Of(Race).Select(v => v.Id));
    }

    [Theory]
    [InlineData("ZWlNM5QX7qU", true)]
    [InlineData("abc_DEF-123", true)]
    [InlineData("ZWlNM5QX7q", false)]
    [InlineData("ZWlNM5QX7qUU", false)]
    [InlineData("ZWlNM5QX7q/", false)]
    [InlineData("ZWlNM5QX7qé", false)]
    [InlineData(null, false)]
    public void OnlyAYouTubeIdIsAVideo(string? id, bool ok) => Assert.Equal(ok, PitWallVideos.IsId(id));

    /// <summary>The picker marks a recording that has a video: the sessions list says how many.</summary>
    [Fact]
    public void TheSessionsListSaysHowManyVideosARecordingHas()
    {
        string recording = Path.Combine(_dir, Race);
        var source = new PitWallSource(() => [recording], () => [new DebriefSession(Race, 1, 2, "Race", "Motegi · GP", "car", "", false, 20, 1)],
            () => new PitWallRun(null, NameDrivers: false, null), Path.Combine(_dir, "pitwall"));
        using (JsonDocument json = JsonDocument.Parse(source.Sessions(new Dictionary<string, int> { [Race] = 2 }).Body))
        {
            Assert.Equal(2, json.RootElement.GetProperty("recordings")[0].GetProperty("videos").GetInt32());
        }
        using JsonDocument none = JsonDocument.Parse(source.Sessions().Body);
        Assert.Equal(0, none.RootElement.GetProperty("recordings")[0].GetProperty("videos").GetInt32());
    }

    /// <summary>The page cleans Soma's answers with Soma's own caps: a cap changed on one side and not the other drops points or
    /// recordings the page then can't show (the settings panel's ranges have the same check, ThePanelsRangesAreTheServers).</summary>
    [Fact]
    public void ThePagesCapsAreSomas()
    {
        string page = File.ReadAllText(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui", "pitwall.js"));
        Assert.Contains($"recordingsPer: {PitWallVideos.MaxRecordingsPer}, anchorsPer: {PitWallVideos.MaxAnchorsPer},", page, StringComparison.Ordinal);
        Assert.Contains($"const MAX_SECONDS = {PitWallVideos.MaxSeconds / 86_400} * 86400;", page, StringComparison.Ordinal);
    }

    private static string ErrorOf(PitWallAnswer answer)
    {
        using JsonDocument json = JsonDocument.Parse(Encoding.UTF8.GetString(answer.Body));
        return json.RootElement.GetProperty("error").GetString() ?? "";
    }
}
