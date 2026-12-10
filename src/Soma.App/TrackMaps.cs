using System.Globalization;
using System.Text.Json;

namespace Soma.App;

/// <summary>A track outline: <see cref="Points"/> x,y in metres (north up, y down for screens),
/// one per 1/<see cref="TrackMaps.PointsPerLap"/> of the lap, from the line.</summary>
internal sealed record TrackMap(int TrackId, string Name, double LengthM, double ClosureM, double[][] Points);

/// <summary>
/// Track outlines traced from recordings (Chris, 12-08: show the two spots on the track).
/// iRacing sends no position live, so a lap is traced from the player's heading (YawNorth,
/// compass: clockwise from north) stepped by lap distance (LapDistPct x track length). The
/// clean lap that closes best is kept; its small closure error is spread along the lap.
/// Checked on Spa 12-08: closes within 4 m of 6.9 km, drawn clockwise, La Source a right hairpin.
/// Built once per track in the background, cached in %LOCALAPPDATA%\soma\trackmaps.
/// </summary>
internal sealed class TrackMaps
{
    public const int PointsPerLap = 400;
    private const int MaxRecordings = 500;
    private const int MaxLinesPerRecording = 2_000_000;
    private const int MaxLapsPerTrack = 200;
    /// <summary>A traced lap that misses its start by more than this share of the lap is rejected.</summary>
    private const double MaxClosureShare = 0.02;

    private readonly string _cacheDir;
    private readonly Lock _lock = new();
    private readonly string _recordingsDir;
    private readonly Dictionary<int, TrackMap> _maps = [];
    /// <summary>1 while a background scan runs (startup, or "Look for new tracks").</summary>
    private int _scanning;

    public bool Scanning => Volatile.Read(ref _scanning) == 1;

    /// <summary>Traces missing tracks from every recording, the live one included (a half-written
    /// last line ends the read), off the caller's thread. False when a scan is already running.</summary>
    public bool ScanInBackground()
    {
        if (Interlocked.CompareExchange(ref _scanning, 1, 0) != 0)
        {
            return false;
        }
        _ = Task.Run(() =>
        {
            try
            {
                BuildMissing(_recordingsDir, skip: null);
            }
            finally
            {
                Volatile.Write(ref _scanning, 0);
            }
        }); // failures per recording are logged in BuildMissing
        return true;
    }

