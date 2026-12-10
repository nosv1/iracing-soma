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
            Save();
        }
    }

    /// <summary>Races from the recordings (each YAML in write order; the last one per race wins).</summary>
    public void SeedFrom(string recordingsDir)
    {
        if (!Directory.Exists(recordingsDir))
        {
            return;
        }
        int added = 0;
        foreach (string dir in Directory.GetDirectories(recordingsDir).Order(StringComparer.Ordinal).Take(TrackMapsLimit))
        {
            string yamlDir = Path.Combine(dir, "yaml_history");
            if (!Directory.Exists(yamlDir))
            {
                continue;
            }
            foreach (string file in Directory.GetFiles(yamlDir, "*.yaml").OrderBy(WrittenAt).Take(MaxYamlPerRecording))
            {
                try
                {
                    SessionInfo info = SessionInfoYaml.Parse(File.ReadAllText(file, RecordingLoader.Cp1252));
                    string started = DateTimeOffset.FromUnixTimeMilliseconds((long)(WrittenAt(file) * 1000)).UtcDateTime
                        .ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                    if (RaceHistory.FromSessionInfo(info, started) is { } race)
                    {
                        int before = Count;
                        Upsert(race);
                        added += Count - before;
                    }
                }
                catch (Exception e) when (e is IOException or CorruptRecordingException)
                {
                    Log.Error($"race history: YAML skipped: {file}", e);
                }
            }
        }
        Log.Info($"race history: {Count} races ({added} new from recordings)");
    }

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

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)) ?? ".");
        File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(_races.Values.OrderBy(r => r.StartedUtc, StringComparer.Ordinal)));
        File.Move(_path + ".tmp", _path, overwrite: true);
    }
}
