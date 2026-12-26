using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>
/// Golden transcripts (Chris, 12-08: recorded data drives development). Every file in
/// tests/transcripts is what Soma said over the recording of the same name (raw in recordings/, or archived in
/// OneDrive's "Soma shares", 12-13):
/// replayed and compared line for line, so any change in what Soma says shows up as a diff
/// he approves or rejects. Full recordings are local (gitignored, 100s of MB): one that isn't
/// on this machine is listed in the output, not failed. To accept a change on purpose:
/// set SOMA_GOLDEN=update, run the tests, review the diff in git, commit.
/// </summary>
public class GoldenTranscriptTests(ITestOutputHelper output)
{
    private const int MaxDiffLinesShown = 20;

    private static string TranscriptDir => Path.Combine(Recordings.RepoRoot, "tests", "transcripts");

    [Fact]
    [Trait("Category", "Golden")]
    public void EveryRecordingSaysWhatItSaid()
    {
        bool update = Environment.GetEnvironmentVariable("SOMA_GOLDEN") == "update";
        string[] goldens = Directory.GetFiles(TranscriptDir, "*.txt");
        Assert.NotEmpty(goldens);
        if (update)
        {
            PriorsFile.AddMissing([.. goldens.Select(g => Path.GetFileNameWithoutExtension(g)), .. BackToBack.Select(run => run[^1])]);
        }
        var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
        int checkedCount = 0;
        Dictionary<string, string> recordings = Recordings.Full();
        foreach (string golden in goldens.Where(g => !recordings.ContainsKey(Path.GetFileNameWithoutExtension(g))))
        {
            output.WriteLine($"not on this machine, not checked: {Path.GetFileNameWithoutExtension(golden)}");
        }
        // One recording per core at once (his, 12-20: "start running the tests using all the cores"); each replay is its own.
        Parallel.ForEach(goldens.Where(g => recordings.ContainsKey(Path.GetFileNameWithoutExtension(g))),
            new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, golden =>
            {
                string name = Path.GetFileNameWithoutExtension(golden);
                List<string> now = Transcript.Of(recordings[name], Program.Constants, Recordings.Turns(), Recordings.Ovals(), PriorsFile.For(name));
                Interlocked.Increment(ref checkedCount);
                if (update)
                {
                    File.WriteAllLines(golden, now);
                }
                else if (Diff(File.ReadAllLines(golden), now) is { } diff)
                {
                    failures.Add($"{name}:\n{diff}");
                }
            });
        output.WriteLine($"checked {checkedCount} of {goldens.Length}");
        Assert.True(failures.IsEmpty, string.Join("\n\n", failures));
    }

    /// <summary>Recordings he made one after another without closing Soma, each joining another event (12-20: the
    /// Nashville race, then Lime Rock, where Nashville's laps and burn said "Short 16 laps on fuel" with 12 spare).</summary>
    private static readonly string[][] BackToBack =
    [
        ["20261220-191710", "20261220-201622"],
        ["20261222-182234", "20261222-182728"], // the Ricard pit test 12-22: an AI race restarted, sub-session 0 both times
    ];

    /// <summary>A recording says the same after another event as it says on its own: nothing of one event (laps, burn,
    /// passes, plans) carries into the next. Golden transcripts each start a fresh Soma, so they can't see this.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void NothingCarriesIntoTheNextEvent()
    {
        Dictionary<string, string> recordings = Recordings.Full();
        var failures = new List<string>();
        foreach (string[] run in BackToBack)
        {
            if (run.FirstOrDefault(name => !recordings.ContainsKey(name)) is { } missing)
            {
                output.WriteLine($"not on this machine, not checked: {missing}");
                continue;
            }
            List<string> together = Transcript.OfRun([.. run.Select(name => recordings[name])], Program.Constants, Recordings.Turns(), Recordings.Ovals(), PriorsFile.For(run[^1]));
            Frame start = new RecordingLoader(recordings[run[^1]]).Frames().First();
            List<string> alone = NextEventTests.PastTheHold(start, Transcript.Of(recordings[run[^1]], Program.Constants, Recordings.Turns(), Recordings.Ovals(), PriorsFile.For(run[^1])));
            List<string> after = NextEventTests.AfterTheSwitch(NextEventTests.PastTheHold(start, together), run[^1], alone.Count);
            if (Diff([.. alone], after) is { } diff)
            {
                failures.Add($"{run[^1]} after {string.Join(", ", run[..^1])}:\n{diff}");
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }

    /// <summary>The first differing lines, or null if equal.</summary>
    private static string? Diff(string[] expected, List<string> actual)
    {
        var lines = new List<string>();
        int n = Math.Max(expected.Length, actual.Count);
        for (int i = 0; i < n && lines.Count < MaxDiffLinesShown; i++)
        {
            string? want = i < expected.Length ? expected[i] : null;
            string? got = i < actual.Count ? actual[i] : null;
            if (want != got)
            {
                lines.Add($"  line {i + 1}\n    was: {want ?? "(none)"}\n    now: {got ?? "(none)"}");
            }
        }
        return lines.Count == 0 ? null : string.Join('\n', lines);
    }
}
