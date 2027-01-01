using System.Collections.Concurrent;

namespace Soma.App;

/// <summary>Speaks engineer lines (caught call, flags) on its own thread, never over the spotter. A car coming up behind him
/// (A3, 12-30) has a thread of its own: its count waits for no engineer line, queued or rendering, and cuts off one playing.</summary>
internal sealed class Engineer : IDisposable
{
    /// <summary>Rule 3: lines waiting to be said. A full queue drops the new line; a caught
    /// call said a lap late is wrong anyway.</summary>
    private const int MaxQueued = 4;

    /// <summary>How long a line waits for the spotter to finish before it's dropped.</summary>
    private const int MaxWaitPolls = 100;
    private const int PollMs = 50;

    private readonly BlockingCollection<(string Text, double Speed, bool Retry, Action? OnCut)> _lines = new(MaxQueued);

    /// <summary>The counts of a car coming (<see cref="CallScheduler.IsCarComing"/>), said on their own thread. Rule 3: as the queue.</summary>
    private readonly BlockingCollection<(string Text, double Speed, bool Retry, Action? OnCut)> _coming = new(MaxQueued);
    private readonly VoiceBank _voice;
    private readonly AudioOut _audio;
    private readonly Thread _thread;
    private readonly Thread _comingThread;

    /// <summary>One line holding the engineer this long is logged and shown on the page (01-01, his: "mission critical": a race
    /// went silent from 14:11 and nothing said so). Above a render's limit, so a stuck render is told first, by the voice.</summary>
    public const int StuckMs = 20_000;

    private const int WatchEveryMs = 5_000;
    private readonly Timer _watch;

    /// <summary>The line the engineer's thread is on, the step, and since when (TickCount64); -1 when idle. Under the lock.</summary>
    private readonly Lock _busyLock = new();
    private string _busyLine = "";
    private string _busyStep = "";
    private long _busySinceMs = -1;
    private bool _busyTold;

    public Engineer(VoiceBank voice, AudioOut audio)
    {
        _voice = voice ?? throw new ArgumentNullException(nameof(voice));
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        // Below normal (A3, 12-23): a line rendered when it's said must not take a core from iRacing's main thread.
        _thread = new Thread(() => Run(_lines, Speaker.Engineer)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "engineer" };
        _comingThread = new Thread(() => Run(_coming, Speaker.CarComing)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "car coming" };
        _thread.Start();
        _comingThread.Start();
        _watch = new Timer(_ => Watch(), null, WatchEveryMs, WatchEveryMs);
    }

    /// <summary>What's wrong with the engineer's voice, for the page; null when it's speaking as it should.</summary>
    public string? Trouble
    {
        get
        {
            lock (_busyLock)
            {
                if (_busySinceMs >= 0 && Environment.TickCount64 - _busySinceMs >= StuckMs)
                {
                    return $"Engineer stuck {(Environment.TickCount64 - _busySinceMs) / 1000} s ({_busyStep}): restart Soma if it doesn't clear";
                }
            }
            return _voice.Trouble;
        }
    }

    /// <summary>Logs a line that has held the engineer past <see cref="StuckMs"/>, once a line.</summary>
    private void Watch()
    {
        string? told = null;
        lock (_busyLock)
        {
            if (_busySinceMs >= 0 && !_busyTold && Environment.TickCount64 - _busySinceMs >= StuckMs)
            {
                _busyTold = true;
                told = $"engineer stuck {(Environment.TickCount64 - _busySinceMs) / 1000} s at {_busyStep}: {_busyLine.ReplaceLineEndings(" / ")}";
            }
        }
        if (told is not null)
        {
            Log.Info(told);
        }
    }

    private void Busy(string line, string step)
    {
        lock (_busyLock)
        {
            if (_busySinceMs < 0 || line != _busyLine)
            {
                (_busySinceMs, _busyTold) = (Environment.TickCount64, false);
            }
            (_busyLine, _busyStep) = (line, step);
        }
    }

    private void Idle()
    {
        lock (_busyLock)
        {
            (_busySinceMs, _busyLine, _busyStep) = (-1, "", "");
        }
    }

