using System.Diagnostics;
using System.Globalization;

namespace Soma.App;

/// <summary>
/// Soma, live:            Soma [--no-record] [--voice bf_emma] [--model voices/kokoro-v1.0.int8.onnx]
///                        (records to recordings/ by default)
/// Replay a recording:    Soma --replay recordings/20261019-175649 [--audio] [--realtime]
/// Ctrl+C stops.
/// </summary>
internal static class Program
{
    private const string DefaultModel = "voices/kokoro-v1.0.int8.onnx";
    private const string DefaultVoice = "bf_emma";

    /// <summary>Race milestones (as in the Python main): said as the race distance passes them.</summary>
    private static readonly PlayerConstants Constants = new(
    [
        new PercentRemainingMilestone(0.5),
        new PercentRemainingMilestone(0.25),
        new LapsRemainingMilestone(10),
        new LapsRemainingMilestone(5),
        new LapsRemainingMilestone(3),
        new LapsRemainingMilestone(1),
    ]);

    public static int Main(string[] args)
    {
        Options? options = Options.Parse(args);
        if (options is null)
        {
            Console.Error.WriteLine("usage: Soma [--replay DIR [--audio] [--realtime]] [--no-record] [--voice NAME] [--model PATH]");
            return 2;
        }
        using var stop = new CancellationTokenSource();
        using var finished = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        // Closing the console window (e.g. started from the Stream Deck): Windows allows a few
        // seconds, so wait for the recording to flush before letting the process go.
        using var onClose = System.Runtime.InteropServices.PosixSignalRegistration.Create(
            System.Runtime.InteropServices.PosixSignal.SIGTERM,
            _ => { stop.Cancel(); finished.Wait(TimeSpan.FromSeconds(4)); });
        try
        {
            return Run(options, stop.Token);
        }
        finally
        {
            finished.Set();
        }
    }

    private static int Run(Options options, CancellationToken stop)
    {
        if (options.ReplayDir is { } dir && !options.Audio)
        {
            Replay(dir, Print(), realtime: false, stop);
            return 0;
        }

        string model = ResolveFromRepo(options.Model);
        Log.Info($"loading Kokoro ({model}, voice {options.Voice}) and rendering spotter calls...");
        var timer = Stopwatch.StartNew();
        using var voice = new VoiceBank(model, options.Voice);
        using var audio = new AudioOut();
        using var engineer = new Engineer(voice, audio);
        Log.Info($"voice ready in {timer.ElapsedMilliseconds} ms");
        Pipeline pipeline = Speak(voice, audio, engineer);

        if (options.ReplayDir is { } replayDir)
        {
            Replay(replayDir, pipeline, options.Realtime, stop);
            return 0;
        }

        engineer.Say("Soma ready");
        using Recorder? recorder = options.Record ? new Recorder(ResolveFromRepo("recordings")) : null;
        if (recorder is not null)
        {
            Log.Info($"recording to {recorder.Folder}");
        }
        using var live = new LiveSource(pipeline.Handle, engineer.Say, recorder);
        live.Start();
        Log.Info("waiting for iRacing. Ctrl+C stops.");
        stop.WaitHandle.WaitOne();
        Log.Info("stopping");
        return 0;
    }

    /// <summary>A relative path is tried from the current folder, then from the repo root
    /// above the exe, so a shortcut or Stream Deck key can start Soma from anywhere.</summary>
    private static string ResolveFromRepo(string path)
    {
        if (Path.IsPathRooted(path) || File.Exists(path))
        {
            return path;
        }
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Soma.slnx")))
            {
                return Path.Combine(dir.FullName, path);
            }
        }
        return path;
    }

    private static Pipeline Print() => new(
        new Player(Constants),
        (call, t) => Console.WriteLine($"{t,9:F2}  spotter   {Spotter.Phrase(call)}"),
        (fact, t) => Console.WriteLine($"{t,9:F2}  engineer  {fact.ToSpeech().ReplaceLineEndings(" / ")}"));

    private static Pipeline Speak(VoiceBank voice, AudioOut audio, Engineer engineer) => new(
        new Player(Constants),
        (call, t) =>
        {
            audio.PlaySpotter(voice.SpotterClip(call));
            Log.Info($"spotter: {Spotter.Phrase(call)} (session {t.ToString("F2", CultureInfo.InvariantCulture)} s)");
        },
        (fact, _) => engineer.Say(fact.ToSpeech()));

    private static void Replay(string dir, Pipeline pipeline, bool realtime, CancellationToken stop)
    {
        var loader = new RecordingLoader(dir);
        double? previousTime = null;
        foreach (Frame frame in loader.Frames())
        {
            if (stop.IsCancellationRequested)
            {
                return;
            }
            if (realtime && previousTime is { } prev && frame.SessionTime > prev)
            {
                // Bounded: a gap in the recording waits at most 1 s.
                Thread.Sleep(TimeSpan.FromSeconds(Math.Min(frame.SessionTime - prev, 1.0)));
            }
            previousTime = frame.SessionTime;
            pipeline.Handle(frame);
        }
    }

    private sealed record Options(string? ReplayDir, bool Audio, bool Realtime, bool Record, string Model, string Voice)
    {
        public static Options? Parse(string[] args)
        {
            string? replay = null;
            string model = DefaultModel;
            string voice = DefaultVoice;
            bool audio = false;
            bool realtime = false;
            bool record = true;
            for (int i = 0; i < args.Length; i++)
            {
                bool hasValue = i + 1 < args.Length;
                switch (args[i])
                {
                    case "--replay" when hasValue: replay = args[++i]; break;
                    case "--model" when hasValue: model = args[++i]; break;
                    case "--voice" when hasValue: voice = args[++i]; break;
                    case "--audio": audio = true; break;
                    case "--realtime": realtime = true; audio = true; break;
                    case "--no-record": record = false; break;
                    default: return null;
                }
            }
            return new Options(replay, audio, realtime, record, model, voice);
        }
    }
}
