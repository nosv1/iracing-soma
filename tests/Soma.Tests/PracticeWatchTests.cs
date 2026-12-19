using System.Text.Json;
using Soma.App;

namespace Soma.Tests;

/// <summary>Live practice (his ask, 12-11): a recording read while it's written, and what's said when a briefing line
/// turns Known.</summary>
public class PracticeWatchTests
{
    [Fact]
    public void SaysWhatTurnedKnownAndWhatsNext()
    {
        Assert.Equal("Fuel and lap pace known. Next: a lap through pit lane at the limit, no stop.",
            new PracticeProgressFact(["Fuel", "Lap pace"], "a lap through pit lane at the limit, no stop").ToSpeech());
        Assert.Equal("Pit lane, fill rate and box in and out known. That's everything practice can get.",
            new PracticeProgressFact(["Pit lane", "Fill rate", "Box in and out"], null).ToSpeech());
        Assert.Equal("Fuel known. Next: 5 clean green laps.", new PracticeProgressFact(["Fuel"], "5 clean green laps").ToSpeech());
    }

    /// <summary>Fuel was Known; Lap pace turns Known, Pit lane is still Thin. Next is the pit test, the first to-do that
    /// driving gets (spots are set on the page, so they're never said).</summary>
    [Fact]
    public void OnlyWhatTurnedKnownIsSaid()
    {
        BriefingReport report = Report(
            [new("Fuel", "Known", "", ""), new("Lap pace", "Known", "", ""), new("Pit lane", "Thin", "", "")],
            [new("Spots", "", "", ""), new("Pit test", "", "", "")]);

        PracticeProgressFact fact = PracticeWatch.Progress(new HashSet<string> { "Fuel" }, report)!;

        Assert.Equal(["Lap pace"], fact.Known);
        Assert.Equal("a lap through pit lane at the limit, no stop", fact.Next);
        Assert.Null(PracticeWatch.Progress(new HashSet<string> { "Fuel", "Lap pace" }, report));
        Assert.Null(PracticeWatch.Progress(new HashSet<string>(), report with { Todo = [new("Spots", "", "", "")] })!.Next);
    }

