using System.Diagnostics;
using NAudio.Wave;
using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>His real question clips through Soma's path (his rule: recorded data drives development): Whisper small.en,
/// primed as Soma primes it, then <see cref="Hearing.Read"/>. On this PC only: the model is in voices/ (gitignored) and the
/// clips in the OneDrive archive. Slow: a second or so a clip.</summary>
public class HeardClipsTests(ITestOutputHelper output)
{
    /// <summary>The ARCA Michigan race, 12-27: run 1 of voice-trials.md, his words confirmed by him.</summary>
    private const string Michigan = "20261227-194636";

    /// <summary>The Motegi race, 12-29: 35 clips, most of them notes (the debrief's "His clips").</summary>
    private const string Motegi = "20261229-190919";

    /// <summary>The trial's seven, in order: what he said (voice-trials.md), and the request it asks for, by its first phrase.</summary>
    private static readonly string[] MichiganSaid =
        ["strategy update", "gap behind", "race update", "fuel status", "pace difference behind", "car behind", "laps left"];

    private static readonly string[] MichiganAsked =
        ["strategy update", "gap behind", "race update", "fuel update", "pace difference behind", "car behind", "laps left"];

    /// <summary>The starting requests with his own words from the trial added (the Ask tab is where he'd add them).</summary>
    private static readonly AskRequest[] HisWords =
    [
        .. AskRequests.Starting.Select(r => r.Phrases[0] == "fuel update" ? r with { Phrases = ["fuel update", "fuel status"] } : r),
        new(["car behind"], AskSubject.CarBehind, [Piece.CarName, Piece.CarGap]),
        new(["pace difference behind"], AskSubject.CarBehind, [Piece.CarPace]),
        new(["laps left"], AskSubject.You, [Piece.YourLapsLeft]),
    ];

