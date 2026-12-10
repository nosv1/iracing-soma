using NAudio.Dsp;
using NAudio.Wave;

namespace Soma.App;

/// <summary>Team-radio sound on a mono voice: band-limited to 300–3000 Hz, a little drive,
/// and a burst of squelch static before and after. <c>amount</c> 0 = clean voice, 1 = full radio
/// (dry and wet mixed in between); <c>squelch</c> 0 = none, 1 = loud, on its own dial.
/// Both 0 passes the voice through untouched.</summary>
internal sealed class RadioEffect : ISampleProvider
{
    private const float LowCutHz = 300f;
    private const float HighCutHz = 3000f;
    private const float Q = 0.707f;
    private const double SquelchInS = 0.05;
    private const double SquelchOutS = 0.09;
    private const float SquelchLevel = 0.18f;
    private const float HissLevel = 0.012f;

    private readonly ISampleProvider _source;
    private readonly float _amount;
    private readonly float _squelch;
    private readonly float _drive;
    private readonly BiQuadFilter[] _filters;
    private uint _noise = 5317; // xorshift state: static for the ear, not security
    private int _squelchInLeft;
    private int _squelchOutLeft;
    private bool _sourceDone;

    public RadioEffect(ISampleProvider source, double amount, double squelch)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.WaveFormat.Channels != 1)
        {
            throw new ArgumentException("mono only", nameof(source));
        }
        _source = source;
        _amount = (float)Math.Clamp(double.IsFinite(amount) ? amount : 0, 0, 1);
        _squelch = (float)Math.Clamp(double.IsFinite(squelch) ? squelch : 0, 0, 1);
        _drive = 1f + 5f * _amount;
        float rate = source.WaveFormat.SampleRate;
        _filters =
        [
            BiQuadFilter.HighPassFilter(rate, LowCutHz, Q), BiQuadFilter.HighPassFilter(rate, LowCutHz, Q),
            BiQuadFilter.LowPassFilter(rate, HighCutHz, Q), BiQuadFilter.LowPassFilter(rate, HighCutHz, Q),
        ];
        bool on = _squelch > 0;
        _squelchInLeft = on ? (int)(SquelchInS * rate) : 0;
        _squelchOutLeft = on ? (int)(SquelchOutS * rate) : 0;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (offset < 0 || count < 0 || offset + count > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        if (_amount <= 0 && _squelch <= 0)
        {
            return _source.Read(buffer, offset, count);
        }
        int written = 0;
        // Squelch in, then the voice, then squelch out: each pass fills what it can, three at most.
        written += Squelch(buffer, offset + written, count - written, ref _squelchInLeft);
        if (!_sourceDone && written < count)
        {
            int read = _source.Read(buffer, offset + written, count - written);
            if (_amount > 0)
            {
                Shape(buffer, offset + written, read);
            }
            written += read;
            _sourceDone = read == 0;
        }
        if (_sourceDone && written < count)
        {
            written += Squelch(buffer, offset + written, count - written, ref _squelchOutLeft);
        }
        return written;
    }

    private void Shape(float[] buffer, int offset, int count)
    {
        float norm = MathF.Tanh(_drive);
        for (int i = offset; i < offset + count; i++)
        {
            float dry = buffer[i];
            float wet = dry;
            foreach (BiQuadFilter f in _filters)
            {
                wet = f.Transform(wet);
            }
            wet = MathF.Tanh(wet * _drive) / norm + Hiss(HissLevel);
            buffer[i] = dry * (1 - _amount) + wet * _amount;
        }
    }

    private int Squelch(float[] buffer, int offset, int count, ref int left)
    {
        int n = Math.Min(count, left);
        for (int i = 0; i < n; i++)
        {
            float fade = (float)(left - i) / (left + 1);
            buffer[offset + i] = Hiss(SquelchLevel * _squelch) * (0.4f + 0.6f * fade);
        }
        left -= n;
        return n;
    }

    private float Hiss(float level)
    {
        _noise ^= _noise << 13;
        _noise ^= _noise >> 17;
        _noise ^= _noise << 5;
        return level * (_noise / (float)uint.MaxValue * 2 - 1);
    }
}
