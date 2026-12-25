using System.Globalization;
using System.Text.Json;

namespace Soma.App;

/// <summary>
/// Every race he was in and who was in it (Chris, 12-08), in history/races.json at the repo root
/// (gitignored, like recordings). Updated as a race's results change; seeded from the recordings.
/// </summary>
internal sealed class RaceHistoryStore
{
    /// <summary>Rule 3: races kept (years of racing at several a night).</summary>
    public const int MaxRaces = 20_000;
    private const int MaxYamlPerRecording = 5_000;

    private readonly string _path;
    private readonly Lock _lock = new();
    private readonly Dictionary<int, RaceRecord> _races = [];

    /// <summary>Changed since the file was last written; a save that fails is tried again with the next one.</summary>
    private bool _unsaved;

    public RaceHistoryStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        if (!File.Exists(path))
        {
            return;
        }
        try
        {
            foreach (RaceRecord race in JsonSerializer.Deserialize<List<RaceRecord>>(File.ReadAllText(path)) ?? [])
            {
                _races[race.SubSessionId] = race;
            }
        }
        catch (JsonException e)
        {
            Log.Error($"race history unreadable, starting empty (file kept as .bad): {path}", e);
            File.Copy(path, path + ".bad", overwrite: true);
        }
    }

    public List<RaceRecord> All()
    {
        lock (_lock)
        {
            return [.. _races.Values];
        }
    }

    /// <summary>Adds or updates a race (results grow lap by lap); keeps the first start time.</summary>
    public void Upsert(RaceRecord race)
    {
        ArgumentNullException.ThrowIfNull(race);
        lock (_lock)
        {
            Put(race);
            Save();
        }
    }

    /// <summary>In memory only; the caller has the lock and saves.</summary>
    private void Put(RaceRecord race)
    {
        if (race.SubSessionId <= 0)
        {
            return; // offline (a race against AI, 12-14): not people he's raced
        }
        if (_races.TryGetValue(race.SubSessionId, out RaceRecord? old))
        {
            race = race with { StartedUtc = old.StartedUtc };
            if (Same(old, race))
            {
                return;
            }
        }
        else if (_races.Count >= MaxRaces)
        {
            Log.Info($"race history full ({MaxRaces}): not recorded");
            return;
        }
        _races[race.SubSessionId] = race;
        _unsaved = true;
    }

    /// <summary>Races from <paramref name="recordings"/> (<see cref="RecordingFiles.Find"/>; each YAML in write order,
    /// which is the order it's stored in; the last one per race wins). Saved once a recording, as it's done (12-25): it was saved at
    /// every lap's results, hundreds of times a start, and one refused save ended the whole read.</summary>
    public void SeedFrom(IEnumerable<string> recordings)
    {
        ArgumentNullException.ThrowIfNull(recordings);
        int added = 0;
        foreach (string dir in recordings.Take(TrackMapsLimit))
        {
            try
            {
                added += SeedFromOne(dir);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or CorruptRecordingException or InvalidDataException)
            {
                Log.Error($"race history: recording skipped: {dir}", e);
            }
        }
        Log.Info($"race history: {Count} races ({added} new from recordings)");
    }

    /// <summary>One recording's races; how many were new. Only each event's last YAML is parsed (12-25): the results in it are the whole race's,
    /// and parsing all of them, hundreds a recording, took longer than Soma was usually open.</summary>
    private int SeedFromOne(string dir)
    {
        var last = new Dictionary<string, (string File, string Text, string Started)>(StringComparer.Ordinal); // rule 3: at most one a YAML
        using (var yaml = new YamlFiles(dir))
        {
            foreach ((string file, string text) in yaml.All().Take(MaxYamlPerRecording))
            {
                string id = SessionInfoYaml.ScalarOf(text, IrsdkVars.SubSessionId) ?? "";
                last[id] = (file, text, last.TryGetValue(id, out var first) ? first.Started : Started(file));
            }
        }
        List<RaceRecord> races = [.. last.Values.Select(l => RaceIn(dir, l.File, l.Text, l.Started)).OfType<RaceRecord>()];
        lock (_lock)
        {
            int before = _races.Count;
            races.ForEach(Put);
            Save();
            return _races.Count - before;
        }
    }

    /// <summary>The race in one YAML; null without one, or when it doesn't parse (logged).</summary>
    private static RaceRecord? RaceIn(string dir, string file, string text, string started)
    {
        try
        {
            return RaceHistory.FromSessionInfo(SessionInfoYaml.Parse(text), started);
        }
        catch (Exception e) when (e is CorruptRecordingException or YamlDotNet.Core.YamlException)
        {
            Log.Error($"race history: YAML skipped: {dir} {file}", e);
            return null;
        }
    }

    private static string Started(string file) => DateTimeOffset.FromUnixTimeMilliseconds((long)(WrittenAt(file) * 1000)).UtcDateTime
        .ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    private const int TrackMapsLimit = 500;

    private int Count
    {
        get
        {
            lock (_lock)
            {
                return _races.Count;
            }
        }
    }

    /// <summary>YAML files are named tick-unixtime.yaml.</summary>
    private static double WrittenAt(string file) =>
        double.TryParse(Path.GetFileNameWithoutExtension(file).Split('-', 2)[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out double unix)
            ? unix : 0;

    private static bool Same(RaceRecord a, RaceRecord b) =>
        a.MyPosition == b.MyPosition && a.Opponents.SequenceEqual(b.Opponents);

    /// <summary>What changed, to the file; one that can't be written is logged and kept for the next save. The caller has the lock.</summary>
    private void Save()
    {
        if (!_unsaved)
        {
            return;
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)) ?? ".");
            WholeFile.Write(_path, JsonSerializer.Serialize(_races.Values.OrderBy(r => r.StartedUtc, StringComparer.Ordinal)));
            _unsaved = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("race history: not saved, tried again with the next change", e);
        }
    }
}
