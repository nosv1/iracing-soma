using System.Collections.Concurrent;

namespace Soma.App;

/// <summary>Speaks engineer lines (caught call, flags) on its own thread, never over the spotter. A car coming up behind him
/// (A3, 12-30) has a thread of its own: its count waits for no engineer line, queued or rendering, and cuts off one playing.</summary>
internal sealed class Engineer : IDisposable
{
    /// <summary>Rule 3: lines waiting to be said. A full queue drops the new line; a caught
    /// call said a lap late is wrong anyway.</summary>
    private const int MaxQueued = 4;

    /// <summary>How long a line waits for someone else (the spotter, a car coming) to finish before it's dropped. Its own voice's
    /// line before it doesn't count (01-01: a 6 s gap call dropped the "Say again" after it; 83 lines dropped so in 12 days).</summary>
    internal const int MaxWaitPolls = 100;
    internal const int PollMs = 50;

    /// <summary>Rule 2: the most any line waits, an answer to his question included (his, 01-01: "requests need to never get thrown
    /// away"); two minutes with something else on the air all along means the audio is broken.</summary>
    private const int MaxPolls = 120_000 / PollMs;

    /// <summary>Rule 3: answers to his questions waiting; they go before any other engineer line.</summary>
    private const int MaxAsked = 8;

    private readonly BlockingCollection<Line> _lines = new(MaxQueued);

    /// <summary>Answers to his questions (<see cref="Say"/>'s asked), said first and never given up on.</summary>
    private readonly BlockingCollection<Line> _asked = new(MaxAsked);

    /// <summary>The counts of a car coming (<see cref="CallScheduler.IsCarComing"/>), said on their own thread. Rule 3: as the queue.</summary>
    private readonly BlockingCollection<Line> _coming = new(MaxQueued);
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
        _thread = new Thread(() => Run([_asked, _lines], Speaker.Engineer)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "engineer" };
        _comingThread = new Thread(() => Run([_coming], Speaker.CarComing)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "car coming" };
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
    /// <paramref name="carComing"/>: a count of a car coming up behind him, said before any engineer line (A3, 12-30).
    /// <paramref name="asked"/>: the answer to his question (01-01), said before any other engineer line and never dropped.</summary>
    public void Say(string line, double speed = 1.0, Action? onCut = null, bool carComing = false, bool asked = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(line);
        bool queued;
        try
        {
            queued = (carComing ? _coming : asked ? _asked : _lines).TryAdd(new Line(line, speed, false, onCut, asked));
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
        _asked.CompleteAdding();
        _coming.CompleteAdding();
        foreach (Thread thread in (Thread[])[_thread, _comingThread])
        {
            if (!thread.Join(TimeSpan.FromSeconds(5)))
            {
                Log.Info($"{thread.Name} thread did not stop in 5 s");
            }
        }
        _lines.Dispose();
        _asked.Dispose();
        _coming.Dispose();
    }

    /// <summary>Says lines until the queues close; the first queue with a line goes first (the answers to his questions).</summary>
    private void Run(BlockingCollection<Line>[] queues, Speaker from)
    {
        while (BlockingCollection<Line>.TryTakeFromAny(queues, out Line? next, Timeout.Infinite) >= 0 && next is { } line)
        {
            try
            {
                SayNow(line, from);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or NAudio.MmException)
            {
                Log.Error($"engineer line failed: {line.Text}", e);
            }
        }
    }

    private void Retry(Line line, Speaker from, Speaker cutBy)
    {
        bool queued;
        try
        {
            queued = (from == Speaker.CarComing ? _coming : line.Asked ? _asked : _lines).TryAdd(line with { Retry = true, OnCut = null });
        }
        catch (InvalidOperationException)
        {
            queued = false; // shutting down
        }
        if (!queued)
        {
            Log.Info($"engineer cut off, not said again (queue full or stopping): {line.Text}");
            return;
        }
        Log.Info($"engineer cut off by {AudioOut.Who(cutBy)}, saying it again: {line.Text.ReplaceLineEndings(" / ")}");
    }

    private void SayNow(Line line, Speaker from)
    {
        try
        {
            SayWatched(line, from);
        }
        finally
        {
            if (from == Speaker.Engineer)
            {
                Idle();
            }
        }
    }

    private void SayWatched(Line said, Speaker from)
    {
        (string line, double speed, bool retry, Action? cutOff, bool asked) = said;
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
            : by => Retry(said, from, by);
        int blocked = 0;
        for (int poll = 0; poll < MaxPolls; poll++)
        {
            if (_audio.TryPlayEngineer(wav, onCut, from))
            {
                Log.Info($"engineer: {line.ReplaceLineEndings(" / ")} (rendered in {renderMs} ms{(poll > 0 ? $", waited {poll * PollMs} ms" : "")})");
                return;
            }
            blocked = Held(blocked, _audio.IsPlayingFrom(from));
            if (GivesUp(asked, blocked))
            {
                Log.Info($"engineer line dropped after {MaxWaitPolls * PollMs} ms held by another voice: {line}");
                return;
            }
            Thread.Sleep(PollMs);
        }
        Log.Info($"engineer line dropped after {MaxPolls * PollMs} ms waiting{(asked ? ", an answer: the audio is stuck" : "")}: {line}");
    }

    /// <summary>How long a line has waited, in polls: only time held by someone else counts, never its own voice's line before it.</summary>
    internal static int Held(int blocked, bool ownVoicePlaying) => ownVoicePlaying ? blocked : blocked + 1;

    /// <summary>A line is given up after <see cref="MaxWaitPolls"/> polls held by another voice; an answer to his question never is.</summary>
    internal static bool GivesUp(bool asked, int blocked) => !asked && blocked >= MaxWaitPolls;
}

/// <summary>A line to say: its words, Kokoro's pace, whether it's the repeat after a cut-off, what a cut-off does (null: said
/// again once), and whether it answers his question.</summary>
internal sealed record Line(string Text, double Speed, bool Retry, Action? OnCut, bool Asked);
