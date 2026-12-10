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
    /// <summary>Engineer pace, times Kokoro's normal (12-09, a setting); boxed for Volatile.</summary>
    private object _engineerSpeed = 1.0;

    /// <summary>The speeds a voice can be set to (Kokoro sounds wrong much outside this).</summary>
    public const double MinSpeed = 0.7, MaxSpeed = 1.5;

    public VoiceBank(string modelPath, string spotterVoice, string engineerVoice, double spotterSpeed = 1.0, double engineerSpeed = 1.0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelPath);
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("Kokoro model not found", modelPath);
        }
        _synth = KokoroWavSynthesizer.LoadModel(modelPath);
        _cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "soma", "clips");
        _spotterClips = RenderSpotterClips(Voice(spotterVoice), spotterSpeed);
        _engineerVoice = Voice(engineerVoice);
        SetEngineerSpeed(engineerSpeed);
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
        double pace = Math.Clamp(speed * (double)Volatile.Read(ref _engineerSpeed), 0.5, 2.0);
        return Render(text, Volatile.Read(ref _engineerVoice), pace);
    }

    public void SetEngineerSpeed(double speed) =>
        Volatile.Write(ref _engineerSpeed, Math.Clamp(double.IsFinite(speed) ? speed : 1.0, MinSpeed, MaxSpeed));

    /// <summary>A line in any voice (the settings page's preview).</summary>
    public byte[] Preview(string text, string voiceName) => Render(text, Voice(voiceName));

    public void SetSpotterVoice(string voiceName, double speed = 1.0)
    {
        Dictionary<SpotterCall, byte[]> clips = RenderSpotterClips(Voice(voiceName), speed);
        Volatile.Write(ref _spotterClips, clips);
    }

    public void SetEngineerVoice(string voiceName) => Volatile.Write(ref _engineerVoice, Voice(voiceName));

    public void Dispose() => _synth.Dispose();

    private static KokoroVoice Voice(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return KokoroVoiceManager.GetVoice(name) ?? throw new ArgumentException($"no Kokoro voice '{name}'", nameof(name));
    }

    /// <summary>Cached per voice and speed: normal speed keeps the voice's own folder (clips from
    /// before speeds existed), other speeds get their own.</summary>
    private Dictionary<SpotterCall, byte[]> RenderSpotterClips(KokoroVoice voice, double speed)
    {
        speed = Math.Clamp(double.IsFinite(speed) ? speed : 1.0, MinSpeed, MaxSpeed);
        string folder = Math.Abs(speed - 1.0) < 0.001 ? voice.Name : $"{voice.Name}@{speed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
        string dir = Path.Combine(_cacheDir, folder);
        Directory.CreateDirectory(dir);
        var clips = new Dictionary<SpotterCall, byte[]>();
        foreach (SpotterCall call in Enum.GetValues<SpotterCall>())
        {
            string phrase = Spotter.Phrase(call);
            string file = Path.Combine(dir, phrase.Replace(' ', '_') + ".wav");
            if (!File.Exists(file))
            {
                File.WriteAllBytes(file, Render(phrase, voice, speed));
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
