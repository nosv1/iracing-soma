using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace Soma.App;

/// <summary>
/// The recorder's disk side: frame lines queued by the SDK thread, written by its own thread. A recording ends when the
/// next one starts, when <see cref="End"/> says so, or on closing; it's then marked finished (<see cref="FinishedFile"/>).
/// </summary>
internal sealed class FrameWriter : IDisposable
{
    /// <summary>Rule 3: frames waiting for the disk (60 s). A full queue drops frames, counted by the caller.</summary>
    private const int MaxQueued = 600;

    /// <summary>Lines between flushes: a hard kill loses at most this many frames.</summary>
    private const int FlushEvery = 10;

    /// <summary>Written into a recording once its last frame is on disk (12-11): races.db reads a finished recording at
    /// once, instead of waiting out <see cref="RaceDb.StillWriting"/> (his race wasn't read after a quick restart).</summary>
    public const string FinishedFile = "finished";

    /// <summary>A line; or a new folder with its file; or, with neither, the end of the recording.</summary>
    private readonly BlockingCollection<(string? Line, StreamWriter? Frames, string? Folder)> _items = new(MaxQueued);
    private readonly Action<string>? _finished;
    private readonly Thread _thread;

    /// <summary><paramref name="finished"/>: called (writer thread) with a recording's folder once it has ended and is
    /// marked finished; not on closing, when Soma is on its way out.</summary>
    public FrameWriter(Action<string>? finished)
    {
        _finished = finished;
        _thread = new Thread(WriteLoop) { IsBackground = false, Name = "recorder" };
        _thread.Start();
    }

    /// <summary>The next lines go to frames.txt in this folder; the recording before it has ended.</summary>
    public void Start(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var frames = new StreamWriter(Path.Combine(folder, RecordingFiles.Frames), append: false, new UTF8Encoding(false));
        _items.Add((null, frames, folder)); // blocks if full: a new folder must not be dropped
    }

    /// <summary>False when the disk is too far behind and the line was dropped, or the writer is closing.</summary>
    public bool TryWrite(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (Volatile.Read(ref _closing))
        {
            return false;
        }
        try
        {
            return _items.TryAdd((line, null, null));
        }
        catch (InvalidOperationException)
        {
            return false; // closed between the check and the add (12-13, 12-19: the iRacing loop's last frame at shutdown)
        }
    }

    /// <summary>Set as it closes: frames after that are dropped, not an error.</summary>
    private bool _closing;

    /// <summary>The recording is over: its last lines are written, then it's marked finished.</summary>
    public void End() => _items.Add((null, null, null)); // blocks if full, as Start does

    public void Dispose()
    {
        Volatile.Write(ref _closing, true);
        _items.CompleteAdding();
        if (!_thread.Join(TimeSpan.FromSeconds(10)))
        {
            Log.Info("recorder writer did not finish in 10 s");
        }
        _items.Dispose();
    }

    private void WriteLoop()
    {
        int sinceFlush = 0;
        StreamWriter? frames = null;
        string? folder = null;
        foreach ((string? line, StreamWriter? next, string? nextFolder) in _items.GetConsumingEnumerable())
        {
            if (line is null)
            {
                if (Close(frames, folder) && folder is not null)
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
        _ = Close(frames, folder); // logged when it fails; the next start falls back to the file's age
    }

    /// <summary>Flushes and marks a recording finished; false when there was none, or (logged) the mark can't be written.</summary>
    private static bool Close(StreamWriter? frames, string? folder)
    {
        frames?.Dispose();
        if (folder is null)
        {
            return false;
        }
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
}
