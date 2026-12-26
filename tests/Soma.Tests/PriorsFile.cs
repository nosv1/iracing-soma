using System.Text.Json;
using Soma.App;

namespace Soma.Tests;

/// <summary>What races.db knew before each replayed recording (12-25), kept in tests/priors.json: live, the fuel, box, pit and "safe by"
/// calls start from it, and races.db changes with every race. Written with SOMA_GOLDEN=update for recordings not in it yet; take
/// one out to have it worked out again.</summary>
internal static class PriorsFile
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private static readonly string[] Tables = ["recordings", "events", "sessions", "drivers", "laps", "stops", "incidents", "flags", "track_bins", "section_marks", "lap_lines", "tread"];

    /// <summary>One track and car. The pairs are dry, wet.</summary>
    internal sealed record Known(int Track, int Car, double?[] BurnL, double?[] LapS, StopPrior? Stop, PitPrior Pits);

    private static string FilePath => Path.Combine(Recordings.RepoRoot, "tests", "priors.json");

    private static readonly Lazy<SortedDictionary<string, Known>> All = new(Read);

    private static SortedDictionary<string, Known> Read() =>
        File.Exists(FilePath) ? JsonSerializer.Deserialize<SortedDictionary<string, Known>>(File.ReadAllText(FilePath))! : [];

    /// <summary>As races.db had it when this recording began; nothing known for a recording that isn't in the file.</summary>
    public static RacePriors? For(string recording) => All.Value.GetValueOrDefault(recording) is { } k ? Of(k) : null;

    public static RacePriors Of(Known k)
    {
        T? Here<T>(int track, int car, T? value) => track == k.Track && car == k.Car ? value : default;
        return new RacePriors((t, c, wet) => Here(t, c, k.BurnL[wet ? 1 : 0]), (t, c, wet) => Here(t, c, k.LapS[wet ? 1 : 0]),
            (t, c) => Here(t, c, k.Stop), t => t == k.Track ? k.Pits : new PitPrior(null, null, null));
    }

    /// <summary>Adds the recordings the file lacks, newest first: each asks a copy of races.db with that recording and every later one
    /// taken out.</summary>
    public static void AddMissing(IEnumerable<string> recordings)
    {
        if (Recordings.RaceDb() is not { } source)
        {
            return;
        }
        string copy = source + ".priors";
        File.Copy(source, copy, overwrite: true);
        foreach (string name in recordings.Distinct().Where(r => !All.Value.ContainsKey(r)).OrderDescending(StringComparer.Ordinal))
        {
            using (var db = new RaceDb(copy))
            {
                if (db.Rows("SELECT track_id, car_id FROM events WHERE recording = $p0 LIMIT 1", name).FirstOrDefault() is not { } ev)
                {
                    continue;
                }
                foreach (string table in Tables)
                {
                    db.Run($"DELETE FROM {table} WHERE recording >= $p0", name);
                }
                int track = BriefingData.Int(ev[0]) ?? 0, car = BriefingData.Int(ev[1]) ?? 0;
                RacePriors had = RacePriors.From(copy);
                All.Value[name] = new Known(track, car, [had.GreenBurn(track, car, false), had.GreenBurn(track, car, true)],
                    [had.TypicalLap(track, car, false), had.TypicalLap(track, car, true)], had.StopCost(track, car), had.PitPositions(track));
            }
        }
        File.WriteAllText(FilePath, JsonSerializer.Serialize(All.Value, Indented) + "\n");
    }
}
