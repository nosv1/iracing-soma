using NAudio.Wave;

namespace Soma.App;

/// <summary>Kokoro clips peak around 0.5 of full scale: raise each to <see cref="TargetPeak"/>
/// so the volume dial starts from a loud, even level.</summary>
internal static class Loudness
{
    public const float TargetPeak = 0.9f;
    private const float MaxGain = 4f;
    private const int MaxBlocks = 100_000; // 4096-sample blocks: ~4.6 h at 24 kHz, far past any call

    /// <summary>Gain that brings the clip's peak to <see cref="TargetPeak"/>; the reader is rewound.</summary>
    public static float NormalizeGain(WaveFileReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ISampleProvider samples = reader.ToSampleProvider();
        float[] buffer = new float[4096];
        float peak = 0;
        int read = samples.Read(buffer, 0, buffer.Length);
        for (int block = 0; read > 0 && block < MaxBlocks; block++)
        {
            for (int i = 0; i < read; i++)
            {
                peak = Math.Max(peak, Math.Abs(buffer[i]));
            }
            read = samples.Read(buffer, 0, buffer.Length);
        }
        reader.Position = 0;
        return peak > 0 ? Math.Min(TargetPeak / peak, MaxGain) : 1f;
    }
}

/// <summary>Soft limiter: untouched below <see cref="Knee"/>, rounded off above so a voice
/// turned past 100% gets louder without hard clipping. Never exceeds 1.</summary>
internal sealed class SoftLimiter(ISampleProvider source) : ISampleProvider
{
    public const float Knee = 0.8f;
    private readonly ISampleProvider _source = source ?? throw new ArgumentNullException(nameof(source));

    public WaveFormat WaveFormat => _source.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        int read = _source.Read(buffer, offset, count);
        for (int i = offset; i < offset + read; i++)
        {
            buffer[i] = Limit(buffer[i]);
        }
        return read;
    }

    public static float Limit(float x)
    {
        float a = Math.Abs(x);
        return a <= Knee ? x : Math.Sign(x) * (Knee + (1 - Knee) * MathF.Tanh((a - Knee) / (1 - Knee)));
    }
}
