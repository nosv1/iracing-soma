using System.Globalization;
using System.Text;
using System.Text.Json;
using IRSDKSharper;

namespace Soma.App;

/// <summary>What the recorder takes from one telemetry update (12-25): iRacing's own data object can't be made in a test.
/// <paramref name="FrameJson"/> is only asked for on a recorded tick.</summary>
internal sealed record RecorderTick(int SessionUniqueId, int Tick, string Yaml, int YamlUpdate, Func<string> FrameJson);

/// <summary>
/// Records a live session in the Python recorder's format, so replay and the fixture tools
/// read it unchanged: &lt;dir&gt;/&lt;yyyyMMdd-HHmmss&gt;/frames.txt (one JSON object of every
/// telemetry var per line, every 6th tick = 10 Hz) and yaml_history/&lt;tick&gt;-&lt;unix&gt;.yaml +
/// index.json {tick: file}. YAML is saved only on recorded ticks, so every YAML tick is a
/// frame tick (the loader requires it). The folder is made on the first frame, so a run that
/// never reaches iRacing leaves nothing behind; the run's log is mirrored into it (soma.log).
/// One folder per event (12-08): when the session tick restarts (a new event or server), a new
/// folder starts, so two events' YAML never share one tick index (race 2 of 12-08 did, and its
/// replay flipped between the two tracks). The recording ends as soon as iRacing disconnects (12-16, his: the league race
/// stayed open for 25 minutes after it, until Soma closed, and never reached OneDrive).
/// </summary>
internal sealed class Recorder : IDisposable
{
    private const int TickStep = 6; // 60 Hz / 10 Hz

    // The SDK reads iRacing's session YAML as cp1252: written back the same way, the file has iRacing's own bytes.
    private static readonly Encoding Cp1252 = CreateCp1252();

    public const string FinishedFile = FrameWriter.FinishedFile;

    /// <summary>Frames come on the SDK's telemetry thread, a disconnect on another: one at a time.</summary>
    private readonly Lock _gate = new();
    private readonly FrameWriter _frames;
    private bool _connected; // under _gate: a frame still on its way at the disconnect must not open a new recording
    private readonly Dictionary<string, string> _yamlIndex = [];
    private readonly string _parentDir;
    private readonly TimeProvider _clock;
    private string? _yamlDir;
    private int _prevTick = int.MinValue;
    private int _prevSessionInfoUpdate = -1;
    private int _dropped;

    /// <summary><paramref name="finished"/>: called (writer thread) with a recording's folder once it has ended (a
    /// new event, or <see cref="End"/>) and it's marked finished; not on closing, when Soma is on its way out.</summary>
    public Recorder(string parentDir, Action<string>? finished = null, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDir);
        _parentDir = parentDir;
        _clock = clock ?? TimeProvider.System;
        _frames = new FrameWriter(finished);
    }

    /// <summary>The recording being written; null before the first frame and after <see cref="End"/>.</summary>
    public string? Folder => Volatile.Read(ref _folder);

    private string? _folder;

    /// <summary>First frame (SDK thread): make the folder and frames file. Assigned before the
    /// first line is queued, so the writer thread sees them.</summary>
    private void StartFolder()
    {
        string folder = Path.Combine(_parentDir, _clock.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        if (Directory.Exists(folder))
        {
            throw new IOException($"recording folder already exists: {folder}");
        }
        Log.EndMirror(); // the last recording's soma.log: an open file keeps its folder from being archived
        _yamlDir = Path.Combine(folder, "yaml_history");
        Directory.CreateDirectory(_yamlDir);
        _frames.Start(folder);
        _yamlIndex.Clear();
        _prevSessionInfoUpdate = -1; // the new folder needs its own YAML
        Volatile.Write(ref _folder, folder);
        Log.Mirror(Path.Combine(folder, "soma.log"));
        Log.Info($"recording to {folder}");
    }

    /// <summary>iRacing is there: frames are recorded from now on, until <see cref="End"/>.</summary>
    public void Connected()
    {
        lock (_gate)
        {
            _connected = true;
        }
    }

    /// <summary>iRacing is gone: the recording is over, and goes on to races.db and the archive. The next frame, if iRacing
    /// comes back, starts a new one. Nothing happens when none is being written.</summary>
    public void End()
    {
        lock (_gate)
        {
            _connected = false;
            if (Folder is not { } folder)
            {
                return;
            }
            Log.Info($"recording ended: {folder}" + Dropped());
            Log.EndMirror();
            _frames.End();
            Volatile.Write(ref _folder, null);
            _prevTick = int.MinValue;
            _dropped = 0;
        }
    }

    /// <summary>Called on every telemetry update (iRacing SDK thread).</summary>
    public void OnTick(IRacingSdkData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (string.IsNullOrEmpty(data.SessionInfoYaml))
        {
            return; // a recording must open with its session YAML
        }
        OnTick(new RecorderTick(data.GetInt(IrsdkVars.SessionUniqueId), data.GetInt(IrsdkVars.SessionTick), data.SessionInfoYaml,
            data.SessionInfoUpdate, () => FrameJson(data)));
    }

    /// <summary>The same, from any source.</summary>
    public void OnTick(RecorderTick update)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (string.IsNullOrEmpty(update.Yaml))
        {
            return;
        }
        if (update.SessionUniqueId == 0)
        {
            return; // a blip frame (no session: id 0, tick 0) seen mid-race, 12-08
        }
        lock (_gate)
        {
            if (_connected)
            {
                Record(update);
            }
        }
    }

    private void Record(RecorderTick update)
    {
        int tick = update.Tick;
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
        if (!_frames.TryWrite(update.FrameJson()))
        {
            _dropped++;
            return;
        }
        SaveYamlIfChanged(update);
    }

    public void Dispose()
    {
        _frames.Dispose();
        if (Folder is not null)
        {
            Log.Info($"recording saved: {Folder}" + Dropped());
        }
    }

    private string Dropped() => _dropped > 0 ? $" ({_dropped} frames dropped, disk too slow)" : "";

    private void SaveYamlIfChanged(RecorderTick update)
    {
        if (update.YamlUpdate == _prevSessionInfoUpdate)
        {
            return;
        }
        _prevSessionInfoUpdate = update.YamlUpdate;
        double unix = _clock.GetUtcNow().ToUnixTimeMilliseconds() / 1000.0;
        string fileName = string.Create(CultureInfo.InvariantCulture, $"{update.Tick:D7}-{unix}.yaml");
        string yamlDir = _yamlDir ?? throw new InvalidOperationException("YAML before the first frame");
        File.WriteAllBytes(Path.Combine(yamlDir, fileName), Cp1252.GetBytes(update.Yaml));
        _yamlIndex[update.Tick.ToString(CultureInfo.InvariantCulture)] = fileName;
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

    private static Encoding CreateCp1252()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252);
    }
}
