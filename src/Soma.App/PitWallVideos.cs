using System.Globalization;
using System.Text.Json;

namespace Soma.App;

/// <summary>One sync point of a video: its time and the session's time at the same moment, in seconds.</summary>
internal sealed record PitWallAnchor(double Yt, double Rec);

/// <summary>A YouTube video of his races: the recordings it covers (a stream can hold practice from one and the race from
/// another), its sync points by "recording|session", and when it was last attached or synced (a recording with several shows
/// the latest first).</summary>
internal sealed record PitWallVideo(string Id, string[] Recordings, Dictionary<string, PitWallAnchor> Anchors, DateTime UsedUtc);

/// <summary>history/videos.json as it's written.</summary>
internal sealed record PitWallVideosFile(PitWallVideo?[]? Videos);

/// <summary>
/// The pit wall's videos, saved in Soma (his, 12-30: "As soon as I paste that link into a recording, that needs to be saved ...
/// this link can be for multiple sessions"). A small JSON file of its own, history/videos.json, not races.db: a builder bump
/// there re-reads every recording, and this is his, not derived. Written whole (<see cref="WholeFile"/>); a change is kept only
/// once it's on disk. A file that can't be read is copied aside (.bad) and logged, never saved over.
/// </summary>
internal sealed class PitWallVideos
{
    /// <summary>Rule 3: videos kept (the least recently used dropped first), recordings a video covers, sync points a video
    /// has, the highest session number iRacing gives.</summary>
    public const int MaxVideos = 2000, MaxRecordingsPer = 12, MaxAnchorsPer = 48, MaxSession = 63;

    /// <summary>A time in seconds past this isn't a sync point (a week).</summary>
    public const double MaxSeconds = 7 * 86_400;

    /// <summary>Rule 3: a file bigger than this isn't read (2000 videos of 48 points is well under a megabyte).</summary>
    private const long MaxFileBytes = 16L * 1024 * 1024;

    /// <summary>The pit wall's one JSON shape, camelCase, for the file and the page alike.</summary>
    public static JsonSerializerOptions Json => PitWallTimeline.Json;

    private readonly string _path;
    private readonly Lock _lock = new();
    private List<PitWallVideo> _videos;

    /// <summary>Why nothing may be saved: the file is there but couldn't be read or kept aside, so a save would lose it.</summary>
    private readonly string? _locked;

    public PitWallVideos(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        (_videos, _locked) = Load(path);
    }

    /// <summary>The videos covering a recording, the most recently used first.</summary>
    public PitWallVideo[] Of(string? key)
    {
        CheckKey(key);
        lock (_lock)
        {
            return [.. _videos.Where(v => v.Recordings.Contains(key)).OrderByDescending(v => v.UsedUtc).Take(MaxVideos)];
        }
    }

