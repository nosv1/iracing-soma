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
