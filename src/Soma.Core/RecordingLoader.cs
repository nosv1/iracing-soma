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
            (Frame frame, SessionInfo current) = ParseLine(line, pending, info);
            info = current;
            yield return frame;
        }

        if (pending.Count != 0)
        {
            string missing = string.Join('\n', pending.Keys.Order().Select(t => $"missing: {t}"));
            throw new CorruptRecordingException(
                "every YAML tick should be a frame tick in frames.txt; these are not:\n" + missing);
        }
    }

    private (Frame Frame, SessionInfo Info) ParseLine(
        string line, Dictionary<int, string> pending, SessionInfo? info)
    {
        using JsonDocument doc = JsonDocument.Parse(line);
        int tick = FrameJson.ReadTick(doc.RootElement);
        if (pending.Remove(tick, out string? fileName))
        {
            info = SessionInfoYaml.Parse(File.ReadAllText(Path.Combine(_yamlDir, fileName), Cp1252));
        }
        else if (info is null && pending.Keys.Where(t => t < tick).Order().ToList() is { Count: > 0 } earlier)
        {
            // The recorder can start writing frames a few ticks after its first YAML (12-09: YAML at
            // 58438, first frame 58441). Before the first frame only: the latest of them is in effect.
            // Anywhere else a YAML tick with no frame is still a corrupt recording.
            info = SessionInfoYaml.Parse(File.ReadAllText(Path.Combine(_yamlDir, pending[earlier[^1]]), Cp1252));
            earlier.ForEach(t => pending.Remove(t));
        }
        if (info is null)
        {
            throw new CorruptRecordingException($"frame at tick {tick} has no session YAML before it");
        }
        return (FrameJson.Read(doc.RootElement, info), info);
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