    /// <summary>How many videos each recording has, for the picker's mark.</summary>
    public Dictionary<string, int> Counts()
    {
        lock (_lock)
        {
            return _videos.SelectMany(v => v.Recordings).GroupBy(k => k, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        }
    }

    /// <summary>Attaches a video to a recording (again is fine: it becomes the recording's latest).</summary>
    public PitWallVideo Attach(string? key, string? id)
    {
        CheckKey(key);
        CheckId(id);
        lock (_lock)
        {
            PitWallVideo? old = Find(id!);
            return Saved(old, new PitWallVideo(id!, Covering(old, key!), old?.Anchors ?? [], DateTime.UtcNow));
        }
    }

    /// <summary>Takes a video off a recording, with its sync points there. Off its last recording, it's gone: the answer is the
    /// video with no recordings.</summary>
    public PitWallVideo Detach(string? key, string? id)
    {
        CheckKey(key);
        CheckId(id);
        lock (_lock)
        {
            PitWallVideo old = Find(id!) ?? throw new KeyNotFoundException("Soma has no such video.");
            string prefix = key + "|";
            var video = old with
            {
                Recordings = [.. old.Recordings.Where(k => k != key)],
                Anchors = old.Anchors.Where(a => !a.Key.StartsWith(prefix, StringComparison.Ordinal)).ToDictionary(),
            };
            Commit(old, video.Recordings.Length == 0 ? null : video);
            return video;
        }
    }

    /// <summary>Sets one session's sync point (the video is attached to its recording if it wasn't), or clears it with both
    /// times null.</summary>
    public PitWallVideo SetAnchor(PitWallAnchorAsk ask)
    {
        ArgumentNullException.ThrowIfNull(ask);
        CheckId(ask.Id);
        CheckKey(ask.Key);
        if (ask.Session is not (>= 0 and <= MaxSession))
        {
            throw new ArgumentException($"The session is a number from 0 to {MaxSession}.");
        }
        PitWallAnchor? anchor = AnchorOf(ask.Yt, ask.Rec);
        string at = $"{ask.Key}|{ask.Session}";
        lock (_lock)
        {
            PitWallVideo? old = Find(ask.Id!);
            if (anchor is null)
            {
                PitWallVideo had = old ?? throw new KeyNotFoundException("Soma has no such video.");
                return Saved(had, had with { Anchors = had.Anchors.Where(a => a.Key != at).ToDictionary(), UsedUtc = DateTime.UtcNow });
            }
            Dictionary<string, PitWallAnchor> anchors = new(old?.Anchors ?? []) { [at] = anchor };
            if (anchors.Count > MaxAnchorsPer)
            {
                throw new ArgumentException($"A video keeps at most {MaxAnchorsPer} sync points: unlink one first.");
            }
            return Saved(old, new PitWallVideo(ask.Id!, Covering(old, ask.Key!), anchors, DateTime.UtcNow));
        }
    }

    private PitWallVideo Saved(PitWallVideo? old, PitWallVideo video)
    {
        Commit(old, video);
        return video;
    }

    /// <summary>A sync point from the page's two times: both or neither (cleared).</summary>
    private static PitWallAnchor? AnchorOf(double? yt, double? rec)
    {
        if (yt is null && rec is null)
        {
            return null;
        }
        if (yt is not { } y || rec is not { } r)
        {
            throw new ArgumentException("A sync point needs both times (yt and rec), or neither to clear it.");
        }
        if (!double.IsFinite(y) || y < 0 || y > MaxSeconds || !double.IsFinite(r) || Math.Abs(r) > MaxSeconds)
        {
            throw new ArgumentException("A sync point's times are seconds: the video's from 0, both within a week.");
        }
        return new PitWallAnchor(y, r);
    }

    /// <summary>The recordings a video covers with this one added; refused past <see cref="MaxRecordingsPer"/>.</summary>
    private static string[] Covering(PitWallVideo? old, string key)
    {
        string[] recordings = old?.Recordings ?? [];
        if (recordings.Contains(key))
        {
            return recordings;
        }
        if (recordings.Length >= MaxRecordingsPer)
        {
            throw new ArgumentException($"A video covers at most {MaxRecordingsPer} recordings: remove it from one first.");
        }
        return [.. recordings, key];
    }

    private PitWallVideo? Find(string id) => _videos.Find(v => v.Id == id);

    /// <summary>The list with old swapped for next (null: removed), past <see cref="MaxVideos"/> the least recently used
    /// dropped, written to disk; only then kept. The caller has the lock.</summary>
    private void Commit(PitWallVideo? old, PitWallVideo? next)
    {
        if (_locked is not null)
        {
            throw new IOException(_locked);
        }
        List<PitWallVideo> list = [.. _videos.Where(v => v != old)];
        if (next is not null)
        {
            list.Add(next);
        }
        list = [.. list.OrderByDescending(v => v.UsedUtc).Take(MaxVideos).OrderBy(v => v.UsedUtc)];
        if (Path.GetDirectoryName(_path) is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
        }
        WholeFile.Write(_path, JsonSerializer.Serialize(new PitWallVideosFile([.. list]), Json));
        _videos = list;
    }

    /// <summary>The saved videos, cleaned; none when there's no file. One that can't be parsed is copied to .bad and logged;
    /// one that can't even be read (or copied) locks the store, so nothing saves over it.</summary>
    private static (List<PitWallVideo> Videos, string? Locked) Load(string path)
    {
        if (!File.Exists(path))
        {
            return ([], null);
        }
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes)
            {
                throw new InvalidDataException($"over {MaxFileBytes / 1024 / 1024} MB");
            }
            PitWallVideosFile? file = JsonSerializer.Deserialize<PitWallVideosFile>(File.ReadAllText(path), Json);
            return (Cleaned(file?.Videos ?? []), null);
        }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            return KeptAside(path, e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"pit wall videos: {path} not read; nothing will be saved over it until Soma restarts", e);
            return ([], $"Soma couldn't read {path} when it started, so it saves nothing over it: restart Soma.");
        }
    }

    private static (List<PitWallVideo>, string?) KeptAside(string path, Exception why)
    {
        try
        {
            File.Copy(path, path + ".bad", overwrite: true);
            Log.Error($"pit wall videos: {path} unreadable, starting with none (kept as {path}.bad)", why);
            return ([], null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"pit wall videos: {path} unreadable and not copied aside; nothing will be saved over it", e);
            return ([], $"Soma couldn't read {path} or keep a copy, so it saves nothing over it: fix or move the file, then restart Soma.");
        }
    }

    /// <summary>What a file holds that this Soma can use: good ids and keys, one entry a video, sync points only for recordings
    /// it covers, every cap applied (a hand edit can break any of them).</summary>
    internal static List<PitWallVideo> Cleaned(IEnumerable<PitWallVideo?> videos)
    {
        ArgumentNullException.ThrowIfNull(videos);
        var byId = new Dictionary<string, PitWallVideo>(StringComparer.Ordinal);
        foreach (PitWallVideo? v in videos.Take(MaxVideos * 2))
        {
            if (v is not null && IsId(v.Id))
            {
                string[] recordings = [.. (v.Recordings ?? []).Where(PitWallSource.IsKey).Distinct().Take(MaxRecordingsPer)];
                Dictionary<string, PitWallAnchor> anchors = (v.Anchors ?? []).Where(a => GoodAnchor(a.Key, a.Value, recordings))
                    .Take(MaxAnchorsPer).ToDictionary();
                byId[v.Id] = v with { Recordings = recordings, Anchors = anchors };
            }
        }
        return [.. byId.Values.Where(v => v.Recordings.Length > 0).OrderByDescending(v => v.UsedUtc).Take(MaxVideos).OrderBy(v => v.UsedUtc)];
    }

    private static bool GoodAnchor(string at, PitWallAnchor? a, string[] recordings)
    {
        string[] parts = at.Split('|');
        return a is not null && parts.Length == 2 && recordings.Contains(parts[0])
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int session) && session <= MaxSession
            && double.IsFinite(a.Yt) && a.Yt is >= 0 and <= MaxSeconds && double.IsFinite(a.Rec) && Math.Abs(a.Rec) <= MaxSeconds;
    }

    /// <summary>A YouTube video id: 11 of A-Z, a-z, 0-9, _ and -.</summary>
    internal static bool IsId(string? id) =>
        id is { Length: 11 } s && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    private static void CheckId(string? id)
    {
        if (!IsId(id))
        {
            throw new ArgumentException("That isn't a YouTube video id (11 letters, digits, _ or -).");
        }
    }

    private static void CheckKey(string? key)
    {
        if (!PitWallSource.IsKey(key))
        {
            throw new ArgumentException("That isn't a recording's name (like 20261229-190919).");
        }
    }
}

