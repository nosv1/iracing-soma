using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace Soma.App;

/// <summary>An answer for the page: the status, the body, and whether the body is gzipped JSON.</summary>
internal sealed record PitWallAnswer(int Code, byte[] Body, bool Gzipped = false)
{
    public static PitWallAnswer Of(int code, object body) => new(code, JsonSerializer.SerializeToUtf8Bytes(body, PitWallTimeline.Json));
}

/// <summary>
/// The pit wall's sessions and timelines (his design, 12-30). A timeline takes tens of seconds to build: the first request
/// starts it on a background thread at the lowest priority (one at a time, so his race keeps the CPU), and the page polls.
/// The last <see cref="Kept"/> are kept in memory, each gzipped, and every one on disk under history/pitwall, keyed by
/// recording, session and <see cref="PitWallTimeline.Version"/>. Nothing here blocks the web server's thread for long: a
/// cached file is read whole (a few MB), the rest is a lookup.
/// </summary>
/// <param name="recordings">Every recording folder (raw and archived).</param>
/// <param name="sessions">The sessions he drove, newest first (races.db, the Debrief's list).</param>
/// <param name="run">How a build replays: his settings now, his priors.</param>
/// <param name="cacheDir">history/pitwall.</param>
internal sealed class PitWallSource(Func<List<string>> recordings, Func<List<DebriefSession>> sessions, Func<PitWallRun> run, string cacheDir)
{
    /// <summary>Rule 3: timelines in memory, builds waiting or running, files on disk, recordings listed.</summary>
    public const int Kept = 3, MaxBuilds = 4, MaxFiles = 60, MaxRecordings = 200;

    /// <summary>Rule 3: a cached file bigger than this isn't read.</summary>
    private const long MaxFileBytes = 256L * 1024 * 1024;

    /// <summary>A build waiting or under way: how far it is, or why it failed.</summary>
    private sealed class Build
    {
        public double DoneS { get; set; }
        public double? OfS { get; set; }
        public PitWallAnswer? Failed { get; set; }
    }

    private readonly Lock _lock = new();
    private readonly List<(string Id, byte[] Gzip)> _kept = [];
    private readonly Dictionary<string, Build> _builds = [];
    /// <summary>Held for a whole build: one at a time.</summary>
    private readonly Lock _oneAtATime = new();

    /// <summary>The recordings with a session he drove, newest first, each with its sessions in order and how many videos it has
    /// (<see cref="PitWallVideos.Counts"/>; none given, none).</summary>
    public PitWallAnswer Sessions(IReadOnlyDictionary<string, int>? videos = null)
    {
        Dictionary<string, string> found = ByName(recordings());
        var list = sessions().Where(s => found.ContainsKey(s.Recording)).GroupBy(s => s.Recording).Take(MaxRecordings)
            .Select(g => new
            {
                key = g.Key,
                label = $"{TrackOf(g.First().Track)}, {WhenOf(g.Key)}",
                videos = videos?.GetValueOrDefault(g.Key) ?? 0,
                sessions = g.GroupBy(s => s.SessionNum).Select(n => n.First()).OrderBy(s => s.SessionNum)
                    .Select(s => new { num = s.SessionNum, type = s.Type, label = s.Type }).ToArray(),
            }).ToArray();
        return PitWallAnswer.Of(200, new { recordings = list });
    }

    /// <summary>The timeline, 202 while it builds (the first ask starts it), 404 for a session that isn't there, 500 if the
    /// build failed (said once; the next ask builds again).</summary>
    public PitWallAnswer Get(string? key, string? session)
    {
        if (!IsKey(key) || !int.TryParse(session, NumberStyles.None, CultureInfo.InvariantCulture, out int num))
        {
            return PitWallAnswer.Of(404, new { error = "no such recording or session" });
        }
        string id = $"{key}-s{num}-v{PitWallTimeline.Version}";
        if (Cached(id) is { } gzip)
        {
            return new PitWallAnswer(200, gzip, Gzipped: true);
        }
        lock (_lock)
        {
            if (_builds.TryGetValue(id, out Build? build))
            {
                if (build.Failed is { } failed)
                {
                    _builds.Remove(id);
                    return failed;
                }
                return Building(build);
            }
        }
        return Start(key!, num, id);
    }

    private PitWallAnswer Building(Build build)
    {
        lock (_lock)
        {
            return PitWallAnswer.Of(202, new { building = true, doneS = Math.Round(build.DoneS), ofS = build.OfS });
        }
    }

    private void Progress(Build build, PitWallSpan span)
    {
        lock (_lock)
        {
            (build.OfS, build.DoneS) = (span.LengthS, span.ReadS);
        }
    }

