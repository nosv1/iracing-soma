using System.Collections.Concurrent;

namespace Soma.App;

/// <summary>Speaks engineer lines (caught call, flags) on its own thread, never over the spotter.</summary>
internal sealed class Engineer : IDisposable
{
    /// <summary>Rule 3: lines waiting to be said. A full queue drops the new line; a caught
    /// call said a lap late is wrong anyway.</summary>
    private const int MaxQueued = 4;

    /// <summary>How long a line waits for the spotter to finish before it's dropped.</summary>
    private const int MaxWaitPolls = 100;
    private const int PollMs = 50;

    private readonly BlockingCollection<(string Text, double Speed, bool Retry, Action? OnCut)> _lines = new(MaxQueued);
    private readonly VoiceBank _voice;
    private readonly AudioOut _audio;
    private readonly Thread _thread;

    public Engineer(VoiceBank voice, AudioOut audio)
    {
        _voice = voice ?? throw new ArgumentNullException(nameof(voice));
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        // Below normal (A3, 12-23): a line rendered when it's said must not take a core from iRacing's main thread.
        _thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "engineer" };
        _thread.Start();
    }

    /// <summary>Queues a line; <paramref name="speed"/> 1 is Kokoro's normal pace. <paramref name="onCut"/>:
    /// what to do if the spotter cuts it off (lap calls move to the next spot, 12-09); null = say it
    /// again once, straight after the spotter.</summary>
    public void Say(string line, double speed = 1.0, Action? onCut = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(line);
        bool queued;
        try
        {
            queued = _lines.TryAdd((line, speed, false, onCut));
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
        _lines.CompleteAdding();
        if (!_thread.Join(TimeSpan.FromSeconds(5)))
        {
            Log.Info("engineer thread did not stop in 5 s");
        }
        _lines.Dispose();
    }

    private void Run()
    {
        foreach ((string line, double speed, bool retry, Action? onCut) in _lines.GetConsumingEnumerable())
        {
            try
            {
                SayNow(line, speed, retry, onCut);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or NAudio.MmException)
            {
                Log.Error($"engineer line failed: {line}", e);
            }
        }
    }

    private void Retry(string line, double speed)
    {
        bool queued;
        try
        {
            queued = _lines.TryAdd((line, speed, true, null));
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
        Log.Info($"engineer cut off by the spotter, saying it again: {line.ReplaceLineEndings(" / ")}");
    }

    private void SayNow(string line, double speed, bool retry, Action? cutOff)
    {
        long startMs = Environment.TickCount64;
        byte[] wav = _voice.Synthesize(line, speed);
        long renderMs = Environment.TickCount64 - startMs; // 12-09: lap calls played 3.5 s after the line
        // Cut off by the spotter (Chris, 12-08): said once more, after the spotter; never a third time.
        Action? onCut = retry ? null : cutOff is not null
            ? () => { Log.Info($"engineer cut off by the spotter, moved to the next spot: {line.ReplaceLineEndings(" / ")}"); cutOff(); }
            : () => Retry(line, speed);
        for (int poll = 0; poll < MaxWaitPolls; poll++)
        {
            if (_audio.TryPlayEngineer(wav, onCut))
            {
                Log.Info($"engineer: {line.ReplaceLineEndings(" / ")} (rendered in {renderMs} ms)");
                return;
            }
            Thread.Sleep(PollMs);
        }
        Log.Info($"engineer line dropped after {MaxWaitPolls * PollMs} ms waiting: {line}");
    }
}
