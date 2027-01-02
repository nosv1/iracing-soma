using NAudio.Wave;

namespace Soma.App;

/// <summary>Who a line playing is from: the spotter, the engineer, or the engineer's count of a car coming up behind (A3, 12-30).</summary>
internal enum Speaker { Spotter, Engineer, CarComing }

/// <summary>One output device. The spotter cuts off whatever is playing (Chris, 12-08); a car coming cuts off an engineer
/// line (A3, 12-30); the engineer only starts when nothing is playing.</summary>
internal sealed class AudioOut : IDisposable
{
    /// <summary>Whether a line from <paramref name="next"/> stops one from <paramref name="playing"/>: the spotter stops anything,
    /// a car coming stops an engineer line but not the spotter or another count (his, Motegi 12-29: "Lapping cars got delayed until
    /// after the radio call"), an engineer line stops nothing.</summary>
    public static bool Cuts(Speaker playing, Speaker next) =>
        next == Speaker.Spotter || (next == Speaker.CarComing && playing == Speaker.Engineer);

    /// <summary>Who cut a line off, as the log says it.</summary>
    public static string Who(Speaker cutBy) => cutBy == Speaker.Spotter ? "the spotter" : "a car coming";

    /// <summary>Kept low: a spotter call late by the default 300 ms is late.</summary>
    private const int LatencyMs = 80;

    private readonly Lock _lock = new();
    private WaveOutEvent? _output;
    private WaveFileReader? _reader;
    private Action<Speaker>? _onEngineerCut; // set while an engineer line plays: told who cut it
    private Speaker _speaking; // who the line playing is from
    private double _radioAmount;
    private double _squelch;
    private double _volume = 1;

    /// <summary>Radio effect for calls started from now on: 0 clean, 1 full (settings page dial).</summary>
    public double RadioAmount
    {
        get { lock (_lock) { return _radioAmount; } }
        set { lock (_lock) { _radioAmount = Math.Clamp(double.IsFinite(value) ? value : 0, 0, 1); } }
    }

    /// <summary>Overall volume for calls from now on: 0 silent, 1 normal, 2 louder (limited).</summary>
    public double Volume
    {
        get { lock (_lock) { return _volume; } }
        set { lock (_lock) { _volume = Math.Clamp(double.IsFinite(value) ? value : 1, 0, 2); } }
    }

    /// <summary>Squelch static at the start and end of calls from now on: 0 none, 1 loud.</summary>
    public double Squelch
    {
        get { lock (_lock) { return _squelch; } }
        set { lock (_lock) { _squelch = Math.Clamp(double.IsFinite(value) ? value : 0, 0, 1); } }
    }

    /// <summary>A line from <paramref name="who"/> is playing.</summary>
    public bool IsPlayingFrom(Speaker who)
    {
        lock (_lock)
        {
            return _output is { PlaybackState: PlaybackState.Playing } && _speaking == who;
        }
    }

    public bool IsPlaying
    {
        get
        {
            lock (_lock)
            {
                return _output is { PlaybackState: PlaybackState.Playing };
            }
        }
    }

    /// <summary>A short silent clip: through the radio chain it is just the squelch, a key-up.
    /// Silent if the squelch dial is at 0.</summary>
    public static byte[] KeyUpClip()
    {
        const int rate = 24_000;
        using var memory = new MemoryStream();
        using (var writer = new WaveFileWriter(memory, new WaveFormat(rate, 16, 1)))
        {
            writer.Write(new byte[rate / 10 * 2], 0, rate / 10 * 2); // 0.1 s of silence
        }
        return memory.ToArray();
    }

    /// <summary>The grid alarm (Chris, 12-12): three short 1 kHz beeps, 0.1 s on, 0.06 s off, near full scale. Not a
    /// voice: he's tuned out the calls by then.</summary>
    public static byte[] AlarmClip() => Tones(0.8, (1000, 100), (0, 60), (1000, 100), (0, 60), (1000, 100), (0, 60));