    /// <summary>The recorder flushes in chunks, so a recording being written ends in a half line: read live, the frames
    /// before it are used; read as finished, it's corrupt.</summary>
    [Fact]
    public void ARecordingStillBeingWrittenIsRead()
    {
        string source = Path.Combine(Recordings.RepoRoot, "tests", "recordings", "laps");
        string dir = Path.Combine(Path.GetTempPath(), "soma-live-" + Guid.NewGuid().ToString("N"));
        try
        {
            CopyRecording(source, dir);
            string frames = Path.Combine(dir, "frames.txt");
            using (var stream = new FileStream(frames, FileMode.Open, FileAccess.Write))
            {
                stream.SetLength(stream.Length - 200); // mid-line: the last frame is cut short
            }

            Assert.NotNull(RaceLogBuilder.FromRecording(dir, live: true));
            Assert.ThrowsAny<JsonException>(() => RaceLogBuilder.FromRecording(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>Practice: always. A race: once it reaches cool-down, once per sub-session. Qualifying: never.</summary>
    [Fact]
    public void WhenARecordingIsReadLive()
    {
        Assert.True(PracticeWatch.ShouldRead(SessionType.Practice, SessionState.Racing, 7, 0));
        Assert.False(PracticeWatch.ShouldRead(SessionType.Race, SessionState.Racing, 7, 0));
        Assert.False(PracticeWatch.ShouldRead(SessionType.Race, SessionState.Checkered, 7, 0));
        Assert.True(PracticeWatch.ShouldRead(SessionType.Race, SessionState.CoolDown, 7, 0));
        Assert.False(PracticeWatch.ShouldRead(SessionType.Race, SessionState.CoolDown, 7, 7));
        Assert.False(PracticeWatch.ShouldRead(SessionType.LoneQualify, SessionState.CoolDown, 7, 0));
    }

    /// <summary>The briefing tab's countdown (12-12): shown while a tick would read, from 30 s down.</summary>
    [Fact]
    public void CountdownShowsWhilePracticeIsRead()
    {
        var combo = new LiveCombo(1, "Langley", 2, "Street Stock", 50, "oval", new RaceLength(null, null), new RaceLength(null, null));
        SessionType type = SessionType.Practice;
        string? recording = "recordings/20261212-120000";
        var watch = new PracticeWatch("unused.db", new BriefingSource("unused.db"), new PracticeWatchInputs(
            () => recording, () => combo, () => (type, SessionState.Racing, 7), () => new SomaSettings(), _ => { }));
        Assert.True(watch.WillRead());
        Assert.InRange(watch.NextReadInS, 29, 30);
        type = SessionType.Race;
        Assert.False(watch.WillRead()); // racing: no reads, no countdown
        type = SessionType.Practice;
        recording = null;
        Assert.False(watch.WillRead()); // not recording yet
    }

    /// <summary>His race, 12-11: Soma restarted 10 s after the race's last frame, and races.db skipped it as maybe still
    /// being written. Written just now: skipped without the finished mark, read with it.</summary>
    [Fact]
    public void AFinishedRecordingIsReadAtOnce()
    {
        string root = Path.Combine(Path.GetTempPath(), "soma-finished-" + Guid.NewGuid().ToString("N"));
        string recording = Path.Combine(root, "recordings", "20261211-220652");
        try
        {
            CopyRecording(Path.Combine(Recordings.RepoRoot, "tests", "recordings", "laps"), recording);
            File.SetLastWriteTimeUtc(Path.Combine(recording, "frames.txt"), DateTime.UtcNow);
            using var db = new RaceDb(Path.Combine(root, "races.db"));

            Assert.Equal(0, db.ImportAll(RecordingFiles.Find(Path.Combine(root, "recordings"), null)));
            File.WriteAllText(Path.Combine(recording, Recorder.FinishedFile), "");
            int before = RaceDb.Changes.Count;
            Assert.Equal(1, db.ImportAll(RecordingFiles.Find(Path.Combine(root, "recordings"), null)));
            Assert.True(db.Has("20261211-220652"));
            Assert.True(RaceDb.Changes.Count > before, "the briefing tab redraws on a write"); // other tests write too: more, not exactly 1
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); // the file stays open in the pool otherwise
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>His ask, 12-19: no timed reads in qualifying or a race, but the page's Refresh reads the session he's in
    /// on demand, in any session. Mid-race: the timer leaves it, Refresh reads it, a second Refresh finds nothing new.</summary>
    [Fact]
    public void RefreshReadsTheLiveRecordingInARace()
    {
        string root = Path.Combine(Path.GetTempPath(), "soma-refresh-" + Guid.NewGuid().ToString("N"));
        string recording = Path.Combine(root, "recordings", "20261219-170000");
        try
        {
            CopyRecording(Path.Combine(Recordings.RepoRoot, "tests", "recordings", "laps"), recording);
            string db = Path.Combine(root, "races.db");
            var combo = new LiveCombo(1, "Langley", 2, "Street Stock", 50, "oval", new RaceLength(null, null), new RaceLength(null, null));
            string? afterRead = null;
            var watch = new PracticeWatch(db, new BriefingSource(db), new PracticeWatchInputs(
                () => recording, () => combo, () => (SessionType.Race, SessionState.Racing, 7), () => new SomaSettings(), _ => { }))
            {
                OnRead = folder => afterRead = folder,
            };

            watch.Tick();
            Assert.Null(watch.LastReadUtc); // racing: the timer doesn't read
            Assert.Equal(LiveRead.Read, watch.ReadNow());
            Assert.NotNull(watch.LastReadUtc);
            Assert.Equal(recording, afterRead); // the track map is traced from it
            using (var read = new RaceDb(db))
            {
                Assert.False(read.Has("20261219-170000")); // read live: read again once finished
                Assert.NotEmpty(read.Rows("SELECT track_id FROM events WHERE recording = '20261219-170000'"));
            }
            Assert.Equal(LiveRead.NothingNew, watch.ReadNow());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Refresh with nothing loaded (no recording, or no track and car yet) says so instead of reading.</summary>
    [Fact]
    public void RefreshWithoutASessionSaysSo()
    {
        var watch = new PracticeWatch("unused.db", new BriefingSource("unused.db"), new PracticeWatchInputs(
            () => null, () => null, () => (SessionType.Practice, SessionState.Racing, 7), () => new SomaSettings(), _ => { }));
        Assert.Equal(LiveRead.NoSession, watch.ReadNow());
        Assert.Null(watch.LastReadUtc);
    }

    private static BriefingReport Report(List<BriefingRow> rows, List<BriefingRow> todo) => new("", [], [], rows, todo, null, null);

    private static void CopyRecording(string from, string to)
    {
        Directory.CreateDirectory(Path.Combine(to, "yaml_history"));
        File.Copy(Path.Combine(from, "frames.txt"), Path.Combine(to, "frames.txt"));
        foreach (string file in Directory.GetFiles(Path.Combine(from, "yaml_history")).Take(1000))
        {
            File.Copy(file, Path.Combine(to, "yaml_history", Path.GetFileName(file)));
        }
    }
}
