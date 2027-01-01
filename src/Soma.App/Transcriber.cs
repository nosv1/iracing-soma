using System.Collections.Concurrent;
using System.Diagnostics;

namespace Soma.App;

/// <summary>What the hearing thread needs: where the model is, how many threads (the question threads setting),
/// the prompt for this session (<see cref="WhisperPrompt"/>), and what to do with a clip's words and how long they took.</summary>
internal sealed record TranscriberInputs(string ModelPath, int Threads, Func<string> Prompt, Action<QuestionClip, string, long> Heard);

/// <summary>Hears his question clips (12-30): Whisper on a thread of its own at the lowest priority (his, 01-01: below Kokoro, whose
/// lines are due at a spot), kept with its workers on the CPU's last cores, as Kokoro is (<see cref="LastCores"/>), so iRacing keeps the rest. The model is fetched if it's
/// missing (<see cref="WhisperModel"/>), loaded once and kept; one clip at a time, in the order asked. No model: voice requests
/// are off, said in the log and on the page, and the clips are still saved.</summary>
internal sealed class Transcriber : IDisposable
{
    /// <summary>Where the model is kept, from the repo root: beside Kokoro's.</summary>
    public const string ModelFolder = "voices";

    /// <summary>Rule 3: clips waiting to be heard. A full queue drops the newest (logged): he's asking faster than Soma hears.</summary>
    public const int MaxWaiting = 4;

    /// <summary>Whisper's threads by default (his, 01-01): 1.7 s a clip on his 9800X3D, sim closed (3.1 s on 2, 0.9 s on 8).</summary>
    public const int DefaultThreads = 4;

    /// <summary>Whisper's workers' priority, as its own thread's: under Kokoro's below-normal, so a question never holds up a call.</summary>
    public const ThreadPriorityLevel WorkerPriority = ThreadPriorityLevel.Lowest;

    /// <summary>A second of silence heard once at start, so Whisper's workers exist (and are moved to the last cores) before his
    /// first question.</summary>
    private static readonly float[] WarmUp = new float[WhisperEar.Rate];

    /// <summary>The last logical processors Whisper's threads are kept on: two each, so a thread has a whole core on a CPU that
    /// runs two a core. His 9800X3D (8 cores, 16 threads), iRacing closed, 12-30: 2 threads on the last 2 logical processors
    /// (one core) took 7.3 s a clip, on the last 4 (two cores) 4.4 s.</summary>
    public static int CoresFor(int threads) => Math.Clamp(threads * 2, 1, Environment.ProcessorCount);

    /// <summary>Whisper as Soma runs it: on the last cores, flash attention on (a quarter faster on his clips, the same words, 12-30).</summary>
    public static WhisperEar Ear(string modelPath, int threads) => WhisperEar.Load(modelPath, threads, CoresFor(threads), flashAttention: true);

    private readonly TranscriberInputs _inputs;
    private readonly BlockingCollection<QuestionClip> _clips = new(MaxWaiting);
    private readonly Thread _thread;
    private string _status = "starting";
    private int _ready;

    public Transcriber(TranscriberInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputs.ModelPath);
        _inputs = inputs;
        _thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "whisper" };
        _thread.Start();
    }

    /// <summary>Voice requests on or off, and why, for the page and the clip's line in What Soma said.</summary>
    public string Status => Volatile.Read(ref _status);

    /// <summary>The model is loaded: clips are heard.</summary>
    public bool Ready => Volatile.Read(ref _ready) == 1;

    /// <summary>A clip to hear, after the ones waiting; false (logged) when the queue is full or the model isn't there.</summary>
    public bool Hear(QuestionClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (!Ready)
        {
            return false;
        }
        bool queued;
        try
        {
            queued = _clips.TryAdd(clip);
        }
        catch (InvalidOperationException)
        {
            queued = false; // Soma closing
        }
        if (!queued)
        {
            Log.Info($"whisper: {MaxWaiting} clips waiting, not heard: {clip.WavPath}");
        }
        return queued;
    }

    public void Dispose()
    {
        _clips.CompleteAdding();
        if (!_thread.Join(TimeSpan.FromSeconds(5)))
        {
            Log.Info("whisper thread did not stop in 5 s"); // mid-download or mid-clip: a background thread, gone with Soma
            return;
        }
        _clips.Dispose();
    }

    private void Say(string status)
    {
        Volatile.Write(ref _status, status);
        Log.Info($"whisper: {status}");
    }

    private void Run()
    {
        if (!WhisperModel.IsThere(_inputs.ModelPath) && Fetched() is { } failed)
        {
            Say($"voice requests off: no model ({failed}); restart Soma to try again");
            return;
        }
        using WhisperEar? ear = Loaded();
        if (ear is null)
        {
            return;
        }
        foreach (QuestionClip clip in _clips.GetConsumingEnumerable())
        {
            var timer = Stopwatch.StartNew();
            try
            {
                string text = ear.Transcribe(WhisperEar.Samples(clip.Audio), _inputs.Prompt());
                _inputs.Heard(clip, text, timer.ElapsedMilliseconds);
            }
            catch (Exception e) when (e is Whisper.net.WhisperProcessingException or ArgumentException or InvalidOperationException or IOException)
            {
                Log.Error($"whisper: {clip.WavPath} not heard", e);
            }
        }
    }

    /// <summary>The model fetched once (264 MB); null when it came, else why not.</summary>
    private string? Fetched()
    {
        Say($"downloading the model ({WhisperModel.Bytes / 1_000_000} MB) to {_inputs.ModelPath}");
        var timer = Stopwatch.StartNew();
        string? failed = WhisperModel.Download(_inputs.ModelPath, p => Volatile.Write(ref _status, $"downloading the model: {p} %"));
        if (failed is null)
        {
            Log.Info($"whisper: model downloaded in {timer.Elapsed.TotalSeconds:0} s, size and SHA-256 checked");
        }
        return failed;
    }

    /// <summary>The model loaded and heard once (the warm-up); null (said why) when it won't load.</summary>
    private WhisperEar? Loaded()
    {
        var timer = Stopwatch.StartNew();
        WhisperEar? ear = null;
        try
        {
            ear = Ear(_inputs.ModelPath, _inputs.Threads);
            long loadMs = timer.ElapsedMilliseconds;
            _ = ear.Transcribe(WarmUp, "");
            Interlocked.Exchange(ref _ready, 1);
            Say($"ready: small.en (q8) on {_inputs.Threads} threads, the last {CoresFor(_inputs.Threads)} logical processors (loaded in {loadMs} ms, first clip {timer.ElapsedMilliseconds - loadMs} ms)");
            WhisperEar loaded = ear;
            ear = null;
            return loaded;
        }
        catch (Exception e) when (e is Whisper.net.WhisperModelLoadException or Whisper.net.WhisperProcessingException or DllNotFoundException
            or BadImageFormatException or IOException or InvalidOperationException)
        {
            Log.Error("whisper: model not loaded", e);
            Say($"voice requests off: the model won't load ({e.Message})");
            return null;
        }
        finally
        {
            ear?.Dispose(); // only when it failed after loading
        }
    }
}
