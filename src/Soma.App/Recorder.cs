using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using IRSDKSharper;

namespace Soma.App;

/// <summary>
/// Records a live session in the Python recorder's format, so replay and the fixture tools
/// read it unchanged: &lt;dir&gt;/&lt;yyyyMMdd-HHmmss&gt;/frames.txt (one JSON object of every
/// telemetry var per line, every 6th tick = 10 Hz) and yaml_history/&lt;tick&gt;-&lt;unix&gt;.yaml +
/// index.json {tick: file}. YAML is saved only on recorded ticks, so every YAML tick is a
/// frame tick (the loader requires it). The folder is made on the first frame, so a run that
/// never reaches iRacing leaves nothing behind; the run's log is mirrored into it (soma.log).
/// One folder per event (12-08): when the session tick restarts (a new event or server), a new
/// folder starts, so two events' YAML never share one tick index (race 2 of 12-08 did, and its
/// replay flipped between the two tracks).
/// </summary>
internal sealed class Recorder : IDisposable
{
    private const int TickStep = 6; // 60 Hz / 10 Hz

    /// <summary>Rule 3: frames waiting for the disk (60 s). A full queue drops frames, counted.</summary>
    private const int MaxQueued = 600;

    /// <summary>Lines between flushes: a hard kill loses at most this many frames.</summary>
    private const int FlushEvery = 10;

    // iRacing's session YAML is cp1252; keep the bytes as the Python recorder did.
    private static readonly Encoding Cp1252 = CreateCp1252();

    /// <summary>Written into a recording once its last frame is on disk (12-11): races.db reads a finished recording at
    /// once, instead of waiting out <see cref="RaceDb.StillWriting"/> (his race wasn't read after a quick restart).</summary>
    public const string FinishedFile = "finished";

    /// <summary>Frame lines for the writer thread; a Switch item hands it the next folder's file (and its folder).</summary>
    private readonly BlockingCollection<(string? Line, StreamWriter? Switch, string? Folder)> _lines = new(MaxQueued);
    private readonly Action<string>? _finished;
    private readonly Dictionary<string, string> _yamlIndex = [];
    private readonly string _parentDir;
    private readonly Thread _writer;
    private string? _yamlDir;
    private int _prevTick = int.MinValue;
    private int _prevSessionInfoUpdate = -1;
    private int _dropped;

