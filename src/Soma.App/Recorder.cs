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

    private readonly BlockingCollection<string> _lines = new(MaxQueued);
    private readonly Dictionary<string, string> _yamlIndex = [];
    private readonly string _parentDir;
    private readonly Thread _writer;
    private string? _yamlDir;
    private StreamWriter? _frames;
    private int _prevTick = int.MinValue;
    private int _prevSessionInfoUpdate = -1;
    private int _dropped;

    public Recorder(string parentDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDir);
        _parentDir = parentDir;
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
        _frames = new StreamWriter(Path.Combine(folder, "frames.txt"), append: false, new UTF8Encoding(false));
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
        int tick = data.GetInt(IrsdkVars.SessionTick);
        if (tick < _prevTick)
        {
            _prevTick = int.MinValue; // tick restarted (server switch)
        }
        if (_prevTick != int.MinValue && tick < _prevTick + TickStep)
        {
            return;
        }
        _prevTick = tick;
        if (_frames is null)
        {
            StartFolder();
        }
        if (!_lines.TryAdd(FrameJson(data)))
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
        _frames?.Dispose();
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
        foreach (string line in _lines.GetConsumingEnumerable())
        {
            StreamWriter frames = _frames ?? throw new InvalidOperationException("frame before the folder");
            frames.WriteLine(line);
            if (++sinceFlush >= FlushEvery)
            {
                frames.Flush();
                sinceFlush = 0;
            }
        }
        _frames?.Flush();
    }

    private static Encoding CreateCp1252()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252);
    }
}
