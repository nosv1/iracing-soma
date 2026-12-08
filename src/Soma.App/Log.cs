using System.Globalization;

namespace Soma.App;

/// <summary>Log with wall-clock time: to the console, and to logs/&lt;start time&gt;.log once
/// <see cref="OpenFile"/> has run. One file per run, capped at <see cref="MaxFileLines"/>.</summary>
internal static class Log
{
    public const int MaxFileLines = 200_000;

    private static readonly Lock Gate = new();
    private static StreamWriter? _file;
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
            _file = new StreamWriter(path, append: true) { AutoFlush = true };
        }
        return path;
    }

    public static void CloseFile()
    {
        lock (Gate)
        {
            _file?.Dispose();
            _file = null;
        }
    }

    public static void Info(string message) => Write(Console.Out, message);

    public static void Error(string message, Exception e) =>
        Write(Console.Error, $"ERROR {message}: {e.GetType().Name}: {e.Message}");

    private static void Write(TextWriter console, string message)
    {
        string line = $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {message}";
        console.WriteLine(line);
        lock (Gate)
        {
            if (_file is null || _fileLines >= MaxFileLines)
            {
                return;
            }
            _fileLines++;
            _file.WriteLine(_fileLines == MaxFileLines ? $"{line}\n(log cap of {MaxFileLines} lines reached)" : line);
        }
    }
}