    /// <summary>A new build, when the session is one he drove and fewer than <see cref="MaxBuilds"/> are waiting.</summary>
    private PitWallAnswer Start(string key, int num, string id)
    {
        if (!sessions().Any(s => s.Recording == key && s.SessionNum == num) || ByName(recordings()).GetValueOrDefault(key) is not { } dir)
        {
            return PitWallAnswer.Of(404, new { error = $"no session {num} in recording {key}" });
        }
        var build = new Build();
        lock (_lock)
        {
            if (_builds.TryGetValue(id, out Build? already))
            {
                return Building(already);
            }
            foreach (string failed in _builds.Where(b => b.Value.Failed is not null).Select(b => b.Key).ToList())
            {
                _builds.Remove(failed); // a failure no page came back for
            }
            if (_builds.Count >= MaxBuilds)
            {
                return PitWallAnswer.Of(503, new { error = $"{MaxBuilds} timelines are building already" });
            }
            _builds[id] = build;
        }
        var ask = new PitWallAsk(key, dir, num);
        var thread = new Thread(() => Run(id, ask, build)) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "pit wall" };
        thread.Start();
        return Building(build);
    }

    /// <summary>On the build's thread: one at a time; kept in memory and on disk, or the failure kept for the page.</summary>
    private void Run(string id, PitWallAsk ask, Build build)
    {
        Log.ThreadTag = $"pit wall replay {id}"; // its pipeline's lines aren't the live run's
        lock (_oneAtATime)
        {
            Replay(id, ask, build);
        }
    }

    private void Replay(string id, PitWallAsk ask, Build build)
    {
        try
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            PitWallDoc doc = PitWallTimeline.Build(ask, run(), span => Progress(build, span));
            byte[] gzip = PitWallTimeline.Gzip(doc);
            Log.Info($"pit wall: {id} built in {timer.Elapsed.TotalSeconds:F0} s, {doc.Frames.Count} s, {doc.Calls.Count} calls, {gzip.Length / 1024} KB");
            Keep(id, gzip);
            Save(id, gzip);
            lock (_lock)
            {
                _builds.Remove(id);
            }
        }
        catch (KeyNotFoundException e)
        {
            Fail(build, PitWallAnswer.Of(404, new { error = e.Message }));
        }
        catch (Exception e) when (e is IOException or CorruptRecordingException or InvalidDataException or InvalidOperationException
            or ArgumentException or UnauthorizedAccessException or JsonException or Microsoft.Data.Sqlite.SqliteException)
        {
            Log.Error($"pit wall: {id} not built", e);
            Fail(build, PitWallAnswer.Of(500, new { error = e.Message }));
        }
    }

    private void Fail(Build build, PitWallAnswer answer)
    {
        lock (_lock)
        {
            build.Failed = answer;
        }
    }

    private byte[]? Cached(string id)
    {
        lock (_lock)
        {
            if (_kept.FindIndex(k => k.Id == id) is >= 0 and var at)
            {
                return _kept[at].Gzip;
            }
        }
        string path = PathOf(id);
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > MaxFileBytes)
            {
                return null;
            }
            byte[] gzip = File.ReadAllBytes(path);
            Keep(id, gzip);
            return gzip;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"pit wall: {path} not read, building it again", e);
            return null;
        }
    }

    private void Keep(string id, byte[] gzip)
    {
        lock (_lock)
        {
            _kept.RemoveAll(k => k.Id == id);
            if (_kept.Count >= Kept)
            {
                _kept.RemoveAt(0);
            }
            _kept.Add((id, gzip));
        }
    }

    /// <summary>On disk, the oldest files past <see cref="MaxFiles"/> deleted. A failure is logged: it's built again next time.</summary>
    private void Save(string id, byte[] gzip)
    {
        try
        {
            Directory.CreateDirectory(cacheDir);
            string path = PathOf(id), temp = path + ".tmp";
            File.WriteAllBytes(temp, gzip);
            File.Move(temp, path, overwrite: true);
            foreach (FileInfo old in new DirectoryInfo(cacheDir).GetFiles("*.json.gz").OrderByDescending(f => f.LastWriteTimeUtc).Skip(MaxFiles))
            {
                old.Delete();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"pit wall: {id} not saved", e);
        }
    }

    private string PathOf(string id) => Path.Combine(cacheDir, id + ".json.gz");

    /// <summary>A recording's name as the recorder makes it, 20261229-190919: nothing else reaches the disk.</summary>
    internal static bool IsKey(string? key) =>
        key is { Length: 15 } k && k[8] == '-' && k.Remove(8, 1).All(char.IsAsciiDigit);

    private static Dictionary<string, string> ByName(List<string> dirs)
    {
        var byName = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string dir in dirs)
        {
            byName.TryAdd(Path.GetFileName(dir), dir);
        }
        return byName;
    }

    /// <summary>"Mobility Resort Motegi" of "Mobility Resort Motegi · Grand Prix".</summary>
    private static string TrackOf(string track) => track.Split(" · ")[0];

    /// <summary>"12-29 19:09" of 20261229-190919.</summary>
    private static string WhenOf(string key) => $"{key[4..6]}-{key[6..8]} {key[9..11]}:{key[11..13]}";

    /// <summary>The gzipped body for a client that can't take gzip (every browser can). Rule 3: capped.</summary>
    public static byte[] Unzipped(byte[] gzip)
    {
        ArgumentNullException.ThrowIfNull(gzip);
        using var zip = new GZipStream(new MemoryStream(gzip), CompressionMode.Decompress);
        using var plain = new MemoryStream();
        byte[] buffer = new byte[81920];
        for (int read = zip.Read(buffer); read > 0; read = zip.Read(buffer))
        {
            if (plain.Length + read > MaxFileBytes * 8)
            {
                throw new InvalidDataException("pit wall timeline too big to unzip");
            }
            plain.Write(buffer, 0, read);
        }
        return plain.ToArray();
    }
}
