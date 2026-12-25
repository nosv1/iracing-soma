using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace Soma;

/// <summary>
/// A recording's files in either form (12-13, his: "compress after writing, organized by series"). Raw, as the
/// recorder writes them: frames.txt and yaml_history/ (each YAML plus index.json). Archived, once finished:
/// frames.txt.gz and yaml_history.tar.gz (index.json first, then the YAML files in tick order), in the archive
/// folder under &lt;kind&gt;/&lt;series&gt;/&lt;recording&gt;. Everything that reads recordings finds them here.
/// </summary>
internal static class RecordingFiles
{
    public const string Frames = "frames.txt";
    public const string FramesGz = "frames.txt.gz";
    public const string YamlDir = "yaml_history";
    public const string YamlTarGz = "yaml_history.tar.gz";
    public const string Index = "index.json";

    /// <summary>An archived folder still being written: never read as a recording.</summary>
    public const string PartialSuffix = ".partial";

    /// <summary>A raw folder on its way out, once its archived copy checked out (renamed first, so a file another
    /// reader holds open stops the delete before anything goes): never read as a recording.</summary>
    public const string DeletingSuffix = ".deleting";

    /// <summary>Rule 3: recordings listed from one folder.</summary>
    public const int MaxRecordings = 10_000;

    /// <summary>The archive's folder levels below its root: kind, series, recording.</summary>
    private const int ArchiveDepth = 2;

    /// <summary>The archive: "Soma shares" in OneDrive (his, 12-13); null when OneDrive isn't set up here (CI).</summary>
    public static string? DefaultArchive() =>
        Environment.GetEnvironmentVariable("OneDrive") is { Length: > 0 } oneDrive ? Path.Combine(oneDrive, "Soma shares") : null;

    public static bool IsArchived(string dir) => File.Exists(Path.Combine(dir, FramesGz));

    /// <summary>A recording's folder is named by its start time (yyyyMMdd-HHmmss); one with a suffix
    /// (<see cref="PartialSuffix"/>, <see cref="DeletingSuffix"/>) is the archiver's, mid-way.</summary>
    public static bool IsRecording(string dir) =>
        !Path.GetFileName(dir).Contains('.', StringComparison.Ordinal) && (File.Exists(Path.Combine(dir, Frames)) || IsArchived(dir));

    /// <summary>Every recording, by name (its start time): the local folder's raw ones, then the archive's. A
    /// recording in both (archived, its raw copy not yet deleted) is read from the archive.</summary>
    public static List<string> Find(string? localDir, string? archiveDir)
    {
        var byName = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (localDir is not null && Directory.Exists(localDir))
        {
            foreach (string dir in Directory.EnumerateDirectories(localDir).Where(IsRecording).Take(MaxRecordings))
            {
                byName[Path.GetFileName(dir)] = dir;
            }
        }
        if (archiveDir is not null && Directory.Exists(archiveDir))
        {
            var deep = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = ArchiveDepth };
            foreach (string dir in Directory.EnumerateDirectories(archiveDir, "*", deep).Where(IsRecording).Take(MaxRecordings))
            {
                byName[Path.GetFileName(dir)] = dir;
            }
        }
        return [.. byName.Values.Take(MaxRecordings)];
    }

    /// <summary>The frame lines. A raw file is opened for shared reading: Soma may still be writing it.</summary>
    public static StreamReader OpenFrames(string dir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dir);
        if (IsArchived(dir))
        {
            var file = new FileStream(Path.Combine(dir, FramesGz), FileMode.Open, FileAccess.Read, FileShare.Read);
            return new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        }
        string raw = Path.Combine(dir, Frames);
        if (!File.Exists(raw))
        {
            throw new CorruptRecordingException($"no frames in {dir}");
        }
        return new StreamReader(new FileStream(raw, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
    }

    /// <summary>index.json's {tick: file}, checked: every key a tick.</summary>
    public static Dictionary<int, string> ParseIndex(string json, string where)
    {
        ArgumentNullException.ThrowIfNull(json);
        Dictionary<string, string> raw = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
            ?? throw new CorruptRecordingException($"empty YAML index in {where}");
        var index = new Dictionary<int, string>(raw.Count);
        foreach ((string tick, string fileName) in raw)
        {
            if (!int.TryParse(tick, NumberStyles.Integer, CultureInfo.InvariantCulture, out int key))
            {
                throw new CorruptRecordingException($"YAML index key is not a tick: '{tick}' in {where}");
            }
            index[key] = fileName;
        }
        return index;
    }
}

