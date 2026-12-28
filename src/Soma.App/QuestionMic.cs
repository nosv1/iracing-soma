using System.Globalization;
using NAudio.Wave;

namespace Soma.App;

/// <summary>What the question mic needs: the wheel, the key from the settings, where clips go (the recording's folder, else
/// <paramref name="LooseFolder"/>), the mic picked on the page, and what to do when a clip is saved.</summary>
internal sealed record QuestionMicInputs(WheelInput Wheel, Func<IReadOnlyCollection<WheelButton>> Key, Func<string?> Recording, string LooseFolder)
{
    /// <summary>The mic's name as Windows lists it (<see cref="QuestionMic.Names"/>); empty for Windows' default.</summary>
    public Func<string> Mic { get; init; } = () => "";

    /// <summary>A clip saved, its length in seconds: a blip, so he knows it was heard, and a line in the chat.</summary>
    public Action<double> Saved { get; init; } = _ => { };
}

/// <summary>Questions to Soma, first only recorded (his, 12-27: "we won't write any answers yet, just a crap shoot of audio
/// to process"). The mic runs all the time; holding the question key on the wheel records a clip, from half a second
/// before the key to 0.3 s after it, at most 20 s, saved as a 16 kHz mono WAV (Whisper's own format) in the recording's
/// questions folder, with a line in the log. The mic is the one picked on the page (his, 12-27: the Quest's in VR), looked
/// for every 5 s: it exists only while Link runs, so Windows' default listens until it's there.</summary>
internal sealed class QuestionMic : IDisposable
{
    public const string Folder = "questions";
    public const int Rate = 16_000;
    /// <summary>Most mics listed: Windows' own list, rarely past a handful.</summary>
    public const int MaxMics = 16;
    private const int BytesPerSecond = Rate * 2;
    private const double PrerollS = 0.5;
    private const double TailS = 0.3;
    private const double MaxClipS = 20;
    private const int FollowMs = 5000;

    private readonly QuestionMicInputs _inputs;
    private readonly Lock _lock = new();
    private readonly Timer _follow;
    private readonly ClipBuffer _clip = new((int)(PrerollS * BytesPerSecond), (int)(MaxClipS * BytesPerSecond), (int)(TailS * BytesPerSecond));
    private WaveInEvent? _mic;
    private string? _openName; // the mic listening: "" Windows' default, null none
    private string? _logged; // the last thing said in the log about which mic, so a wait isn't logged every 5 s
    private int _following;
    private bool _disposed;
    private bool _wasHeld;
    private long _pageHeldAtMs = -1; // when the chat's mic button went down; -1 up
    private DateTime _pressedAt;

    private QuestionMic(QuestionMicInputs inputs)
    {
        _inputs = inputs;
        _follow = new Timer(_ => Follow(), null, FollowMs, FollowMs);
    }

