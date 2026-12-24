using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>
/// The pit window's score on his finished races, kept in tests/scores like the golden transcripts: a change to the math
/// shows as a diff, better or worse, before anything is said in the car. races.db is on this PC only; without it, or
/// without a race in it, that's listed, not failed. After an intended change: SOMA_GOLDEN=update, read the diff, commit.
/// </summary>
public class PitWindowScoreTests(ITestOutputHelper output)
{
    /// <summary>Fewer stops than this don't score a race.</summary>
    private const int MinStops = 10;

    private static string ScoreFile => Path.Combine(Recordings.RepoRoot, "tests", "scores", "pit-window.txt");

    [Fact]
    [Trait("Category", "Golden")]
    public void ThePitWindowScoresWhatItScored()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("no races.db on this machine, not scored");
            return;
        }
        bool update = Environment.GetEnvironmentVariable("SOMA_GOLDEN") == "update";
        string[] was = File.Exists(ScoreFile) ? File.ReadAllLines(ScoreFile) : [];
        // Only the races already in the file, so a new race doesn't fail it; an update takes them all in.
        HashSet<string> known = [.. was.Where(l => l.StartsWith("== 2", StringComparison.Ordinal)).Select(l => l.Split(' ')[1])];
        List<string> now = Score(PitWindowRaces.Read(path), name => update || known.Contains(name));
        now.ForEach(output.WriteLine);
        if (update)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScoreFile)!);
            File.WriteAllLines(ScoreFile, now);
            return;
        }
        Assert.Equal(was, now);
    }

    private static List<string> Score(List<ScoredSession> sessions, Func<string, bool> wanted)
    {
        var window = new PaceWindow();
        var all = new List<MarkedStop>();
        var lines = new List<string>();
        foreach (ScoredSession race in sessions.Where(s => s.Race && wanted(s.Recording) && s.Cars.Any(c => c.CarIdx == s.MyCarIdx)))
        {
            List<ScoredSession> before = [.. sessions.Where(s => s.Track == race.Track
                && (string.CompareOrdinal(s.Recording, race.Recording) < 0 || (s.Recording == race.Recording && s.SessionNum < race.SessionNum)))];
            (List<MarkedStop> marked, int skipped) = PitWindowScore.Mark(race, before, window);
            if (marked.Count < MinStops)
            {
                continue;
            }
            all.AddRange(marked);
            lines.AddRange(["", $"== {race.Recording} {race.Track}: {marked.Count} stops, {skipped} not scored", .. PitWindowScore.Report(marked), "  his:"]);
            lines.AddRange(marked.Where(m => m.CarIdx == race.MyCarIdx).Select(PitWindowScore.Line));
        }
        return ["Pit window score: see PitWindowScoreTests. Gaps in seconds, + behind him; [what was there].", "", $"== all: {all.Count} stops", .. PitWindowScore.Report(all), .. lines];
    }
}
