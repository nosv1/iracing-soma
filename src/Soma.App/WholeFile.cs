namespace Soma.App;

/// <summary>Writes a file whole or not at all, for whoever is reading it: beside it first, then renamed over it. Windows refuses the
/// rename while something has the file open (a virus scan, OneDrive), so it's tried again; the race history's re-read ended
/// there unseen (12-25), as "access denied" isn't an <see cref="IOException"/>. Here it is one.</summary>
internal static class WholeFile
{
    /// <summary>Rule 2. Short: a race's results are saved from the live loop.</summary>
    private const int Tries = 4, WaitMs = 15;

    /// <param name="wait">What to do between tries; the tests let go of the file there.</param>
    public static void Write(string path, string text, Action? wait = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(text);
        string temp = path + ".tmp";
        for (int i = 1; i <= Tries; i++)
        {
            try
            {
                File.WriteAllText(temp, text);
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (i == Tries)
                {
                    throw new IOException($"not written after {Tries} tries: {path}", e);
                }
                (wait ?? (static () => Thread.Sleep(WaitMs)))();
            }
        }
    }
}