    [Fact]
    [Trait("Category", "Slow")]
    public void HisMichiganQuestionsAreHeard()
    {
        if (Setup(Michigan) is not { } clips)
        {
            return;
        }
        Assert.Equal(MichiganAsked.Length, clips.Wavs.Length);
        List<string> wrong = [];
        Run(() =>
        {
            using WhisperEar ear = Loaded(VoiceBank.DefaultThreads);
            for (int i = 0; i < clips.Wavs.Length; i++)
            {
                (Heard heard, long ms) = Hear(ear, clips.Wavs[i], clips.Prompt);
                string got = heard.Request is { } r ? Hearing.RequestName(r) : heard.Kind.ToString();
                output.WriteLine($"{Path.GetFileName(clips.Wavs[i])}  {ms,5} ms  \"{heard.Text}\" -> {got}  (said: {MichiganSaid[i]})");
                if (got != MichiganAsked[i])
                {
                    wrong.Add($"{MichiganSaid[i]}: heard \"{heard.Text}\"");
                }
            }
            output.WriteLine($"{clips.Wavs.Length - wrong.Count} of {clips.Wavs.Length} matched; pinned workers {ear.WorkersPinned}");
        });
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    /// <summary>How long a clip takes on this PC: the model (Soma's, and small.en unquantized when that file is in voices/), the
    /// threads, how many of the last logical processors they're kept on (0: anywhere), flash attention. The first way is Soma's. Printed for the voice trials; each way's matches with it.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void TimesOnThisPc()
    {
        if (Setup(Michigan) is not { } clips)
        {
            return;
        }
        const string full = "ggml-small.en.bin"; // the unquantized model, when it's in voices/ too
        (string Model, int Threads, int Cores, bool Flash)[] ways =
        [
            (WhisperModel.FileName, 2, 4, true), (WhisperModel.FileName, 2, 2, true), (full, 2, 4, true), (full, 2, 4, false),
            (WhisperModel.FileName, 4, 8, true), (WhisperModel.FileName, 8, 0, true),
        ];
        foreach ((string model, int threads, int cores, bool flash) in ways.Where(w => File.Exists(ModelOf(w.Model))))
        {
            Run(() =>
            {
                var load = Stopwatch.StartNew();
                using WhisperEar ear = WhisperEar.Load(ModelOf(model), threads, cores, flash);
                long loadMs = load.ElapsedMilliseconds;
                long[] ms = new long[clips.Wavs.Length];
                int matched = 0;
                for (int i = 0; i < clips.Wavs.Length; i++)
                {
                    (Heard heard, ms[i]) = Hear(ear, clips.Wavs[i], clips.Prompt);
                    matched += heard.Request is { } r && Hearing.RequestName(r) == MichiganAsked[i] ? 1 : 0;
                }
                output.WriteLine($"{model}, {threads} threads, {(cores > 0 ? $"on the last {cores} logical processors" : "anywhere")}{(flash ? ", flash" : "")}: "
                    + $"load {loadMs} ms, first clip {ms[0]} ms, then {ms.Skip(1).Average():0} ms a clip (max {ms.Skip(1).Max()}), {matched} of {ms.Length} matched");
            });
        }
    }

    private static string ModelOf(string file) => Path.Combine(Recordings.RepoRoot, Transcriber.ModelFolder, file);

    /// <summary>Motegi's questions that ask for a starting request (the debrief's "His clips", 12-29), by clip; the rest of the
    /// 35 are notes said without a note word, or questions no request has yet: printed for reading.</summary>
    private static readonly Dictionary<string, string> MotegiAsked = new()
    {
        ["20261229-202700.028"] = "race update",
        ["20261229-210306.398"] = "strategy update",
        ["20261229-193349.719"] = "car ahead",
        ["20261229-193352.318"] = "car ahead",
    };

    [Fact]
    [Trait("Category", "Slow")]
    public void HisMotegiClipsAreHeard()
    {
        if (Setup(Motegi) is not { } clips)
        {
            return;
        }
        List<string> wrong = [];
        Run(() =>
        {
            using WhisperEar ear = Loaded(VoiceBank.DefaultThreads);
            long total = 0;
            foreach (string wav in clips.Wavs)
            {
                (Heard heard, long ms) = Hear(ear, wav, clips.Prompt);
                total += ms;
                string name = Path.GetFileNameWithoutExtension(wav);
                string got = heard.Request is { } r ? Hearing.RequestName(r) : heard.Kind.ToString();
                output.WriteLine($"{name}  {ms,5} ms  {got,-16} \"{heard.Text}\"");
                if (MotegiAsked.TryGetValue(name, out string? asked) && asked != got)
                {
                    wrong.Add($"{name} {asked}: heard \"{heard.Text}\"");
                }
            }
            output.WriteLine($"{clips.Wavs.Length} clips, {total / Math.Max(1, clips.Wavs.Length)} ms each on average");
        });
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    /// <summary>The hearing thread as Soma starts it: loads, warms up, then hears a clip handed to it and says how long it took.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void TheHearingThreadHearsAClip()
    {
        if (Setup(Michigan) is not { } clips)
        {
            return;
        }
        using var heard = new ManualResetEventSlim();
        (string Text, long Ms) got = ("", 0);
        using var ears = new Transcriber(new TranscriberInputs(ModelPath, VoiceBank.DefaultThreads, () => clips.Prompt, (_, text, ms) =>
        {
            got = (text, ms);
            heard.Set();
        }));
        Assert.True(SpinWait.SpinUntil(() => ears.Ready, TimeSpan.FromMinutes(2)), ears.Status);
        output.WriteLine(ears.Status);
        Assert.True(ears.Hear(new QuestionClip(clips.Wavs[1], Pcm(clips.Wavs[1]), 1.5)));
        Assert.True(heard.Wait(TimeSpan.FromMinutes(2)), "not heard in 2 minutes");
        output.WriteLine($"heard \"{got.Text}\" in {got.Ms} ms");
        Assert.Equal("gap behind", Hearing.Read(got.Text, HisWords, "note").Request is { } r ? Hearing.RequestName(r) : null);
    }

    /// <summary>The clips with what was said and heard, primed with that race's drivers.</summary>
    private sealed record Clips(string[] Wavs, string Prompt);

    /// <summary>The model and the recording's clips, or null (said why) when this PC hasn't got them.</summary>
    private Clips? Setup(string stamp)
    {
        if (!File.Exists(ModelPath))
        {
            output.WriteLine($"no Whisper model at {ModelPath}: not checked (Soma downloads it on its first start)");
            return null;
        }
        string? dir = RecordingFiles.Find(Path.Combine(Recordings.RepoRoot, "recordings"), RecordingFiles.DefaultArchive())
            .Find(d => Path.GetFileName(d) == stamp);
        string questions = dir is null ? "" : Path.Combine(dir, QuestionMic.Folder);
        if (!Directory.Exists(questions))
        {
            output.WriteLine($"recording {stamp} or its questions not on this PC: not checked");
            return null;
        }
        string[] wavs = [.. Directory.GetFiles(questions, "*.wav").Order(StringComparer.Ordinal)];
        string prompt = WhisperPrompt.Build(HisWords, Hearing.DefaultNoteWord, LastDrivers(dir!));
        output.WriteLine($"prompt ({prompt.Length} chars): {prompt}");
        return new Clips(wavs, prompt);
    }

    private static string ModelPath => Path.Combine(Recordings.RepoRoot, Transcriber.ModelFolder, WhisperModel.FileName);

    /// <summary>The drivers of the recording's last session YAML: the race, everyone who joined.</summary>
    private static IReadOnlyList<DriverEntry> LastDrivers(string dir)
    {
        using var yaml = new YamlFiles(dir);
        Dictionary<int, string> index = yaml.ReadIndex();
        return SessionInfoYaml.Parse(yaml.Read(index[index.Keys.Max()])).Drivers;
    }

    private WhisperEar Loaded(int threads)
    {
        var timer = Stopwatch.StartNew();
        WhisperEar ear = Transcriber.Ear(ModelPath, threads);
        output.WriteLine($"model loaded in {timer.ElapsedMilliseconds} ms ({threads} threads on the last {Transcriber.CoresFor(threads)} logical processors)");
        return ear;
    }

    private static (Heard Heard, long Ms) Hear(WhisperEar ear, string wav, string prompt)
    {
        var timer = Stopwatch.StartNew();
        string text = ear.Transcribe(WhisperEar.Samples(Pcm(wav)), prompt);
        return (Hearing.Read(text, HisWords, Hearing.DefaultNoteWord), timer.ElapsedMilliseconds);
    }

    private static byte[] Pcm(string wav)
    {
        using var reader = new WaveFileReader(wav);
        Assert.Equal(QuestionMic.Rate, reader.WaveFormat.SampleRate);
        var pcm = new byte[reader.Length];
        Assert.Equal(pcm.Length, reader.Read(pcm, 0, pcm.Length));
        return pcm;
    }

    /// <summary>On a thread of its own, as Soma's: pinning it to the last cores mustn't touch the test runner's pool.</summary>
    private static void Run(Action work)
    {
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            try
            {
                work();
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                failed = e; // rethrown on the test's thread
            }
        }) { Priority = ThreadPriority.BelowNormal, Name = "whisper test" };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromMinutes(10)), "transcribing took over 10 minutes");
        if (failed is not null)
        {
            throw new InvalidOperationException("transcribing failed", failed);
        }
    }
}
