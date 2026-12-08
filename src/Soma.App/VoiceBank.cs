using KokoroSharp;
using KokoroSharp.Core;
using NAudio.Wave;

namespace Soma.App;

/// <summary>Kokoro voice: spotter calls rendered once at startup, engineer lines on demand.</summary>
internal sealed class VoiceBank : IDisposable
{
    /// <summary>Samples quieter than this (of 32768) count as silence when trimming clips.</summary>
    private const int SilenceThreshold = 300;

    private static readonly WaveFormat KokoroFormat = new(24000, 16, 1);

    private readonly KokoroWavSynthesizer _synth;
    private readonly KokoroVoice _voice;
    private readonly Dictionary<SpotterCall, byte[]> _spotterClips = [];

    public VoiceBank(string modelPath, string voiceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(voiceName);
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("Kokoro model not found", modelPath);
        }
        _synth = KokoroWavSynthesizer.LoadModel(modelPath);
        _voice = KokoroVoiceManager.GetVoice(voiceName)
            ?? throw new ArgumentException($"no Kokoro voice '{voiceName}'", nameof(voiceName));
        foreach (SpotterCall call in Enum.GetValues<SpotterCall>())
        {
            _spotterClips[call] = ToWav(_synth.Synthesize(Spotter.Phrase(call), _voice));
        }
    }

    public byte[] SpotterClip(SpotterCall call) => _spotterClips[call];

    /// <summary>An engineer line as a WAV (silence trimmed like the spotter's).</summary>
    public byte[] Synthesize(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        return ToWav(_synth.Synthesize(text, _voice));
    }

    public void Dispose() => _synth.Dispose();

    /// <summary>Kokoro returns raw PCM: 24 kHz, 16-bit, mono (checked against its own
    /// SaveAudioToFile output, 12-08). Wraps it as a WAV with leading and trailing
    /// silence cut, since leading silence is pure latency.</summary>
    private static byte[] ToWav(byte[] pcm)
    {
        int samples = pcm.Length / 2;
        int first = 0;
        while (first < samples && Math.Abs((int)BitConverter.ToInt16(pcm, first * 2)) < SilenceThreshold)
        {
            first++;
        }
        int last = samples - 1;
        while (last > first && Math.Abs((int)BitConverter.ToInt16(pcm, last * 2)) < SilenceThreshold)
        {
            last--;
        }
        using var output = new MemoryStream();
        using (var writer = new WaveFileWriter(output, KokoroFormat))
        {
            if (samples > 0)
            {
                writer.Write(pcm, first * 2, (last - first + 1) * 2);
            }
        }
        return output.ToArray();
    }
}
