namespace Soma.Tests;

/// <summary>Test recordings in tests/recordings, replayed through the real handler.</summary>
internal static class Recordings
{
    private const int MaxLevelsUp = 10;

    public static string Root { get; } = FindRoot();

    /// <summary>The repo root (Soma.slnx), two levels above tests/recordings.</summary>
    public static string RepoRoot { get; } = Path.GetFullPath(Path.Combine(Root, "..", ".."));

    /// <summary>Soma's turns per track id, for replays: the track maps are on this PC only, their turns are kept in
    /// tests/turns.json (<see cref="CornersTests.HisTracksPrinted"/> writes it with SOMA_GOLDEN=update).</summary>
    public static Func<int, double[]> Turns()
    {
        Dictionary<int, double[]> all = System.Text.Json.JsonSerializer.Deserialize<Dictionary<int, double[]>>(File.ReadAllText(TurnsFile))
            ?? throw new InvalidOperationException($"{TurnsFile} is empty");
        return id => all.GetValueOrDefault(id) ?? [];
    }

    /// <summary>Each oval's turns and straights by track id, for replays, as <see cref="Turns"/> (tests/oval-places.json, written by
    /// <see cref="PaceCarWatchTests.HisOvalsHaveTheirTurns"/>).</summary>
    public static Dictionary<int, List<OvalPlace>> OvalPlacesById() =>
        (System.Text.Json.JsonSerializer.Deserialize<Dictionary<int, Dictionary<string, double>>>(File.ReadAllText(OvalPlacesFile))
            ?? throw new InvalidOperationException($"{OvalPlacesFile} is empty"))
        .ToDictionary(t => t.Key, t => t.Value.Select(p => new OvalPlace(p.Value, Enum.Parse<OvalSpot>(p.Key))).ToList());

    public static Func<int, IReadOnlyList<OvalPlace>> Ovals()
    {
        Dictionary<int, List<OvalPlace>> all = OvalPlacesById();
        return id => all.GetValueOrDefault(id) ?? [];
    }

    public static string OvalPlacesFile => Path.Combine(RepoRoot, "tests", "oval-places.json");

    public static string TurnsFile => Path.Combine(RepoRoot, "tests", "turns.json");

    public static RecordingLoader Loader(string name) => new(Path.Combine(Root, name));

    private static readonly Lazy<string?> RaceDbCopy = new(CopyRaceDb);

    /// <summary>His races.db (this PC only; SOMA_RACEDB points at another), as a copy made once a run; null when there's
    /// none. Never his own file: opening the database sets up its tables, and a branch's schema landed on his (12-20, a
    /// test run dropped last night's section tables).</summary>
    public static string? RaceDb() => RaceDbCopy.Value;

    private static string? CopyRaceDb()
    {
        string source = Environment.GetEnvironmentVariable("SOMA_RACEDB") is { Length: > 0 } env ? env
            : Path.Combine(RepoRoot, "history", "races.db");
        if (!File.Exists(source))
        {
            return null;
        }
        string copy = Path.Combine(Path.GetTempPath(), "soma-races-test.db"); // one file, replaced each run
        File.Copy(source, copy, overwrite: true);
        return copy;
    }

    /// <summary>Full recordings (this PC only), by name: raw in recordings/ or archived in OneDrive (12-13).</summary>
    public static Dictionary<string, string> Full() =>
        RecordingFiles.Find(Path.Combine(RepoRoot, "recordings"), RecordingFiles.DefaultArchive())
            .ToDictionary(dir => Path.GetFileName(dir), StringComparer.Ordinal);

    public static List<Frame> Frames(string name) => [.. Loader(name).Frames()];

    /// <summary>Every frame through Handler.OnFrame; the session at the end.</summary>
    public static Session Replay(string name, Player? player = null)
    {
        Session? session = null;
        foreach (Frame frame in Loader(name).Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
        }
        return session ?? throw new InvalidOperationException($"{name} has no frames");
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < MaxLevelsUp && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Soma.slnx")))
            {
                return Path.Combine(dir.FullName, "tests", "recordings");
            }
        }
        throw new DirectoryNotFoundException("no Soma.slnx above the test binaries");
    }
}
