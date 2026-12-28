using System.Globalization;
using NAudio.Wave;

namespace Soma.App;

/// <summary>What the question mic needs: the wheel, the key from the settings, where clips go (the recording's folder, else
/// <paramref name="LooseFolder"/>), and what to do when one is saved (a blip, so he knows it was heard).</summary>
internal sealed record QuestionMicInputs(WheelInput Wheel, Func<IReadOnlyCollection<WheelButton>> Key, Func<string?> Recording, string LooseFolder)
{
    public Action Saved { get; init; } = () => { };
}

/// <summary>Questions to Soma, first only recorded (his, 12-27: "we won't write any answers yet, just a crap shoot of audio
/// to process"). The mic (Windows' default recording device) runs all the time; holding the question key on the wheel
/// records a clip, from half a second before the key to 0.3 s after it, at most 20 s, saved as a 16 kHz mono WAV
/// (Whisper's own format) in the recording's questions folder, with a line in the log.</summary>
internal sealed class QuestionMic : IDisposable
{
    public const string Folder = "questions";
    public const int Rate = 16_000;
    private const int BytesPerSecond = Rate * 2;
    private const double PrerollS = 0.5;
    private const double TailS = 0.3;
    private const double MaxClipS = 20;

    private readonly QuestionMicInputs _inputs;
    private readonly WaveInEvent _mic;
    private readonly ClipBuffer _clip = new((int)(PrerollS * BytesPerSecond), (int)(MaxClipS * BytesPerSecond), (int)(TailS * BytesPerSecond));
    private bool _wasHeld;
    private DateTime _pressedAt;

    private QuestionMic(QuestionMicInputs inputs)
    {
        _inputs = inputs;
        _mic = new WaveInEvent { DeviceNumber = -1, WaveFormat = new WaveFormat(Rate, 16, 1), BufferMilliseconds = 20 }; // -1: Windows' default mic
        _mic.DataAvailable += OnAudio;
        _mic.RecordingStopped += (_, e) =>
        {
            if (e.Exception is { } failed)
            {
                Log.Error("question mic stopped", failed);
            }
        };
    }

    /// <summary>The mic listening, or null (logged) when there's none to open.</summary>
    public static QuestionMic? TryStart(QuestionMicInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputs.LooseFolder);
        var mic = new QuestionMic(inputs);
        try
        {
            mic._mic.StartRecording();
        }
        catch (NAudio.MmException e)
        {
            mic.Dispose();
            Log.Error("question mic not opened: no clips this run", e);
            return null;
        }
        Log.Info($"question mic: listening on Windows' default recording device (all: {Mics()})");
        return mic;
    }

    /// <summary>The recording devices' names, for the log: which one the clips came from is the first thing to check.</summary>
    private static string Mics()
    {
        try
        {
            return string.Join(", ", Enumerable.Range(0, Math.Min(WaveInEvent.DeviceCount, 16)).Select(i => WaveInEvent.GetCapabilities(i).ProductName));
        }
        catch (NAudio.MmException e)
        {
            return $"not listed: {e.Message}";
        }
    }

    public void Dispose()
    {
        _mic.DataAvailable -= OnAudio;
        _mic.StopRecording();
        _mic.Dispose();
    }

    /// <summary>On the mic's thread, every 20 ms: the key read here too, so the clip's edges and its audio share one clock.</summary>
    private void OnAudio(object? sender, WaveInEventArgs e)
    {
        bool held = Chord.IsHeld(_inputs.Key(), _inputs.Wheel.Held);
        if (held && !_wasHeld)
        {
            _clip.Start();
            _pressedAt = DateTime.Now;
            Log.Info("question key down");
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

    private void Save(byte[] audio)
    {
        string folder = _inputs.Recording() is { } recording ? Path.Combine(recording, Folder) : _inputs.LooseFolder;
        string path = Path.Combine(folder, _pressedAt.ToString("yyyyMMdd-HHmmss.fff", CultureInfo.InvariantCulture) + ".wav");
        try
        {
            Directory.CreateDirectory(folder);
            using (var writer = new WaveFileWriter(path, _mic.WaveFormat))
            {
                writer.Write(audio, 0, audio.Length);
            }
            Log.Info($"question clip: {path} ({audio.Length / (double)BytesPerSecond:0.0} s)");
            _inputs.Saved();
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            Log.Error($"question clip not saved: {path}", x);
        }
    }
}
