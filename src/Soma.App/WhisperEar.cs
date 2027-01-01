using System.Diagnostics;
using Whisper.net;

namespace Soma.App;

/// <summary>Whisper (whisper.cpp through Whisper.net) with the small.en model, loaded once and kept (his pick from the trials,
/// voice-trials.md: small, primed, heard 6 of 7 clips). One clip at a time, from the thread that loaded it.</summary>
internal sealed class WhisperEar : IDisposable
{
    /// <summary>Whisper's own rate: the question mic records at it (<see cref="QuestionMic.Rate"/>).</summary>
    public const int Rate = 16_000;

    /// <summary>Rule 3: the longest clip read, as the mic caps them (20 s) with room to spare.</summary>
    public const int MaxSamples = 30 * Rate;

    /// <summary>Rule 3: the segments of one clip read (a 20 s clip is one or two), and processors kept (a session's prompt each).</summary>
    private const int MaxSegments = 16, MaxProcessors = 4;

    private readonly WhisperFactory _factory;
    private readonly int _threads;
    /// <summary>The last logical processors it's kept on; 0: wherever Windows puts it.</summary>
    private readonly int _cores;
    private readonly Dictionary<string, WhisperProcessor> _processors = new(StringComparer.Ordinal);
    private readonly System.Text.StringBuilder _words = new();
    private int _segments;
    private bool _callerPinned;
    private int _workersPinned;

    private WhisperEar(WhisperFactory factory, int threads, int cores)
    {
        _factory = factory;
        _threads = threads;
        _cores = cores;
    }

    /// <summary>Whisper's worker threads moved to the last cores (its threads less the caller, once they exist).</summary>
    public int WorkersPinned => _workersPinned;

    /// <summary>The model at <paramref name="modelPath"/>, transcribing on <paramref name="threads"/> threads; with
    /// <paramref name="lastCores"/> above 0, the calling thread and Whisper's workers kept on that many of the CPU's last logical
    /// processors (<see cref="LastCores"/>).</summary>
    /// <remarks>The encoder reads Whisper's whole 30 s whatever the clip: cut to the clip's length (whisper.cpp's audio context),
    /// his Michigan clips looped ("Car behind. Car behind. ...") and took longer, not shorter (12-30).</remarks>
    public static WhisperEar Load(string modelPath, int threads, int lastCores, bool flashAttention = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelPath);
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("Whisper model not found", modelPath);
        }
        WhisperFactory factory = WhisperFactory.FromPath(modelPath, new WhisperFactoryOptions { UseFlashAttention = flashAttention });
        return new WhisperEar(factory, Math.Clamp(threads, 1, VoiceBank.MaxThreads), Math.Clamp(lastCores, 0, VoiceBank.MaxThreads));
    }

    /// <summary>A clip's words, primed with <paramref name="prompt"/> (his phrases, the session's drivers); "" for none.</summary>
    public string Transcribe(float[] samples, string prompt)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(prompt);
        if (samples.Length == 0 || samples.Length > MaxSamples)
        {
            throw new ArgumentException($"a clip of {samples.Length} samples (at most {MaxSamples})", nameof(samples));
        }
        WhisperProcessor processor = ProcessorFor(prompt);
        _words.Clear();
        _segments = 0;
        if (_cores > 0 && !_callerPinned)
        {
            _callerPinned = LastCores.PinThisThread(_cores);
        }
        WorkerWatch? watch = _cores > 0 && _workersPinned < _threads - 1 ? WorkerWatch.Start() : null;
        processor.Process(samples); // the segments arrive in Heard, on this thread
        if (watch is not null)
        {
            _workersPinned += watch.PinBusy(_cores);
        }
        return _words.ToString().Trim();
    }

    /// <summary>16-bit mono PCM as Whisper's samples, -1 to 1.</summary>
    public static float[] Samples(byte[] pcm16)
    {
        ArgumentNullException.ThrowIfNull(pcm16);
        int n = Math.Min(pcm16.Length / 2, MaxSamples);
        var samples = new float[n];
        for (int i = 0; i < n; i++)
        {
            samples[i] = BitConverter.ToInt16(pcm16, i * 2) / 32768f;
        }
        return samples;
    }

    public void Dispose()
    {
        foreach (WhisperProcessor processor in _processors.Values)
        {
            processor.Dispose();
        }
        _factory.Dispose();
    }

    private void Heard(SegmentData segment)
    {
        if (++_segments <= MaxSegments)
        {
            _words.Append(segment.Text);
        }
    }

    /// <summary>The processor for this prompt, made once: a new session's prompt, or a request edited, makes another.</summary>
    private WhisperProcessor ProcessorFor(string prompt)
    {
        if (_processors.TryGetValue(prompt, out WhisperProcessor? kept))
        {
            return kept;
        }
        if (_processors.Count >= MaxProcessors)
        {
            foreach (WhisperProcessor old in _processors.Values)
            {
                old.Dispose(); // an old session's prompts
            }
            _processors.Clear();
        }
        WhisperProcessorBuilder builder = _factory.CreateBuilder().WithLanguage("en").WithThreads(_threads).WithNoContext().WithSingleSegment()
            .WithSegmentEventHandler(Heard);
        WhisperProcessor made = (prompt.Length > 0 ? builder.WithPrompt(prompt) : builder).Build();
        _processors[prompt] = made;
        return made;
    }

    /// <summary>whisper.cpp's workers (MSVC's OpenMP pool) can't be told where to run, and Windows gives a new thread the whole
    /// CPU, not its maker's cores. They outlive a clip, so the threads born during one that worked about as hard as the caller
    /// are moved after it: to the last cores, below normal. Their start address doesn't say whose they are (12-30, checked).</summary>
    private sealed class WorkerWatch
    {
        private readonly HashSet<int> _before;
        private readonly Stopwatch _timer = Stopwatch.StartNew();

        private WorkerWatch(HashSet<int> before) => _before = before;

        public static WorkerWatch Start()
        {
            using Process me = Process.GetCurrentProcess();
            return new WorkerWatch([.. me.Threads.Cast<ProcessThread>().Take(LastCores.MaxThreadsLooked).Select(t => t.Id)]);
        }

        /// <summary>Moves the new busy threads; how many.</summary>
        public int PinBusy(int threads) => LastCores.PinThreads(threads, Transcriber.WorkerPriority, t => !_before.Contains(t.Id)
            && t.TotalProcessorTime.TotalMilliseconds >= _timer.ElapsedMilliseconds / 4.0);
    }
}
