using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Soma.App;

/// <summary>One session of a recorded event. Null: iRacing or the race database didn't say.</summary>
internal sealed record ManifestSession(
    long Num, string? Type, long? LapsComplete, double? BestLapS, long? StartPosition, long? FinishPosition,
    long? FinishClassPosition, long? ClassSize, long? Incidents, string? ReasonOut);

/// <summary>One iRacing event in a recording (a recording can hold two: practice, then the race).</summary>
internal sealed record ManifestEvent(
    long SubsessionId, long? SeriesId, long? TrackId, string? Track, string? TrackConfig, string? Car,
    IReadOnlyList<ManifestSession> Sessions);

/// <summary>One recording folder. <see cref="Path"/> is from the archive's root, with forward slashes; no
/// <see cref="Events"/>: the race database hasn't read it.</summary>
internal sealed record ManifestRecording(
    string Path, string StartedLocal, long FramesBytes, long YamlBytes, bool HasLog, IReadOnlyList<ManifestEvent> Events);

/// <summary>The file: newest recording first.</summary>
internal sealed record ManifestFile(int Version, int Count, IReadOnlyList<ManifestRecording> Recordings);

/// <summary>
/// manifest.json at the archive's root (his, 12-16: "soma recordings on OneDrive need a manifest"): what each recording
/// is, without opening it. The folders say which recordings exist; races.db says what's in them.
/// </summary>
internal static class ArchiveManifest
{
    public const string FileName = "manifest.json";
    /// <summary>Goes up when a field changes meaning or goes away, for whoever reads the file.</summary>
    public const int Version = 1;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // a file, never put in a page: "Nürburgring" stays readable
    };

    /// <summary>Rewrites the manifest from the folders there now. Returns how many recordings it lists, or -1 when
    /// the file already said the same (left alone, so OneDrive has nothing to sync).</summary>
    public static int Write(string archiveDir, RaceDb db)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archiveDir);
        ArgumentNullException.ThrowIfNull(db);
        Dictionary<string, List<ManifestEvent>> events = Events(db);
        List<ManifestRecording> recordings =
            [.. RecordingFiles.Find(null, archiveDir).AsEnumerable().Reverse().Select(dir => Entry(archiveDir, dir, events))];
        string text = JsonSerializer.Serialize(new ManifestFile(Version, recordings.Count, recordings), Json);
        string path = Path.Combine(archiveDir, FileName);
        if (recordings.Count == 0 || (File.Exists(path) && File.ReadAllText(path) == text))
        {
            return -1;
        }
        string temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true); // whole or not at all, for whoever is reading it
        return recordings.Count;
    }

    private static ManifestRecording Entry(string archiveDir, string dir, Dictionary<string, List<ManifestEvent>> events)
    {
        string name = Path.GetFileName(dir);
        var yaml = new FileInfo(Path.Combine(dir, RecordingFiles.YamlTarGz));
        return new ManifestRecording(
            Path.GetRelativePath(archiveDir, dir).Replace('\\', '/'),
            StartedLocal(name),
            new FileInfo(Path.Combine(dir, RecordingFiles.FramesGz)).Length,
            yaml.Exists ? yaml.Length : 0,
            File.Exists(Path.Combine(dir, "soma.log")),
            events.TryGetValue(name, out List<ManifestEvent>? found) ? found : []);
    }

    /// <summary>"20261215-193922" -> "2026-12-15T19:39:22" (the PC's clock); "" when the folder isn't named by time.</summary>
    private static string StartedLocal(string name) =>
        DateTime.TryParseExact(name, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime at)
            ? at.ToString("s", CultureInfo.InvariantCulture)
            : "";

    /// <summary>Every event in the race database with its sessions, by recording name.</summary>
    private static Dictionary<string, List<ManifestEvent>> Events(RaceDb db)
    {
        ILookup<(string, long), ManifestSession> sessions = db.Rows(
            "SELECT recording, subsession_id, session_num, type, laps_complete, best_lap_s, start_position, finish_position, "
            + "finish_class_position, field_size, incidents, reason_out FROM sessions ORDER BY recording, subsession_id, session_num")
            .ToLookup(r => (Text(r[0]) ?? "", Whole(r[1]) ?? 0), r => new ManifestSession(
                Whole(r[2]) ?? 0, Text(r[3]), Whole(r[4]), Seconds(r[5]), Whole(r[6]), Whole(r[7]), Whole(r[8]), Whole(r[9]),
                Whole(r[10]), Text(r[11])));
        var events = new Dictionary<string, List<ManifestEvent>>(StringComparer.Ordinal); // as many as RaceDb.MaxRows at most
        foreach (object?[] r in db.Rows(
            "SELECT recording, subsession_id, series_id, track_id, track, track_config, car FROM events ORDER BY recording, started_utc"))
        {
            string recording = Text(r[0]) ?? "";
            long subsession = Whole(r[1]) ?? 0;
            if (!events.TryGetValue(recording, out List<ManifestEvent>? list))
            {
                events[recording] = list = [];
            }
            list.Add(new ManifestEvent(
                subsession, Whole(r[2]), Whole(r[3]), Text(r[4]), Text(r[5]), Text(r[6]), [.. sessions[(recording, subsession)]]));
        }
        return events;
    }

    private static string? Text(object? value) => value as string;

    private static long? Whole(object? value) => value is long n ? n : null;

    /// <summary>To the thousandth, as iRacing shows a lap.</summary>
    private static double? Seconds(object? value) => value is double s ? Math.Round(s, 3) : null;
}
