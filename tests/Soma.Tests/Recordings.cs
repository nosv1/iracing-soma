namespace Soma.Tests;

/// <summary>Test recordings in tests/recordings, replayed through the real handler.</summary>
internal static class Recordings
{
    private const int MaxLevelsUp = 10;

    public static string Root { get; } = FindRoot();

    /// <summary>The repo root (Soma.slnx), two levels above tests/recordings.</summary>
    public static string RepoRoot { get; } = Path.GetFullPath(Path.Combine(Root, "..", ".."));

    public static RecordingLoader Loader(string name) => new(Path.Combine(Root, name));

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