    /// <summary>Listening from now on, on the picked mic or Windows' default; a mic that won't open is tried again.</summary>
    public static QuestionMic Start(QuestionMicInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputs.LooseFolder);
        var mic = new QuestionMic(inputs);
        mic.Follow();
        return mic;
    }

    /// <summary>The chat's mic button (his, 12-27), held or let go: a second question key, for the desk.</summary>
    public void Hold(bool down) => Interlocked.Exchange(ref _pageHeldAtMs, down ? Environment.TickCount64 : -1);

    /// <summary>Windows' recording devices, by name (cut to 31 characters by Windows).</summary>
    public static List<string> Names()
    {
        try
        {
            return [.. Enumerable.Range(0, Math.Min(WaveInEvent.DeviceCount, MaxMics)).Select(i => WaveInEvent.GetCapabilities(i).ProductName)];
        }
        catch (NAudio.MmException e)
        {
            Log.Error("mics not listed", e);
            return [];
        }
    }

    public void Dispose()
    {
        WaveInEvent? last;
        lock (_lock)
        {
            _disposed = true; // a pass of the timer already running opens nothing now
            last = _mic;
            _mic = null;
        }
        _follow.Dispose();
        Stop(last);
        last?.Dispose();
    }

    /// <summary>Every 5 s, on the timer: the mic picked if it's there, else Windows' default.</summary>
    private void Follow()
    {
        if (Interlocked.Exchange(ref _following, 1) == 1)
        {
            return; // the last pass is still opening a mic
        }
        try
        {
            string wanted = _inputs.Mic();
            int index = wanted.Length == 0 ? -1 : Names().IndexOf(wanted);
            string target = index >= 0 ? wanted : "";
            Say(wanted.Length > 0 && index < 0 ? $"{wanted} isn't there yet: Windows' default until it is" : null);
            lock (_lock)
            {
                if (_openName == target)
                {
                    return;
                }
            }
            Open(index, target);
        }
        finally
        {
            Volatile.Write(ref _following, 0);
        }
    }

    private void Open(int device, string name)
    {
        WaveInEvent? next = new() { DeviceNumber = device, WaveFormat = new WaveFormat(Rate, 16, 1), BufferMilliseconds = 20 }; // -1: Windows' default
        WaveInEvent? old = null;
        bool listening = false;
        try
        {
            next.DataAvailable += OnAudio;
            next.RecordingStopped += OnStopped;
            next.StartRecording();
            lock (_lock)
            {
                if (!_disposed) // Soma closing: this one goes too, in finally
                {
                    old = _mic;
                    _mic = next;
                    _openName = name;
                    next = null;
                    listening = true;
                }
            }
        }
        catch (NAudio.MmException e)
        {
            Say($"{Shown(name)} won't open ({e.Message}): tried again in 5 s");
        }
        finally
        {
            Stop(next); // not taken: it failed, or Soma is closing
            next?.Dispose();
        }
        Stop(old);
        old?.Dispose();
        if (listening)
        {
            Say($"listening on {Shown(name)}");
        }
    }

    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        lock (_lock)
        {
            if (sender == _mic)
            {
                _openName = null; // gone (Link stopped): the next pass opens what's there
            }
        }
        if (e.Exception is { } failed)
        {
            Log.Error("question mic stopped", failed);
        }
    }

    /// <summary>On the mic's thread, every 20 ms: the key read here too, so the clip's edges and its audio share one clock.</summary>
    private void OnAudio(object? sender, WaveInEventArgs e)
    {
        lock (_lock)
        {
            if (sender != _mic)
            {
                return; // the mic being replaced
            }
            long at = Interlocked.Read(ref _pageHeldAtMs);
            bool page = at >= 0 && Environment.TickCount64 - at <= MaxClipS * 1000; // a let-go lost on the way: up after the longest clip
            bool held = page || Chord.IsHeld(_inputs.Key(), _inputs.Wheel.Held);
            if (held && !_wasHeld)
            {
                _clip.Start();
                _pressedAt = DateTime.Now;
                Log.Info(page ? "question key down (the chat's mic button)" : "question key down");
            }
            else if (!held && _wasHeld)
            {
                _clip.Release();
            }
            _wasHeld = held;
            if (_clip.Write(e.Buffer.AsSpan(0, e.BytesRecorded)) is { } done)
            {
                Save(done);
            }
        }
    }

    private void Save(byte[] audio)
    {
        string folder = _inputs.Recording() is { } recording ? Path.Combine(recording, Folder) : _inputs.LooseFolder;
        string path = Path.Combine(folder, _pressedAt.ToString("yyyyMMdd-HHmmss.fff", CultureInfo.InvariantCulture) + ".wav");
        double seconds = audio.Length / (double)BytesPerSecond;
        try
        {
            Directory.CreateDirectory(folder);
            using (var writer = new WaveFileWriter(path, new WaveFormat(Rate, 16, 1)))
            {
                writer.Write(audio, 0, audio.Length);
            }
            Log.Info($"question clip: {path} ({seconds:0.0} s, {Shown(_openName ?? "")})");
            _inputs.Saved(seconds);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            Log.Error($"question clip not saved: {path}", x);
        }
    }

    /// <summary>A line about the mic, only when it's news.</summary>
    private void Say(string? line)
    {
        if (line is null || line == _logged)
        {
            return;
        }
        _logged = line;
        Log.Info($"question mic: {line}");
    }

    private static string Shown(string name) => name.Length == 0 ? "Windows' default mic" : name;

    /// <summary>Unhooked and stopped; the caller disposes it.</summary>
    private void Stop(WaveInEvent? mic)
    {
        if (mic is null)
        {
            return;
        }
        mic.DataAvailable -= OnAudio;
        mic.RecordingStopped -= OnStopped;
        try
        {
            mic.StopRecording();
        }
        catch (NAudio.MmException e)
        {
            Log.Error("question mic not stopped cleanly", e);
        }
    }
}