    public TrackMaps(string cacheDir, string recordingsDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingsDir);
        _cacheDir = cacheDir;
        _recordingsDir = recordingsDir;
        Directory.CreateDirectory(cacheDir);
        foreach (string file in Directory.GetFiles(cacheDir, "*.json").Take(MaxRecordings))
        {
            try
            {
                if (JsonSerializer.Deserialize<TrackMap>(File.ReadAllText(file)) is { } map)
                {
                    _maps[map.TrackId] = map;
                }
            }
            catch (JsonException e)
            {
                Log.Error($"track map cache unreadable, ignored: {file}", e);
            }
        }
    }

    public TrackMap? Get(int trackId)
    {
        lock (_lock)
        {
            return _maps.GetValueOrDefault(trackId);
        }
    }

    public List<(int Id, string Name)> Known()
    {
        lock (_lock)
        {
            return [.. _maps.Values.Select(m => (m.TrackId, m.Name)).OrderBy(t => t.Name, StringComparer.Ordinal)];
        }
    }

    /// <summary>Traces tracks without a map from the recordings (except <paramref name="skip"/>, the
    /// live one). Slow (reads whole recordings): run it off the main thread.</summary>
    public void BuildMissing(string recordingsDir, string? skip)
    {
        if (!Directory.Exists(recordingsDir))
        {
            return;
        }
        foreach (string dir in Directory.GetDirectories(recordingsDir).Order(StringComparer.Ordinal).Take(MaxRecordings))
        {
            if (skip is not null && Path.GetFullPath(dir) == Path.GetFullPath(skip))
            {
                continue;
            }
            try
            {
                BuildFrom(dir);
            }
            catch (Exception e) when (e is IOException or JsonException or CorruptRecordingException or InvalidOperationException)
            {
                Log.Error($"track map: recording skipped: {dir}", e);
            }
        }
    }

    private void BuildFrom(string dir)
    {
        string index = Path.Combine(dir, "yaml_history", "index.json");
        if (!File.Exists(index) || !File.Exists(Path.Combine(dir, "frames.txt")))
        {
            return;
        }
        SortedList<int, WeekendInfo> tracks = TracksByTick(dir, index);
        if (!OneTrack(tracks.Values))
        {
            // 12-09: 20261208-213203 (Bugatti, then Daytona on another server) gave Daytona a Bugatti
            // map: the two servers' ticks overlap, so a lap can't be matched to its track by tick.
            Log.Info($"track map: {Path.GetFileName(dir)} skipped, it holds more than one track");
            return;
        }
        if (tracks.Values.All(t => t.TrackId == 0 || t.TrackLengthM <= 0 || Get(t.TrackId) is not null))
        {
            return; // nothing new here
        }
        Dictionary<int, List<List<(double Pct, double Yaw)>>> laps = CleanLaps(dir, tracks);
        foreach ((int trackId, List<List<(double, double)>> trackLaps) in laps)
        {
            WeekendInfo track = tracks.Values.First(t => t.TrackId == trackId);
            if (Get(trackId) is null && Best(track, trackLaps) is { } map)
            {
                Save(map);
                Log.Info($"track map: {map.Name} traced from {Path.GetFileName(dir)} (closes within {map.ClosureM:F0} m)");
            }
        }
    }

    /// <summary>True when every session YAML in a recording names the same track (0 = unknown, ignored).</summary>
    public static bool OneTrack(IEnumerable<WeekendInfo> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        return tracks.Select(t => t.TrackId).Where(id => id != 0).Distinct().Take(2).Count() <= 1;
    }

    private static SortedList<int, WeekendInfo> TracksByTick(string dir, string indexPath)
    {
        var tracks = new SortedList<int, WeekendInfo>();
        using JsonDocument index = JsonDocument.Parse(File.ReadAllText(indexPath));
        foreach (JsonProperty entry in index.RootElement.EnumerateObject())
        {
            string yaml = File.ReadAllText(Path.Combine(dir, "yaml_history", entry.Value.GetString() ?? ""), RecordingLoader.Cp1252);
            tracks[int.Parse(entry.Name, CultureInfo.InvariantCulture)] = SessionInfoYaml.Parse(yaml).Weekend;
        }
        return tracks;
    }

    /// <summary>Player laps from line to line, on track and off pit road, with no jumps.</summary>
    private static Dictionary<int, List<List<(double Pct, double Yaw)>>> CleanLaps(string dir, SortedList<int, WeekendInfo> tracks)
    {
        var laps = new Dictionary<int, List<List<(double, double)>>>();
        var current = new List<(double Pct, double Yaw)>();
        double? prev = null;
        int lines = 0;
        using var stream = new FileStream(Path.Combine(dir, "frames.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        for (string? line = reader.ReadLine(); line is not null && lines < MaxLinesPerRecording; line = reader.ReadLine(), lines++)
        {
            if (!TryReadPoint(line, out int tick, out double pct, out double yaw, out bool usable))
            {
                break; // a half-written last line
            }
            if (!usable)
            {
                current.Clear();
                prev = null;
                continue;
            }
            if (prev is { } p && p > 0.9 && pct < 0.1)
            {
                AddLap(laps, TrackAt(tracks, tick), current);
                current = [];
            }
            else if (prev is { } q && !(pct - q >= 0 && pct - q < 0.05))
            {
                current.Clear(); // a jump: tow, reset
            }
            current.Add((pct, yaw));
            prev = pct;
        }
        return laps;
    }

    private static bool TryReadPoint(string line, out int tick, out double pct, out double yaw, out bool usable)
    {
        tick = 0;
        pct = yaw = 0;
        usable = false;
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            return false;
        }
        using (doc)
        {
            JsonElement root = doc.RootElement;
            tick = root.GetProperty(IrsdkVars.SessionTick).GetInt32();
            pct = root.GetProperty("LapDistPct").GetDouble();
            yaw = root.GetProperty("YawNorth").GetDouble();
            usable = root.GetProperty(IrsdkVars.IsOnTrack).GetBoolean() && !root.GetProperty("OnPitRoad").GetBoolean() && pct >= 0;
        }
        return true;
    }

    private static WeekendInfo TrackAt(SortedList<int, WeekendInfo> tracks, int tick)
    {
        WeekendInfo found = tracks.Values[0];
        foreach ((int at, WeekendInfo info) in tracks)
        {
            if (at > tick)
            {
                break;
            }
            found = info;
        }
        return found;
    }

    private static void AddLap(Dictionary<int, List<List<(double, double)>>> laps, WeekendInfo track, List<(double Pct, double Yaw)> lap)
    {
        if (track.TrackId == 0 || lap.Count < 50 || lap[0].Pct > 0.02 || lap[^1].Pct < 0.98)
        {
            return;
        }
        if (!laps.TryGetValue(track.TrackId, out List<List<(double, double)>>? list))
        {
            laps[track.TrackId] = list = [];
        }
        if (list.Count < MaxLapsPerTrack)
        {
            list.Add(lap);
        }
    }

    private static TrackMap? Best(WeekendInfo track, List<List<(double Pct, double Yaw)>> laps)
    {
        TrackMap? best = null;
        foreach (List<(double Pct, double Yaw)> lap in laps)
        {
            TrackMap map = Trace(track, lap);
            if (map.ClosureM <= track.TrackLengthM * MaxClosureShare && (best is null || map.ClosureM < best.ClosureM))
            {
                best = map;
            }
        }
        return best;
    }

    /// <summary>Heading stepped by lap distance, closure error spread along the lap, resampled
    /// at even shares of the lap.</summary>
    private static TrackMap Trace(WeekendInfo track, List<(double Pct, double Yaw)> lap)
    {
        var pcts = new List<double>(lap.Count) { lap[0].Pct };
        var xs = new List<double>(lap.Count) { 0 };
        var ys = new List<double>(lap.Count) { 0 };
        for (int i = 1; i < lap.Count; i++)
        {
            double ds = (lap[i].Pct - lap[i - 1].Pct) * track.TrackLengthM;
            double heading = Math.Atan2(Math.Sin(lap[i - 1].Yaw) + Math.Sin(lap[i].Yaw), Math.Cos(lap[i - 1].Yaw) + Math.Cos(lap[i].Yaw));
            xs.Add(xs[^1] + ds * Math.Sin(heading));
            ys.Add(ys[^1] - ds * Math.Cos(heading)); // north up on a y-down screen
            pcts.Add(lap[i].Pct);
        }
        double endX = xs[^1], endY = ys[^1], span = pcts[^1] - pcts[0];
        double closure = Math.Sqrt(endX * endX + endY * endY);
        var points = new double[PointsPerLap][];
        int j = 0;
        for (int k = 0; k < PointsPerLap; k++)
        {
            double target = Math.Clamp((double)k / PointsPerLap, pcts[0], pcts[^1]);
            while (j < pcts.Count - 2 && pcts[j + 1] < target)
            {
                j++;
            }
            double t = pcts[j + 1] > pcts[j] ? (target - pcts[j]) / (pcts[j + 1] - pcts[j]) : 0;
            double share = (target - pcts[0]) / span;
            points[k] =
            [
                Math.Round(xs[j] + t * (xs[j + 1] - xs[j]) - endX * share, 1),
                Math.Round(ys[j] + t * (ys[j + 1] - ys[j]) - endY * share, 1),
            ];
        }
        return new TrackMap(track.TrackId, track.TrackName, track.TrackLengthM, Math.Round(closure, 1), points);
    }

    private void Save(TrackMap map)
    {
        lock (_lock)
        {
            _maps[map.TrackId] = map;
        }
        string path = Path.Combine(_cacheDir, map.TrackId.ToString(CultureInfo.InvariantCulture) + ".json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(map));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
