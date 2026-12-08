using System.Globalization;

namespace Soma.App;

/// <summary>Console log with wall-clock time.</summary>
internal static class Log
{
    public static void Info(string message) =>
        Console.WriteLine($"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {message}");

    public static void Error(string message, Exception e) =>
        Console.Error.WriteLine(
            $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} ERROR {message}: {e.GetType().Name}: {e.Message}");
}
