using NAudio.Wave;

namespace Soma.App;

/// <summary>One output device. The spotter cuts off whatever is playing (Chris, 12-08);
/// the engineer only starts when nothing is playing.</summary>
internal sealed class AudioOut : IDisposable
{
    /// <summary>Kept low: a spotter call late by the default 300 ms is late.</summary>
    private const int LatencyMs = 80;

    private readonly Lock _lock = new();
    private WaveOutEvent? _output;
    private WaveFileReader? _reader;
    private double _radioAmount;
    private double _squelch;

    /// <summary>Radio effect for calls started from now on: 0 clean, 1 full (settings page dial).</summary>
    public double RadioAmount
    {
        get { lock (_lock) { return _radioAmount; } }
        set { lock (_lock) { _radioAmount = Math.Clamp(double.IsFinite(value) ? value : 0, 0, 1); } }
    }

    /// <summary>Squelch static at the start and end of calls from now on: 0 none, 1 loud.</summary>
    public double Squelch
    {
        get { lock (_lock) { return _squelch; } }
        set { lock (_lock) { _squelch = Math.Clamp(double.IsFinite(value) ? value : 0, 0, 1); } }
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

    public void PlaySpotter(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        lock (_lock)
        {
            StopLocked();
            StartLocked(wav);
        }
    }

    /// <summary>False if something is playing; the caller waits and tries again.</summary>
    public bool TryPlayEngineer(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        lock (_lock)
        {
            if (_output is { PlaybackState: PlaybackState.Playing })
            {
                return false;
            }
            StopLocked();
            StartLocked(wav);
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
        _output.Init(new RadioEffect(_reader.ToSampleProvider(), _radioAmount, _squelch));
        _output.Play();
    }

    private void StopLocked()
    {
        _output?.Stop();
        _output?.Dispose();
        _output = null;
        _reader?.Dispose();
        _reader = null;
    }
}