/// <summary>
/// One recording's session YAML, raw or archived. The archive is read front to back (frames ask for YAML in tick
/// order, the order it's stored in), so a recording's hundreds of YAML versions are never all in memory at once.
/// </summary>
internal sealed class YamlFiles : IDisposable
{
    /// <summary>Rule 2: entries read looking for one file (a long event has about a thousand).</summary>
    private const int MaxEntries = 100_000;

    private readonly string _dir;
    private readonly bool _archived;
    private Stream? _stream;
    private TarReader? _tar;

    public YamlFiles(string recordingDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingDir);
        _dir = recordingDir;
        _archived = RecordingFiles.IsArchived(recordingDir);
    }

    /// <summary>{tick: file}: which YAML takes effect at which tick.</summary>
    public Dictionary<int, string> ReadIndex()
    {
        if (!_archived)
        {
            string path = Path.Combine(_dir, RecordingFiles.YamlDir, RecordingFiles.Index);
            if (!File.Exists(path))
            {
                throw new CorruptRecordingException($"no YAML index at {path}");
            }
            return RecordingFiles.ParseIndex(File.ReadAllText(path), path);
        }
        return RecordingFiles.ParseIndex(Read(RecordingFiles.Index), _dir);
    }

    /// <summary>One file's text, read as cp1252 (<see cref="SessionInfoYaml.Readable"/> for the names).</summary>
    public string Read(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (!_archived)
        {
            return File.ReadAllText(Path.Combine(_dir, RecordingFiles.YamlDir, fileName), RecordingLoader.Cp1252);
        }
        return Find(fileName) ?? Find(fileName, fromStart: true)
            ?? throw new CorruptRecordingException($"no {fileName} in {Path.Combine(_dir, RecordingFiles.YamlTarGz)}");
    }

    /// <summary>Every YAML file (not the index) in stored order: tick order when archived, name order when raw.</summary>
    public IEnumerable<(string Name, string Text)> All()
    {
        if (!_archived)
        {
            string yamlDir = Path.Combine(_dir, RecordingFiles.YamlDir);
            if (!Directory.Exists(yamlDir))
            {
                yield break;
            }
            foreach (string file in Directory.GetFiles(yamlDir, "*.yaml").Order(StringComparer.Ordinal).Take(MaxEntries))
            {
                yield return (Path.GetFileName(file), File.ReadAllText(file, RecordingLoader.Cp1252));
            }
            yield break;
        }
        Open();
        for (int i = 0; i < MaxEntries && _tar!.GetNextEntry() is { } entry; i++)
        {
            if (entry.Name.EndsWith(".yaml", StringComparison.Ordinal))
            {
                yield return (entry.Name, Text(entry));
            }
        }
    }

    public void Dispose()
    {
        _tar?.Dispose();
        _stream?.Dispose();
    }

    /// <summary>Reads on from where the last file was found; null when the archive ends first.</summary>
    private string? Find(string fileName, bool fromStart = false)
    {
        if (_tar is null || fromStart)
        {
            Open();
        }
        for (int i = 0; i < MaxEntries && _tar!.GetNextEntry() is { } entry; i++)
        {
            if (entry.Name == fileName)
            {
                return Text(entry);
            }
        }
        return null;
    }

    private void Open()
    {
        Dispose();
        _stream = new GZipStream(
            new FileStream(Path.Combine(_dir, RecordingFiles.YamlTarGz), FileMode.Open, FileAccess.Read, FileShare.Read),
            CompressionMode.Decompress);
        _tar = new TarReader(_stream);
    }

    private static string Text(TarEntry entry)
    {
        if (entry.DataStream is null)
        {
            throw new CorruptRecordingException($"empty entry in the YAML archive: {entry.Name}");
        }
        using var reader = new StreamReader(entry.DataStream, RecordingLoader.Cp1252, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        return reader.ReadToEnd();
    }
}
