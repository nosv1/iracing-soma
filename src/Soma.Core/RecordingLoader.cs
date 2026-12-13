using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Soma;

/// <summary>Replays a recording folder (frames.txt + yaml_history/) as frames.
/// Each YAML file takes effect on the frame with the same tick.</summary>
internal sealed class RecordingLoader
{
    // iRacing writes its session YAML in cp1252 (names like "Ånders").
    internal static readonly Encoding Cp1252 = CreateCp1252();

    private readonly string _framesPath;
    private readonly string _yamlDir;
    private readonly Dictionary<int, string> _yamlIndex;

    public RecordingLoader(string recordingPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingPath);
        RecordingPath = recordingPath;
        _framesPath = Path.Combine(recordingPath, "frames.txt");
        _yamlDir = Path.Combine(recordingPath, "yaml_history");
        if (!File.Exists(_framesPath))
        {
            throw new CorruptRecordingException($"no frames.txt in {recordingPath}");
        }
        _yamlIndex = ReadIndex(Path.Combine(_yamlDir, "index.json"));
    }

    public string RecordingPath { get; }

    public IEnumerable<Frame> Frames()
    {
        var pending = new Dictionary<int, string>(_yamlIndex);
        SessionInfo? info = null;
        // Shared read: a recording Soma is still writing can be replayed (up to what's flushed).
        using var stream = new FileStream(_framesPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            if (line.Length == 0)
            {
                continue;
            }
            if (ParseLine(line, pending, info) is not { } parsed)
            {
                continue;
            }
            info = parsed.Info;
            yield return parsed.Frame;
        }

        if (pending.Count != 0)
        {
            string missing = string.Join('\n', pending.Keys.Order().Select(t => $"missing: {t}"));
            throw new CorruptRecordingException(
                "every YAML tick should be a frame tick in frames.txt; these are not:\n" + missing);
        }
    }

    /// <summary>The frame and the session info it goes with; null for an empty frame (tick 0) written before iRacing
    /// had data, which <see cref="RawFrames"/> skips too (12-12: Michigan's race wouldn't replay for one).</summary>
    private (Frame Frame, SessionInfo Info)? ParseLine(
        string line, Dictionary<int, string> pending, SessionInfo? info)
    {
        using JsonDocument doc = JsonDocument.Parse(line);
        int tick = FrameJson.ReadTick(doc.RootElement);
        if (NewYamlFile(tick, pending, info is not null) is { } fileName)
        {
            info = SessionInfoYaml.Parse(File.ReadAllText(Path.Combine(_yamlDir, fileName), Cp1252));
        }
        if (info is null && tick == 0)
        {
            return null;
        }
        if (info is null)
        {
            throw new CorruptRecordingException($"frame at tick {tick} has no session YAML before it");
        }
        return (FrameJson.Read(doc.RootElement, info), info);
    }

    /// <summary>Every frame as recorded (all of iRacing's vars, not only the ones Soma's calls read),
    /// with the YAML text on the frames where it changed. For the race database (12-10). The root is
    /// valid only until the next frame is asked for.</summary>
    public IEnumerable<RawFrame> RawFrames(bool live = false)
    {
        var pending = new Dictionary<int, string>(_yamlIndex);
        bool haveYaml = false;
        using var stream = new FileStream(_framesPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            if (line.Length == 0)
            {
                continue;
            }
            if (Parse(line, live) is not { } parsed)
            {
                yield break; // live: the recorder's last line, half flushed
            }
            using JsonDocument doc = parsed;
            int tick = FrameJson.ReadTick(doc.RootElement);
            string? fileName = NewYamlFile(tick, pending, haveYaml);
            if (fileName is null && !haveYaml && tick == 0)
            {
                continue; // 12-09 09:16: empty frames (tick 0) written before iRacing had data
            }
            if (fileName is null && !haveYaml)
            {
                throw new CorruptRecordingException($"frame at tick {tick} has no session YAML before it");
            }
            haveYaml = true;
            string? yaml = fileName is null ? null : File.ReadAllText(Path.Combine(_yamlDir, fileName), Cp1252);
            yield return new RawFrame(tick, doc.RootElement, yaml, fileName);
        }
    }

    /// <summary>A frame line; null for a broken one only when <paramref name="live"/> (a recording still being written
    /// ends in a half-flushed line, 12-11). A broken line in a finished recording is corrupt.</summary>
    private static JsonDocument? Parse(string line, bool live)
    {
        if (!live)
        {
            return JsonDocument.Parse(line);
        }
        try
        {
            return JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The YAML file that takes effect at this tick, if any (and takes it off the pending list).</summary>
    private static string? NewYamlFile(int tick, Dictionary<int, string> pending, bool haveYaml)
    {
        if (pending.Remove(tick, out string? fileName))
        {
            return fileName;
        }
        if (!haveYaml && pending.Keys.Where(t => t < tick).Order().ToList() is { Count: > 0 } earlier)
        {
            // The recorder can start writing frames a few ticks after its first YAML (12-09: YAML at
            // 58438, first frame 58441). Before the first frame only: the latest of them is in effect.
            // Anywhere else a YAML tick with no frame is still a corrupt recording.
            string latest = pending[earlier[^1]];
            earlier.ForEach(t => pending.Remove(t));
            return latest;
        }
        return null;
    }

    private static Dictionary<int, string> ReadIndex(string indexPath)
    {
        if (!File.Exists(indexPath))
        {
            throw new CorruptRecordingException($"no YAML index at {indexPath}");
        }
        Dictionary<string, string> raw =
            JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(indexPath))
            ?? throw new CorruptRecordingException($"empty YAML index at {indexPath}");
        var index = new Dictionary<int, string>(raw.Count);
        foreach ((string tick, string fileName) in raw)
        {
            if (!int.TryParse(tick, NumberStyles.Integer, CultureInfo.InvariantCulture, out int key))
            {
                throw new CorruptRecordingException($"YAML index key is not a tick: '{tick}'");
            }
            index[key] = fileName;
        }
        return index;
    }

    private static Encoding CreateCp1252()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252);
    }
}

/// <summary>One recorded frame as written: <paramref name="Yaml"/> is the session YAML text when it
/// changed on this frame (its file name in <paramref name="YamlFile"/>), else null.</summary>
internal sealed record RawFrame(int Tick, JsonElement Root, string? Yaml, string? YamlFile);
