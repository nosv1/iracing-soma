using System.Collections.Concurrent;
using KokoroSharp;
using KokoroSharp.Core;
using Microsoft.ML.OnnxRuntime;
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

    /// <summary>The model renders go to; swapped for a fresh one after a render that didn't finish (<see cref="Reload"/>).</summary>
    private volatile KokoroWavSynthesizer _synth;
    private volatile SessionOptions _options;
    private readonly string _modelPath;
    private readonly int _threads;

    /// <summary>A render that takes longer than this is given up (01-01, his: "mission critical stuff": the engineer's thread
    /// sat on one render from 14:11 to the flag, and every line after it was dropped as the queue filled). A long line renders
    /// in about 3 s on this PC with iRacing open.</summary>
    public const int RenderLimitMs = 15_000;

    /// <summary>Rule 3: fresh models loaded in one run; a stuck one is left running, not disposed under its render.</summary>
    public const int MaxReloads = 3;

    private int _reloads;
    private int _reloading;
    private long _stuckAtMs = -1;

    /// <summary>Kokoro's threads (Ricard debrief A3, 12-23): ONNX's default is every core, and the frame drops sat on the
    /// renders (iRacing's main thread over budget, the GPU not full). Measured on this PC with iRacing open, one long line:
    /// all 16 3.0 s, 8 2.8, 4 2.9, 2 3.1, 2 pinned 3.0. Two costs 5 % and leaves iRacing the rest; a setting.</summary>
    public const int DefaultThreads = 2;

    /// <summary>Rule 3's bound: no more threads than a desktop has cores.</summary>
    public const int MaxThreads = 16;

    /// <summary>ONNX's options: <paramref name="threads"/> for one render (the caller's thread is one of them), and its
    /// workers kept on the last cores, away from where Windows puts iRacing first.</summary>
    internal static SessionOptions OptionsFor(int threads)
    {
        int cores = Environment.ProcessorCount;
        int n = Math.Clamp(threads, 1, Math.Min(MaxThreads, cores));
        var options = new SessionOptions { IntraOpNumThreads = n, InterOpNumThreads = 1 };
        if (n > 1)
        {
            // One group per worker (n - 1), 1-based logical processors: the last ones (shared with Whisper, LastCores).
            options.AddSessionConfigEntry("session.intra_op_thread_affinities",
                string.Join(';', LastCores.Of(n - 1).Select(c => (c + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))));
        }
        return options;
    }
    private readonly Lock _synthLock = new();
    private readonly string _cacheDir;
    private Dictionary<SpotterCall, byte[]> _spotterClips;
    /// <summary>The rejoin calls' phrases in the spotter voice (12-13, his: "pre-rendered and ready to go"), filled in
    /// the background on start and on a voice change, cached on disk like the spotter clips.</summary>
    private ConcurrentDictionary<string, byte[]> _phraseClips = new();
    /// <summary>The spotter voice and speed, for a phrase not rendered yet (boxed for Volatile).</summary>
    private object _spotter;

    /// <summary>The engineer's countdown lines, rendered ahead like the spotter's phrases (12-15); one voice and speed.</summary>
    private ConcurrentDictionary<string, byte[]> _countdownClips = new();

    /// <summary>Engineer lines rendered ahead of their moment (<see cref="Prepare"/>); one voice and speed.</summary>
    private readonly LinesAhead _ahead;

    /// <summary>Lines due now that are rendering, or waiting for their render.</summary>
    private int _dueNow;

    /// <summary>Rule 2: a background render waits at most this long for the lines due now (10 s).</summary>
    private const int MaxYieldPolls = 500, YieldPollMs = 20;

    /// <summary>Silence between an engineer line's sentences.</summary>
    private const int SentenceGapMs = 250;

    /// <summary>Silence between the phrases of one call.</summary>
    private const int PhraseGapMs = 120;

    /// <summary>Rule 3: phrases joined into one call.</summary>
    public const int MaxPhrases = 8;
    private KokoroVoice _engineerVoice;
    /// <summary>Engineer pace, times Kokoro's normal (12-09, a setting); boxed for Volatile.</summary>
    private object _engineerSpeed = 1.0;

    /// <summary>The speeds a voice can be set to (Kokoro sounds wrong much outside this).</summary>
    public const double MinSpeed = 0.7, MaxSpeed = 1.5;

    public VoiceBank(string modelPath, string spotterVoice, string engineerVoice, double spotterSpeed = 1.0, double engineerSpeed = 1.0,
        int threads = DefaultThreads)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelPath);
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("Kokoro model not found", modelPath);
        }
        _modelPath = modelPath;
        _threads = threads;
        _options = OptionsFor(threads);
        _synth = KokoroWavSynthesizer.LoadModel(modelPath, _options);
        _cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "soma", "clips");
        _spotterClips = RenderSpotterClips(Voice(spotterVoice), spotterSpeed);
        _spotter = (Voice(spotterVoice), spotterSpeed);
        RenderPhrasesInBackground();
        _engineerVoice = Voice(engineerVoice);
        _ahead = new LinesAhead(text => Render(text, Volatile.Read(ref _engineerVoice), (double)Volatile.Read(ref _engineerSpeed)), YieldToDue);
        SetEngineerSpeed(engineerSpeed); // renders the countdowns
    }

    /// <summary>English voices, for the settings page.</summary>
    public static IReadOnlyList<string> EnglishVoices() =>
        [.. KokoroVoiceManager.Voices
            .Select(v => v.Name)
            .Where(n => n.Length > 3 && (n[0] == 'a' || n[0] == 'b') && n[2] == '_')
            .Order(StringComparer.Ordinal)];

    public byte[] SpotterClip(SpotterCall call) => Volatile.Read(ref _spotterClips)[call];

    /// <summary>An engineer line as a WAV: its sentences from the fixed clips or rendered ahead where they are, else now.</summary>
    public byte[] Synthesize(string text, double speed = 1.0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (Math.Abs(speed - 1.0) >= 0.001) // the clips are at the voice's own pace
        {
            return RenderNow(text, Math.Clamp(speed * (double)Volatile.Read(ref _engineerSpeed), 0.5, 2.0));
        }
        return Join([.. LinesAhead.Parts(text).Select(Sentence)], SentenceGapMs);
    }

    private byte[] Sentence(string text)
    {
        if (Volatile.Read(ref _countdownClips).TryGetValue(text, out byte[]? clip))
        {
            return clip;
        }
        Interlocked.Increment(ref _dueNow); // the clips rendering in the background wait for this one
        try
        {
            if (_ahead.Take(text) is { } ready)
            {
                return ready;
            }
        }
        finally
        {
            Interlocked.Decrement(ref _dueNow);
        }
        byte[] now = RenderNow(text, (double)Volatile.Read(ref _engineerSpeed));
        _ahead.Keep(text, now); // the spotter may cut it off: said again at once
        return now;
    }

    /// <summary>A line due now, before any rendering ahead (at most the one already rendering is waited for).</summary>
    private byte[] RenderNow(string text, double pace)
    {
        Interlocked.Increment(ref _dueNow);
        try
        {
            return Render(text, Volatile.Read(ref _engineerVoice), pace);
        }
        finally
        {
            Interlocked.Decrement(ref _dueNow);
        }
    }

    /// <summary>Waits while a line due now is rendering; bounded, as rendering ahead is only ever late, not wrong.</summary>
    private void YieldToDue()
    {
        for (int poll = 0; poll < MaxYieldPolls && Volatile.Read(ref _dueNow) > 0; poll++)
        {
            Thread.Sleep(YieldPollMs);
        }
    }

    /// <summary>Starts rendering an engineer line that's known and not yet due (12-22: an incident line during its settle;
    /// 12-23: every held line), below normal priority; <see cref="Synthesize"/> takes it when it's said.</summary>
    public void Prepare(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        foreach (string part in LinesAhead.Parts(text).Where(p => !Volatile.Read(ref _countdownClips).ContainsKey(p)))
        {
            _ahead.Prepare(part);
        }
    }

    public void SetEngineerSpeed(double speed)
    {
        Volatile.Write(ref _engineerSpeed, Math.Clamp(double.IsFinite(speed) ? speed : 1.0, MinSpeed, MaxSpeed));
        RenderCountdownsInBackground();
    }

    private void RenderCountdownsInBackground()
    {
        var clips = new ConcurrentDictionary<string, byte[]>();
        Volatile.Write(ref _countdownClips, clips); // the old voice's clips go at once
        _ahead.Clear(); // and its lines ahead
        (KokoroVoice voice, double speed) = (Volatile.Read(ref _engineerVoice), (double)Volatile.Read(ref _engineerSpeed));
        var thread = new Thread(() =>
        {
            try
            {
                foreach (string phrase in CountdownPhrases.All())
                {
                    if (!ReferenceEquals(clips, Volatile.Read(ref _countdownClips)))
                    {
                        return; // the voice or speed changed: a new render has started
                    }
                    YieldToDue();
                    clips[phrase] = Clip(phrase, voice, speed);
                }
                Log.Info($"countdown clips ready: {clips.Count}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Log.Error("countdown clips not rendered; rendered when said", e);
            }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "countdown clips" };
        thread.Start();
    }

    /// <summary>A line in any voice (the settings page's preview).</summary>
    /// <summary>A line in any voice at a speed (the settings page's preview; 12-23, his: "i can set the speed, but can't
    /// preview the change": it played at normal speed only).</summary>
    public byte[] Preview(string text, string voiceName, double speed = 1.0) =>
        Render(text, Voice(voiceName), Math.Clamp(double.IsFinite(speed) ? speed : 1.0, MinSpeed, MaxSpeed));

    public void SetSpotterVoice(string voiceName, double speed = 1.0)
    {
        Dictionary<SpotterCall, byte[]> clips = RenderSpotterClips(Voice(voiceName), speed);
        Volatile.Write(ref _spotterClips, clips);
        Volatile.Write(ref _spotter, (Voice(voiceName), speed));
        Volatile.Write(ref _phraseClips, new ConcurrentDictionary<string, byte[]>());
        RenderPhrasesInBackground();
    }

    /// <summary>Phrases in the spotter voice as one WAV, a short gap between them. A phrase not rendered yet is
    /// rendered now (slow: only before the background render reaches it).</summary>
    public byte[] SpotterPhrases(IReadOnlyList<string> phrases)
    {
        ArgumentNullException.ThrowIfNull(phrases);
        ConcurrentDictionary<string, byte[]> clips = Volatile.Read(ref _phraseClips);
        return Join([.. phrases.Take(MaxPhrases).Select(phrase => clips.GetOrAdd(phrase, RenderPhrase))], PhraseGapMs);
    }

    /// <summary>Clips as one WAV, a gap between them.</summary>
    internal static byte[] Join(IReadOnlyList<byte[]> clips, int gapMs)
    {
        ArgumentNullException.ThrowIfNull(clips);
        ArgumentOutOfRangeException.ThrowIfNegative(gapMs);
        if (clips.Count == 1)
        {
            return clips[0];
        }
        using var output = new MemoryStream();
        using (var writer = new WaveFileWriter(output, KokoroFormat))
        {
            byte[] gap = new byte[KokoroFormat.SampleRate * gapMs / 1000 * KokoroFormat.BlockAlign]; // whole samples
            foreach (byte[] clip in clips)
            {
                if (writer.Length > 0)
                {
                    writer.Write(gap, 0, gap.Length);
                }
                using var reader = new WaveFileReader(new MemoryStream(clip));
                reader.CopyTo(writer);
            }
        }
        return output.ToArray();
    }

    private byte[] RenderPhrase(string phrase)
    {
        (KokoroVoice voice, double speed) = ((KokoroVoice, double))Volatile.Read(ref _spotter);
        return Clip(phrase, voice, speed);
    }

    /// <summary>A phrase's clip from disk, rendered the first time.</summary>
    private byte[] Clip(string phrase, KokoroVoice voice, double speed)
    {
        string file = Path.Combine(ClipDir(voice, speed), phrase.Replace(' ', '_') + ".wav");
        if (!File.Exists(file))
        {
            File.WriteAllBytes(file, Render(phrase, voice, Math.Clamp(double.IsFinite(speed) ? speed : 1.0, MinSpeed, MaxSpeed)));
        }
        return File.ReadAllBytes(file);
    }

    private void RenderPhrasesInBackground()
    {
        ConcurrentDictionary<string, byte[]> clips = Volatile.Read(ref _phraseClips);
        var thread = new Thread(() =>
        {
            try
            {
                foreach (string phrase in RejoinPhrases.All().Concat(PitExitPhrases.All()).Concat(PitOutPhrases.All()))
                {
                    if (!ReferenceEquals(clips, Volatile.Read(ref _phraseClips)))
                    {
                        return; // the voice changed: a new render has started
                    }
                    clips.GetOrAdd(phrase, RenderPhrase);
                }
                Log.Info($"spotter phrase clips ready: {clips.Count}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Log.Error("spotter phrase clips not rendered; rendered when first said", e);
            }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "phrase clips" };
        thread.Start();
    }

    public void SetEngineerVoice(string voiceName)
    {
        Volatile.Write(ref _engineerVoice, Voice(voiceName));
        RenderCountdownsInBackground();
    }

    public void Dispose()
    {
        _ahead.Dispose(); // before the voice it renders with
        _synth.Dispose();
        _options.Dispose();
    }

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
        string dir = ClipDir(voice, speed);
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

    /// <summary>A voice and speed's clip folder, made if missing.</summary>
    private string ClipDir(KokoroVoice voice, double speed)
    {
        speed = Math.Clamp(double.IsFinite(speed) ? speed : 1.0, MinSpeed, MaxSpeed);
        string folder = Math.Abs(speed - 1.0) < 0.001 ? voice.Name : $"{voice.Name}@{speed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
        string dir = Path.Combine(_cacheDir, folder);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private byte[] Render(string text, KokoroVoice voice, double speed = 1.0)
    {
        if (!double.IsFinite(speed) || speed < 0.5 || speed > 2.0)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "0.5 to 2");
        }
        string said = Pronunciation.For(text, british: voice.Name.StartsWith('b'));
        var config = new KokoroSharp.Processing.KokoroTTSPipelineConfig { Speed = (float)speed };
        byte[] pcm;
        lock (_synthLock)
        {
            WaitForReload();
            KokoroWavSynthesizer synth = _synth;
            if (!Deadline.Within(() => synth.Synthesize(said, voice, config), RenderLimitMs, ThreadPriority.BelowNormal, out byte[]? done))
            {
                Stuck(text);
                throw new RenderStuckException($"Kokoro didn't finish rendering: {text}");
            }
            pcm = done!;
        }
        return ToWav(pcm);
    }

    /// <summary>What the voice's trouble is, for the page; null when it renders.</summary>
    public string? Trouble => Volatile.Read(ref _stuckAtMs) is >= 0 and var at && Environment.TickCount64 - at < TroubleShownMs
        ? Volatile.Read(ref _reloading) == 1 ? "Engineer's voice stuck: loading it again" : "Engineer's voice was stuck: loaded again"
        : null;

    /// <summary>How long the page says it after the last stuck render.</summary>
    private const int TroubleShownMs = 120_000;

    /// <summary>Rule 2: a render waits at most this long for a fresh model loading (about 2 s).</summary>
    private const int MaxReloadPolls = 100, ReloadPollMs = 50;

    /// <summary>While a fresh model loads, the stuck one isn't used again.</summary>
    private void WaitForReload()
    {
        for (int poll = 0; poll < MaxReloadPolls && Volatile.Read(ref _reloading) == 1; poll++)
        {
            Thread.Sleep(ReloadPollMs);
        }
    }

    /// <summary>A render that didn't finish: logged, and a fresh model loaded off this thread to take the next ones.</summary>
    private void Stuck(string text)
    {
        Volatile.Write(ref _stuckAtMs, Environment.TickCount64);
        Log.Info($"voice: Kokoro didn't finish in {RenderLimitMs / 1000} s, line given up: {text.ReplaceLineEndings(" / ")}");
        if (Interlocked.Increment(ref _reloads) > MaxReloads)
        {
            Log.Info($"voice: {MaxReloads} reloads already this run; restart Soma if the engineer stays silent");
            return;
        }
        if (Interlocked.CompareExchange(ref _reloading, 1, 0) == 0)
        {
            _ = Task.Run(Reload); // failures are logged in Reload
        }
    }

    /// <summary>A fresh model for the renders from now on; the stuck one isn't disposed, its render may still be running.</summary>
    private void Reload()
    {
        SessionOptions options = OptionsFor(_threads);
        try
        {
            KokoroWavSynthesizer fresh = KokoroWavSynthesizer.LoadModel(_modelPath, options);
            // The stuck model and its options stay undisposed: its render may still be running (at most MaxReloads of them).
            _synth = fresh;
            _options = options;
            Log.Info("voice: Kokoro loaded again");
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or OnnxRuntimeException or OutOfMemoryException)
        {
            options.Dispose();
            Log.Error("voice: Kokoro not loaded again", e);
        }
        finally
        {
            Volatile.Write(ref _reloading, 0);
        }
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

/// <summary>A render Kokoro didn't finish within <see cref="VoiceBank.RenderLimitMs"/>: an InvalidOperationException, so every
/// place that renders already catches it and goes on (the engineer's next line, the next clip).</summary>
internal sealed class RenderStuckException : InvalidOperationException
{
    public RenderStuckException()
    {
    }

    public RenderStuckException(string message)
        : base(message)
    {
    }

    public RenderStuckException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Work given a deadline (01-01): it runs on its own thread, and the caller stops waiting at the limit. Work that never
/// finishes is left running: a native call can't be stopped from outside.</summary>
internal static class Deadline
{
    /// <summary>True with the result when <paramref name="work"/> finished within <paramref name="limitMs"/>; its exception, if
    /// it threw, is thrown here as it was.</summary>
    public static bool Within<T>(Func<T> work, int limitMs, ThreadPriority priority, out T? result)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limitMs);
        Task<T> run = Task.Factory.StartNew(() =>
        {
            Thread.CurrentThread.Priority = priority; // a render below normal, as on the threads that called it before (A3)
            return work();
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        if (!((IAsyncResult)run).AsyncWaitHandle.WaitOne(limitMs))
        {
            result = default;
            return false;
        }
        result = run.GetAwaiter().GetResult(); // its own exception, not an AggregateException
        return true;
    }
}