    /// <summary><paramref name="finished"/>: called (writer thread) with a recording's folder once a new event has
    /// replaced it and it's marked finished; not on closing, when Soma is on its way out.</summary>
    public Recorder(string parentDir, Action<string>? finished = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDir);
        _parentDir = parentDir;
        _finished = finished;
        _writer = new Thread(WriteLoop) { IsBackground = false, Name = "recorder" };
        _writer.Start();
    }

    /// <summary>Null until the first frame arrives.</summary>
    public string? Folder => Volatile.Read(ref _folder);

    private string? _folder;

    /// <summary>First frame (SDK thread): make the folder and frames file. Assigned before the
    /// first line is queued, so the writer thread sees them.</summary>
    private void StartFolder()
    {
        string folder = Path.Combine(_parentDir, DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        if (Directory.Exists(folder))
        {
            throw new IOException($"recording folder already exists: {folder}");
        }
        _yamlDir = Path.Combine(folder, "yaml_history");
        Directory.CreateDirectory(_yamlDir);
        var frames = new StreamWriter(Path.Combine(folder, "frames.txt"), append: false, new UTF8Encoding(false));
        _lines.Add((null, frames, folder)); // blocks if full: a new folder must not be dropped
        _yamlIndex.Clear();
        _prevSessionInfoUpdate = -1; // the new folder needs its own YAML
        Volatile.Write(ref _folder, folder);
        Log.Mirror(Path.Combine(folder, "soma.log"));
        Log.Info($"recording to {folder}");
    }

    /// <summary>Called on every telemetry update (iRacing SDK thread).</summary>
    public void OnTick(IRacingSdkData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (string.IsNullOrEmpty(data.SessionInfoYaml))
        {
            return; // a recording must open with its session YAML
        }
        if (data.GetInt(IrsdkVars.SessionUniqueId) == 0)
        {
            return; // a blip frame (no session: id 0, tick 0) seen mid-race, 12-08
        }
        int tick = data.GetInt(IrsdkVars.SessionTick);
        bool restarted = tick < _prevTick;
        if (restarted)
        {
            _prevTick = int.MinValue; // tick restarted: a new event or server
        }
        if (_prevTick != int.MinValue && tick < _prevTick + TickStep)
        {
            return;
        }
        _prevTick = tick;
        if (Folder is null || restarted)
        {
            StartFolder();
        }
        if (!_lines.TryAdd((FrameJson(data), null, null)))
        {
            _dropped++;
            return;
        }
        SaveYamlIfChanged(data, tick);
    }

    public void Dispose()
    {
        _lines.CompleteAdding();
        if (!_writer.Join(TimeSpan.FromSeconds(10)))
        {
            Log.Info("recorder writer did not finish in 10 s");
        }
        _lines.Dispose();
        if (Folder is not null)
        {
            Log.Info($"recording saved: {Folder}" + (_dropped > 0 ? $" ({_dropped} frames dropped, disk too slow)" : ""));
        }
    }

    private void SaveYamlIfChanged(IRacingSdkData data, int tick)
    {
        int update = data.SessionInfoUpdate;
        if (update == _prevSessionInfoUpdate || string.IsNullOrEmpty(data.SessionInfoYaml))
        {
            return;
        }
        _prevSessionInfoUpdate = update;
        double unix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        string fileName = string.Create(CultureInfo.InvariantCulture, $"{tick:D7}-{unix}.yaml");
        string yamlDir = _yamlDir ?? throw new InvalidOperationException("YAML before the first frame");
        File.WriteAllBytes(Path.Combine(yamlDir, fileName), Cp1252.GetBytes(data.SessionInfoYaml));
        _yamlIndex[tick.ToString(CultureInfo.InvariantCulture)] = fileName;
        File.WriteAllText(Path.Combine(yamlDir, "index.json"),
            JsonSerializer.Serialize(_yamlIndex, IndentedJson));
    }

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    /// <summary>Every telemetry var: scalars as values, CarIdx-style vars as arrays.</summary>
    private static string FrameJson(IRacingSdkData data)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            foreach ((string name, IRacingSdkDatum datum) in data.TelemetryDataProperties)
            {
                json.WritePropertyName(name);
                if (datum.Count == 1)
                {
                    WriteValue(json, data, datum, 0);
                    continue;
                }
                json.WriteStartArray();
                for (int i = 0; i < datum.Count; i++)
                {
                    WriteValue(json, data, datum, i);
                }
                json.WriteEndArray();
            }
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static void WriteValue(Utf8JsonWriter json, IRacingSdkData data, IRacingSdkDatum datum, int index)
    {
        switch (datum.VarType)
        {
            case IRacingSdkEnum.VarType.Bool: json.WriteBooleanValue(data.GetBool(datum, index)); break;
            case IRacingSdkEnum.VarType.Int: json.WriteNumberValue(data.GetInt(datum, index)); break;
            case IRacingSdkEnum.VarType.BitField: json.WriteNumberValue(data.GetBitField(datum, index)); break;
            case IRacingSdkEnum.VarType.Float: json.WriteNumberValue((double)data.GetFloat(datum, index)); break;
            case IRacingSdkEnum.VarType.Double: json.WriteNumberValue(data.GetDouble(datum, index)); break;
            case IRacingSdkEnum.VarType.Char: json.WriteStringValue(data.GetValue(datum.Name, index)?.ToString() ?? ""); break;
            default: json.WriteNullValue(); break;
        }
    }

    private void WriteLoop()
    {
        int sinceFlush = 0;
        StreamWriter? frames = null;
        string? folder = null;
        foreach ((string? line, StreamWriter? next, string? nextFolder) in _lines.GetConsumingEnumerable())
        {
            if (next is not null)
            {
                frames?.Dispose(); // flushes the last event's file
                if (folder is not null && MarkFinished(folder))
                {
                    _finished?.Invoke(folder);
                }
                (frames, folder) = (next, nextFolder);
                sinceFlush = 0;
                continue;
            }
            if (frames is null)
            {
                throw new InvalidOperationException("frame before the folder");
            }
            frames.WriteLine(line);
            if (++sinceFlush >= FlushEvery)
            {
                frames.Flush();
                sinceFlush = 0;
            }
        }
        frames?.Dispose();
        if (folder is not null)
        {
            _ = MarkFinished(folder); // logged when it fails; the next start falls back to the file's age
        }
    }

    /// <summary>The finished mark; false (logged) when it can't be written.</summary>
    private static bool MarkFinished(string folder)
    {
        try
        {
            File.WriteAllText(Path.Combine(folder, FinishedFile), DateTime.Now.ToString("O", CultureInfo.InvariantCulture));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"recording not marked finished: {folder}", e);
            return false;
        }
    }

    private static Encoding CreateCp1252()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252);
    }
}
