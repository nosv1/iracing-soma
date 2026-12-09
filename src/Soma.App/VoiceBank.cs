using KokoroSharp;
using KokoroSharp.Core;
using NAudio.Wave;

namespace Soma.App;

/// <summary>Kokoro voices. Spotter calls are rendered once per voice and cached on disk
/// (%LOCALAPPDATA%\soma\clips), so a restart is instant; engineer lines render on demand.
/// Voices change live: the new clips render in the background, then swap in whole.</summary>
internal sealed class VoiceBank : IDisposable
{
    /// <summary>Samples quieter than this (of 32768) count as silence when trimming clips.</summary>
    private const int SilenceThreshold = 300;

    private static readonly WaveFormat KokoroFormat = new(24000, 16, 1);

    private readonly KokoroWavSynthesizer _synth;
    private readonly Lock _synthLock = new();
    private readonly string _cacheDir;
    private Dictionary<SpotterCall, byte[]> _spotterClips;
    private KokoroVoice _engineerVoice;

    public VoiceBank(string modelPath, string spotterVoice, string engineerVoice)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelPath);
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("Kokoro model not found", modelPath);
        }
        _synth = KokoroWavSynthesizer.LoadModel(modelPath);
        _cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "soma", "clips");
        _spotterClips = RenderSpotterClips(Voice(spotterVoice));
        _engineerVoice = Voice(engineerVoice);
    }

    /// <summary>English voices, for the settings page.</summary>
    public static IReadOnlyList<string> EnglishVoices() =>
        [.. KokoroVoiceManager.Voices
            .Select(v => v.Name)
            .Where(n => n.Length > 3 && (n[0] == 'a' || n[0] == 'b') && n[2] == '_')
            .Order(StringComparer.Ordinal)];

    public byte[] SpotterClip(SpotterCall call) => Volatile.Read(ref _spotterClips)[call];

    /// <summary>An engineer line as a WAV.</summary>
    public byte[] Synthesize(string text, double speed = 1.0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        return Render(text, Volatile.Read(ref _engineerVoice), speed);
    }

    /// <summary>A line in any voice (the settings page's preview).</summary>
    public byte[] Preview(string text, string voiceName) => Render(text, Voice(voiceName));

    public void SetSpotterVoice(string voiceName)
    {
        Dictionary<SpotterCall, byte[]> clips = RenderSpotterClips(Voice(voiceName));
        Volatile.Write(ref _spotterClips, clips);
    }

    public void SetEngineerVoice(string voiceName) => Volatile.Write(ref _engineerVoice, Voice(voiceName));

    public void Dispose() => _synth.Dispose();

    private static KokoroVoice Voice(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return KokoroVoiceManager.GetVoice(name) ?? throw new ArgumentException($"no Kokoro voice '{name}'", nameof(name));
    }

    private Dictionary<SpotterCall, byte[]> RenderSpotterClips(KokoroVoice voice)
    {
        string dir = Path.Combine(_cacheDir, voice.Name);
        Directory.CreateDirectory(dir);
        var clips = new Dictionary<SpotterCall, byte[]>();
        foreach (SpotterCall call in Enum.GetValues<SpotterCall>())
        {
            string phrase = Spotter.Phrase(call);
            string file = Path.Combine(dir, phrase.Replace(' ', '_') + ".wav");
            if (!File.Exists(file))
            {
                File.WriteAllBytes(file, Render(phrase, voice));
            }
            clips[call] = File.ReadAllBytes(file);
        }
        return clips;
    }

    private byte[] Render(string text, KokoroVoice voice, double speed = 1.0)
    {
        if (!double.IsFinite(speed) || speed < 0.5 || speed > 2.0)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "0.5 to 2");
        }
        byte[] pcm;
        lock (_synthLock)
        {
            pcm = _synth.Synthesize(text, voice, new KokoroSharp.Processing.KokoroTTSPipelineConfig { Speed = (float)speed });
        }
        return ToWav(pcm);
    }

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
