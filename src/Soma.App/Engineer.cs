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

    private readonly BlockingCollection<(string Text, double Speed)> _lines = new(MaxQueued);
    private readonly VoiceBank _voice;
    private readonly AudioOut _audio;
    private readonly Thread _thread;

    public Engineer(VoiceBank voice, AudioOut audio)
    {
        _voice = voice ?? throw new ArgumentNullException(nameof(voice));
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _thread = new Thread(Run) { IsBackground = true, Name = "engineer" };
        _thread.Start();
    }

    /// <summary>Queues a line; <paramref name="speed"/> 1 is Kokoro's normal pace.</summary>
    public void Say(string line, double speed = 1.0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(line);
        if (!_lines.TryAdd((line, speed)))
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
        foreach ((string line, double speed) in _lines.GetConsumingEnumerable())
        {
            try
            {
                SayNow(line, speed);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or NAudio.MmException)
            {
                Log.Error($"engineer line failed: {line}", e);
            }
        }
    }

    private void SayNow(string line, double speed)
    {
        byte[] wav = _voice.Synthesize(line, speed);
        for (int poll = 0; poll < MaxWaitPolls; poll++)
        {
            if (_audio.TryPlayEngineer(wav))
            {
                Log.Info($"engineer: {line.ReplaceLineEndings(" / ")}");
                return;
            }
            Thread.Sleep(PollMs);
        }
        Log.Info($"engineer line dropped after {MaxWaitPolls * PollMs} ms waiting: {line}");
    }
}