    /// <summary>Queues a line; <paramref name="speed"/> 1 is Kokoro's normal pace. <paramref name="onCut"/>:
    /// what to do if it's cut off (lap calls move to the next spot, 12-09); null = say it again once, straight after.
    /// <paramref name="carComing"/>: a count of a car coming up behind him, said before any engineer line (A3, 12-30).</summary>
    public void Say(string line, double speed = 1.0, Action? onCut = null, bool carComing = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(line);
        bool queued;
        try
        {
            queued = (carComing ? _coming : _lines).TryAdd((line, speed, false, onCut));
        }
        catch (InvalidOperationException)
        {
            Log.Info($"engineer stopping, not said: {line}"); // a line from the frame loop as Soma closes (12-23, as Retry)
            return;
        }
        if (!queued)
        {
            Log.Info($"engineer queue full, dropped: {line}");
        }
    }

    public void Dispose()
    {
        _watch.Dispose();
        _lines.CompleteAdding();
        _coming.CompleteAdding();
        foreach (Thread thread in (Thread[])[_thread, _comingThread])
        {
            if (!thread.Join(TimeSpan.FromSeconds(5)))
            {
                Log.Info($"{thread.Name} thread did not stop in 5 s");
            }
        }
        _lines.Dispose();
        _coming.Dispose();
    }

    private void Run(BlockingCollection<(string Text, double Speed, bool Retry, Action? OnCut)> lines, Speaker from)
    {
        foreach ((string line, double speed, bool retry, Action? onCut) in lines.GetConsumingEnumerable())
        {
            try
            {
                SayNow(line, speed, retry, onCut, from);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or NAudio.MmException)
            {
                Log.Error($"engineer line failed: {line}", e);
            }
        }
    }

    private void Retry(string line, double speed, Speaker from, Speaker cutBy)
    {
        bool queued;
        try
        {
            queued = (from == Speaker.CarComing ? _coming : _lines).TryAdd((line, speed, true, null));
        }
        catch (InvalidOperationException)
        {
            queued = false; // shutting down
        }
        if (!queued)
        {
            Log.Info($"engineer cut off, not said again (queue full or stopping): {line}");
            return;
        }
        Log.Info($"engineer cut off by {AudioOut.Who(cutBy)}, saying it again: {line.ReplaceLineEndings(" / ")}");
    }

    private void SayNow(string line, double speed, bool retry, Action? cutOff, Speaker from)
    {
        try
        {
            SayWatched(line, speed, retry, cutOff, from);
        }
        finally
        {
            if (from == Speaker.Engineer)
            {
                Idle();
            }
        }
    }

    private void SayWatched(string line, double speed, bool retry, Action? cutOff, Speaker from)
    {
        long startMs = Environment.TickCount64;
        if (from == Speaker.Engineer)
        {
            Busy(line, "rendering");
        }
        byte[] wav = _voice.Synthesize(line, speed);
        if (from == Speaker.Engineer)
        {
            Busy(line, "waiting to play");
        }
        long renderMs = Environment.TickCount64 - startMs; // 12-09: lap calls played 3.5 s after the line
        // Cut off by the spotter (Chris, 12-08), or a car coming (12-30): said once more, after it; never a third time.
        Action<Speaker>? onCut = retry ? null : cutOff is not null
            ? by => { Log.Info($"engineer cut off by {AudioOut.Who(by)}, moved to the next spot: {line.ReplaceLineEndings(" / ")}"); cutOff(); }
            : by => Retry(line, speed, from, by);
        for (int poll = 0; poll < MaxWaitPolls; poll++)
        {
            if (_audio.TryPlayEngineer(wav, onCut, from))
            {
                Log.Info($"engineer: {line.ReplaceLineEndings(" / ")} (rendered in {renderMs} ms)");
                return;
            }
            Thread.Sleep(PollMs);
        }
        Log.Info($"engineer line dropped after {MaxWaitPolls * PollMs} ms waiting: {line}");
    }
}
