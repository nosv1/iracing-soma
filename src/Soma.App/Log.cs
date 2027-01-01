using System.Globalization;

namespace Soma.App;

/// <summary>Log with wall-clock time: to the console, and to logs/&lt;start time&gt;.log once
/// <see cref="OpenFile"/> has run. One file per run, capped at <see cref="MaxFileLines"/>.</summary>
internal static class Log
{
    public const int MaxFileLines = 200_000;

    private static readonly Lock Gate = new();
    private static StreamWriter? _file;
    private static StreamWriter? _mirror;
    private static string? _filePath;
    private static int _fileLines;

    /// <summary>Starts writing to a new file in <paramref name="folder"/>. Returns its path.</summary>
    public static string OpenFile(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log");
        lock (Gate)
        {
            if (_file is not null)
            {
                throw new InvalidOperationException("log file already open");
            }
            _file = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
            _filePath = path;
        }
        return path;
    }

    /// <summary>From now on also write to <paramref name="path"/>, which starts with a copy of the
    /// log so far (the recording's own copy of its run), until <see cref="EndMirror"/>. One mirror at a time.</summary>
    public static void Mirror(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        lock (Gate)
        {
            if (_mirror is not null || _filePath is null)
            {
                return;
            }
            using (var source = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                source.CopyTo(target);
            }
            _mirror = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        }
    }

    /// <summary>Closes the recording's copy: an open file keeps its folder from being archived (12-16).</summary>
    public static void EndMirror()
    {
        lock (Gate)
        {
            _mirror?.Dispose();
            _mirror = null;
        }
    }

    public static void CloseFile()
    {
        lock (Gate)
        {
            _file?.Dispose();
            _file = null;
            _mirror?.Dispose();
            _mirror = null;
        }
    }

    /// <summary>Set on a thread whose lines aren't the live run's (a pit wall replay, 12-30): each of its lines starts with it, so a
    /// replay built during a race can't be read as the race in its log or the recording's copy.</summary>
    [ThreadStatic]
    private static string? _threadTag;

    public static string? ThreadTag
    {
        get => _threadTag;
        set => _threadTag = value;
    }

    public static void Info(string message) => Write(Console.Out, message);

    public static void Error(string message, Exception e) =>
        Write(Console.Error, $"ERROR {message}: {e.GetType().Name}: {e.Message}");

    private static void Write(TextWriter console, string message)
    {
        string line = $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {(_threadTag is { } tag ? tag + ": " : "")}{message}";
        console.WriteLine(line);
        lock (Gate)
        {
            if (_file is null || _fileLines >= MaxFileLines)
            {
                return;
            }
            _fileLines++;
            string text = _fileLines == MaxFileLines ? $"{line}\n(log cap of {MaxFileLines} lines reached)" : line;
            _file.WriteLine(text);
            _mirror?.WriteLine(text);
        }
    }
}