/// <summary>The page's ask for one sync point: both times to set it, both null to clear it.</summary>
internal sealed record PitWallAnchorAsk(string? Id, string? Key, int? Session, double? Yt, double? Rec);

/// <summary>The pit wall's video routes, as answers WebUi sends (here so the tests can ask them without a web server): 400 with
/// <c>{error}</c> for bad input, 404 for a video Soma doesn't have, 500 when the file can't be written.</summary>
internal static class PitWallVideoRoutes
{
    public const string List = "/api/pitwall/videos", Attach = "/api/pitwall/video", Detach = "/api/pitwall/video/detach",
        Anchor = "/api/pitwall/anchor";

    private sealed record VideoAsk(string? Key, string? Id);

    /// <summary>GET: the videos of a recording, the most recently used first.</summary>
    public static PitWallAnswer Get(PitWallVideos videos, string? key)
    {
        ArgumentNullException.ThrowIfNull(videos);
        return Answer(() => new { videos = videos.Of(key) });
    }

    /// <summary>POST: attach, detach or a sync point, from the request's JSON body; the video as it is now.</summary>
    public static PitWallAnswer Post(PitWallVideos videos, string path, string body)
    {
        ArgumentNullException.ThrowIfNull(videos);
        ArgumentNullException.ThrowIfNull(body);
        return path switch
        {
            Attach => Answer(() => Ask(body) is { } a ? videos.Attach(a.Key, a.Id) : throw new ArgumentException("No video was sent.")),
            Detach => Answer(() => Ask(body) is { } a ? videos.Detach(a.Key, a.Id) : throw new ArgumentException("No video was sent.")),
            Anchor => Answer(() => videos.SetAnchor(JsonSerializer.Deserialize<PitWallAnchorAsk>(body, PitWallVideos.Json)
                ?? throw new ArgumentException("No sync point was sent."))),
            _ => PitWallAnswer.Of(404, new { error = "not found" }),
        };
    }

    private static VideoAsk? Ask(string body) => JsonSerializer.Deserialize<VideoAsk>(body, PitWallVideos.Json);

    private static PitWallAnswer Answer(Func<object> work)
    {
        try
        {
            return PitWallAnswer.Of(200, work());
        }
        catch (JsonException e)
        {
            return PitWallAnswer.Of(400, new { error = $"That isn't the JSON Soma reads: {e.Message}" });
        }
        catch (ArgumentException e)
        {
            return PitWallAnswer.Of(400, new { error = e.Message });
        }
        catch (KeyNotFoundException e)
        {
            return PitWallAnswer.Of(404, new { error = e.Message });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("pit wall videos: not saved", e);
            return PitWallAnswer.Of(500, new { error = $"Not saved: {e.Message}" });
        }
    }
}