    /// <summary>A question clip saved (12-27): two quiet rising pips, so he knows it was heard.</summary>
    public static byte[] QuestionSavedClip() => Tones(0.3, (660, 60), (0, 30), (990, 80));

    /// <summary>Tones in a row at 24 kHz: each (Hz, ms), 0 Hz is silence; <paramref name="level"/> of full scale. One
    /// phase over the whole clip, so the tones join without clicks.</summary>
    private static byte[] Tones(double level, params (int Hz, int Ms)[] parts)
    {
        const int rate = 24_000;
        var samples = new short[parts.Sum(p => rate * p.Ms / 1000)];
        int at = 0;
        foreach ((int hz, int ms) in parts)
        {
            for (int end = at + rate * ms / 1000; at < end; at++)
            {
                samples[at] = hz > 0 ? (short)(Math.Sin(2 * Math.PI * hz * at / rate) * short.MaxValue * level) : (short)0;
            }
        }
        var bytes = new byte[samples.Length * 2];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        using var memory = new MemoryStream();
        using (var writer = new WaveFileWriter(memory, new WaveFormat(rate, 16, 1)))
        {
            writer.Write(bytes, 0, bytes.Length);
        }
        return memory.ToArray();
    }

    /// <summary>A spotter line that can wait ("Still there"): not over the engineer. False when he's talking (12-25, Michigan: half of
    /// what cut the engineer off was "Still there", which he knew).</summary>
    public bool TryPlaySpotter(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        lock (_lock)
        {
            if (_output is { PlaybackState: PlaybackState.Playing } && _onEngineerCut is not null)
            {
                return false;
            }
        }
        PlaySpotter(wav);
        return true;
    }

    public void PlaySpotter(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        _ = TryPlay(wav, Speaker.Spotter, null);
    }

    /// <summary>False if something is playing that <paramref name="from"/> doesn't cut (<see cref="Cuts"/>); the caller waits and
    /// tries again. <paramref name="onCut"/> runs, told who, if this line is cut off.</summary>
    public bool TryPlayEngineer(byte[] wav, Action<Speaker>? onCut = null, Speaker from = Speaker.Engineer)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (from == Speaker.Spotter)
        {
            throw new ArgumentOutOfRangeException(nameof(from), from, "the spotter plays with PlaySpotter");
        }
        return TryPlay(wav, from, onCut);
    }

    private bool TryPlay(byte[] wav, Speaker from, Action<Speaker>? onCut)
    {
        lock (_lock)
        {
            bool playing = _output is { PlaybackState: PlaybackState.Playing };
            if (playing && !Cuts(_speaking, from))
            {
                return false;
            }
            Action<Speaker>? cut = playing ? _onEngineerCut : null;
            StopLocked();
            StartLocked(wav);
            (_speaking, _onEngineerCut) = (from, onCut);
            cut?.Invoke(from); // only queues the retry: safe under the lock
            return true;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            StopLocked();
        }
    }

    private void StartLocked(byte[] wav)
    {
        _reader = new WaveFileReader(new MemoryStream(wav, writable: false));
        _output = new WaveOutEvent { DesiredLatency = LatencyMs, NumberOfBuffers = 2 };
        // Even level first, then the radio, then the dial (up to 200%), then the limiter.
        var level = new NAudio.Wave.SampleProviders.VolumeSampleProvider(_reader.ToSampleProvider())
        {
            Volume = Loudness.NormalizeGain(_reader),
        };
        var radio = new RadioEffect(level, _radioAmount, _squelch);
        var dial = new NAudio.Wave.SampleProviders.VolumeSampleProvider(radio) { Volume = (float)_volume };
        _output.Init(new SoftLimiter(dial));
        _output.Play();
    }

    private void StopLocked()
    {
        _onEngineerCut = null;
        _output?.Stop();
        _output?.Dispose();
        _output = null;
        _reader?.Dispose();
        _reader = null;
    }
}
