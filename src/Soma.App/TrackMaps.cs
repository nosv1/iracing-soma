using System.Globalization;
using System.Text.Json;

namespace Soma.App;

/// <summary>A track outline: <see cref="Points"/> x,y in metres (north up, y down for screens),
/// one per 1/<see cref="TrackMaps.PointsPerLap"/> of the lap, from the line.</summary>
internal sealed record TrackMap(int TrackId, string Name, double LengthM, double ClosureM, double[][] Points)
{
    /// <summary>The lap it was drawn from, as the Track tab says it (01-01, his: "which lap is the track originally drawn from?");
    /// empty for a map traced before then.</summary>
    public string Source { get; init; } = "";
}

/// <summary>One of his laps to draw a map from: its recording, session, and the session clock from the line to the line.</summary>
internal sealed record MapLap(string Recording, int SessionNum, double FromS, double ToS, double LapS);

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
    private readonly string? _archiveDir;
    private readonly Dictionary<int, TrackMap> _maps = [];
    /// <summary>Turn picks worked out so far; at most one per map.</summary>
    private readonly Dictionary<int, double[]> _picks = [];

    /// <summary>One per map, as the picks.</summary>
    private readonly Dictionary<int, List<OvalPlace>> _ovals = [];
    /// <summary>1 while a background scan runs (startup, or "Look for new tracks").</summary>
    private int _scanning;

    public bool Scanning => Volatile.Read(ref _scanning) == 1;

    /// <summary>1 while a redraw runs: its own, so a redraw needn't wait for the scan Soma starts with (01-01, his: "it says the
    /// track scanner is running, try it later").</summary>
    private int _redrawing;

    public bool Redrawing => Volatile.Read(ref _redrawing) == 1;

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
                BuildMissing(RecordingFiles.Find(_recordingsDir, _archiveDir), skip: null);
            }
            finally
            {
                Volatile.Write(ref _scanning, 0);
            }
        }); // failures per recording are logged in BuildMissing
        return true;
    }

    /// <summary>Recordings are traced from <paramref name="recordingsDir"/> (raw) and <paramref name="archiveDir"/>.</summary>
    public TrackMaps(string cacheDir, string recordingsDir, string? archiveDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingsDir);
        _cacheDir = cacheDir;
        _recordingsDir = recordingsDir;
        _archiveDir = archiveDir;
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

    /// <summary>Soma's turns for a track, from its map (<see cref="Corners.Find"/>, once per map); none without a map.</summary>
    public double[] TurnPicks(int trackId)
    {
        lock (_lock)
        {
            if (!_picks.TryGetValue(trackId, out double[]? picks) && _maps.TryGetValue(trackId, out TrackMap? map))
            {
                _picks[trackId] = picks = [.. Corners.Find(map.Points, map.LengthM)];
            }
            return picks ?? [];
        }
    }

    /// <summary>An oval's turns and straights, from its map (<see cref="OvalPlaces.Find"/>, once per map); none without a map.</summary>
    public IReadOnlyList<OvalPlace> OvalPlacesOf(int trackId)
    {
        lock (_lock)
        {
            if (!_ovals.TryGetValue(trackId, out List<OvalPlace>? places) && _maps.TryGetValue(trackId, out TrackMap? map))
            {
                _ovals[trackId] = places = OvalPlaces.Find(map.Points);
            }
            return places ?? [];
        }
    }

    public List<(int Id, string Name)> Known()
    {
        lock (_lock)
        {
            return [.. _maps.Values.Select(m => (m.TrackId, m.Name)).OrderBy(t => t.Name, StringComparer.Ordinal)];
        }
    }

    /// <summary>Rule 3: tracks the Track tab lists.</summary>
    public const int MaxOptions = 500;

    /// <summary>The Track tab's list (12-19; his flag 12-13, "finding a track took forever"): every traced map and every
    /// track in races.db, which is there at once; a traced track keeps its map's name. Unknown ids (0) are left out.</summary>
    public static List<(int Id, string Name)> Options(IEnumerable<(int Id, string Name)> maps, IEnumerable<(int Id, string Name)> recorded)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(recorded);
        var byId = new Dictionary<int, string>();
        foreach ((int id, string name) in maps.Concat(recorded).Where(t => t.Id > 0).Take(MaxOptions * 4))
        {
            byId.TryAdd(id, name); // maps first: their names win
        }
        return [.. byId.Select(t => (t.Key, t.Value)).OrderBy(t => t.Value, StringComparer.Ordinal).Take(MaxOptions)];
    }

    /// <summary>Traces tracks without a map from <paramref name="recordings"/> (<see cref="RecordingFiles.Find"/>, except
    /// <paramref name="skip"/>, the live one). Slow (reads whole recordings): run it off the main thread.</summary>
    public void BuildMissing(IEnumerable<string> recordings, string? skip)
    {
        ArgumentNullException.ThrowIfNull(recordings);
        foreach (string dir in recordings.Take(MaxRecordings))
        {
            if (skip is not null && Path.GetFullPath(dir) == Path.GetFullPath(skip))
            {
                continue;
            }
            try
            {
                BuildFrom(dir);
            }
            catch (Exception e) when (e is IOException or JsonException or CorruptRecordingException or InvalidOperationException
                or InvalidDataException)
            {
                Log.Error($"track map: recording skipped: {dir}", e);
            }
        }
    }

    private void BuildFrom(string dir)
    {
        if (!RecordingFiles.IsRecording(dir))
        {
            return;
        }
        SortedList<int, WeekendInfo> tracks = TracksByTick(dir);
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
            if (Get(trackId) is null && Best(track, trackLaps) is { } best)
            {
                TrackMap map = best with { Source = $"a clean lap of {Path.GetFileName(dir)}" };
                if (!SaveIfMissing(map))
                {
                    continue; // a redraw got there first (01-01)
                }
                Log.Info($"track map: {map.Name} traced from {Path.GetFileName(dir)} (closes within {map.ClosureM:F0} m)");
            }
        }
    }

    /// <summary>What the last redraw did, for the Track tab (01-01); empty before one.</summary>
    public string LastRedraw
    {
        get
        {
            lock (_lock)
            {
                return _lastRedraw;
            }
        }
    }

    private string _lastRedraw = "";

    /// <summary>Redraws a track from his fastest clean lap (01-01, his: "let's add a redraw button and use my best lap"):
    /// <paramref name="laps"/> fastest first (<see cref="DebriefSource.MapLaps"/>), the first that traces within
    /// <see cref="MaxClosureShare"/> replaces the map. Off the caller's thread, during a scan too (the scan only adds maps for
    /// tracks with none, and checks again as it saves); false when a redraw is already running.</summary>
    public bool RedrawInBackground(int trackId, IReadOnlyList<MapLap> laps)
    {
        ArgumentNullException.ThrowIfNull(laps);
        if (Interlocked.CompareExchange(ref _redrawing, 1, 0) != 0)
        {
            return false;
        }
        _ = Task.Run(() =>
        {
            try
            {
                string said = Redraw(trackId, laps);
                lock (_lock)
                {
                    _lastRedraw = said;
                }
                Log.Info($"track map: {said}");
            }
            finally
            {
                Volatile.Write(ref _redrawing, 0);
            }
        }); // a recording that can't be read is logged in Redraw and the next lap tried
        return true;
    }

    private string Redraw(int trackId, IReadOnlyList<MapLap> laps)
    {
        if (laps.Count == 0)
        {
            return "no clean lap of yours here in races.db to redraw from";
        }
        Dictionary<string, string> dirs = RecordingFiles.Find(_recordingsDir, _archiveDir).Take(MaxRecordings * 4)
            .ToDictionary(d => Path.GetFileName(d), StringComparer.Ordinal);
        foreach (MapLap lap in laps.Take(MaxRedrawLaps))
        {
            try
            {
                if (dirs.TryGetValue(lap.Recording, out string? dir) && TraceLap(dir, trackId, lap) is { } map)
                {
                    Save(map);
                    return $"{map.Name} redrawn from {map.Source} (closes within {map.ClosureM:F0} m)";
                }
            }
            catch (Exception e) when (e is IOException or JsonException or CorruptRecordingException or InvalidOperationException
                or InvalidDataException)
            {
                Log.Error($"track map: redraw skipped {lap.Recording}", e);
            }
        }
        return $"not redrawn: none of your {Math.Min(laps.Count, MaxRedrawLaps)} fastest laps here traced within {MaxClosureShare:P0} of the lap";
    }

    /// <summary>Laps tried, fastest first, before a redraw gives up.</summary>
    public const int MaxRedrawLaps = 5;

    /// <summary>One lap of a recording traced; null when the recording holds more than one track, the lap isn't whole and
    /// clean (on track, off pit road, no jump), or it doesn't close.</summary>
    internal static TrackMap? TraceLap(string dir, int trackId, MapLap lap)
    {
        SortedList<int, WeekendInfo> tracks = TracksByTick(dir);
        if (!OneTrack(tracks.Values) || tracks.Values.FirstOrDefault(t => t.TrackId == trackId) is not { TrackLengthM: > 0 } track)
        {
            return null;
        }
        var points = new List<MapPoint>();
        int lines = 0;
        using StreamReader reader = RecordingFiles.OpenFrames(dir);
        for (string? line = reader.ReadLine(); line is not null && lines < MaxLinesPerRecording; line = reader.ReadLine(), lines++)
        {
            if (!TryReadTimed(line, out MapPoint point))
            {
                break; // a half-written last line
            }
            if (point.SessionNum == lap.SessionNum && point.TimeS >= lap.FromS - 1 && point.TimeS <= lap.ToS + 1)
            {
                points.Add(point);
            }
        }
        if (LineToLine(points) is not { } one)
        {
            return null;
        }
        TrackMap map = Trace(track, one);
        return map.ClosureM <= track.TrackLengthM * MaxClosureShare
            ? map with { Source = $"your {FormatLap(lap.LapS)} lap in {lap.Recording}" }
            : null;
    }

    /// <summary>A frame's place for a redraw: its session and clock, where on the lap, the heading, and whether it counts.</summary>
    internal readonly record struct MapPoint(int SessionNum, double TimeS, double Pct, double Yaw, bool Usable);

    /// <summary>The points from one crossing of the line to the next, all usable; null otherwise (01-01).</summary>
    internal static List<(double Pct, double Yaw)>? LineToLine(IReadOnlyList<MapPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        List<(double Pct, double Yaw)>? lap = null;
        for (int i = 1; i < points.Count; i++)
        {
            bool crossed = points[i - 1].Pct > 0.9 && points[i].Pct < 0.1;
            if (crossed && lap is not null)
            {
                return lap.Count >= 50 && lap[0].Pct <= 0.02 && lap[^1].Pct >= 0.98 ? lap : null;
            }
            if (crossed)
            {
                lap = [];
            }
            if (lap is not null)
            {
                if (!points[i].Usable || (lap.Count > 0 && !(points[i].Pct - lap[^1].Pct >= 0 && points[i].Pct - lap[^1].Pct < 0.05)))
                {
                    return null; // off, in the pits, or a jump: not this lap
                }
                lap.Add((points[i].Pct, points[i].Yaw));
            }
        }
        return null;
    }

    private static bool TryReadTimed(string line, out MapPoint point)
    {
        point = default;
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
            double pct = root.GetProperty("LapDistPct").GetDouble();
            point = new MapPoint(root.GetProperty(IrsdkVars.SessionNum).GetInt32(), root.GetProperty(IrsdkVars.SessionTime).GetDouble(), pct,
                root.GetProperty("YawNorth").GetDouble(),
                root.GetProperty(IrsdkVars.IsOnTrack).GetBoolean() && !root.GetProperty("OnPitRoad").GetBoolean() && pct >= 0);
        }
        return true;
    }

    private static string FormatLap(double seconds) =>
        seconds >= 60 ? $"{(int)(seconds / 60)}:{(seconds % 60).ToString("00.000", CultureInfo.InvariantCulture)}" : seconds.ToString("0.000", CultureInfo.InvariantCulture);

    /// <summary>True when every session YAML in a recording names the same track (0 = unknown, ignored).</summary>
    public static bool OneTrack(IEnumerable<WeekendInfo> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        return tracks.Select(t => t.TrackId).Where(id => id != 0).Distinct().Take(2).Count() <= 1;
    }

    private static SortedList<int, WeekendInfo> TracksByTick(string dir)
    {
        var tracks = new SortedList<int, WeekendInfo>();
        using var yaml = new YamlFiles(dir);
        foreach ((int tick, string file) in yaml.ReadIndex().OrderBy(e => e.Key)) // tick order: an archive reads front to back
        {
            tracks[tick] = SessionInfoYaml.Parse(yaml.Read(file)).Weekend;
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
        using StreamReader reader = RecordingFiles.OpenFrames(dir);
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

    /// <summary>Saves a scan's map only if the track still has none: a redraw may have saved one since the scan looked.</summary>
    private bool SaveIfMissing(TrackMap map)
    {
        lock (_lock)
        {
            if (_maps.ContainsKey(map.TrackId))
            {
                return false;
            }
            Save(map); // the lock is re-entrant
            return true;
        }
    }

    private void Save(TrackMap map)
    {
        lock (_lock)
        {
            _maps[map.TrackId] = map;
            _picks.Remove(map.TrackId);
            _ovals.Remove(map.TrackId);
        }
        string path = Path.Combine(_cacheDir, map.TrackId.ToString(CultureInfo.InvariantCulture) + ".json");
        WholeFile.Write(path, JsonSerializer.Serialize(map));
    }
}
