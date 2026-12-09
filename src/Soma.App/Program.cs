using System.Diagnostics;
using System.Globalization;

namespace Soma.App;

/// <summary>
/// Soma, live:            Soma [--no-record] [--voice NAME] [--model voices/kokoro-v1.0.int8.onnx]
///                        (records to recordings/ by default; settings page at http://localhost:5317/,
///                        voices from settings.json unless --voice)
/// Replay a recording:    Soma --replay recordings/20261019-175649 [--audio] [--realtime]
/// Ctrl+C stops.
/// </summary>
internal static class Program
{
    private const string DefaultModel = "voices/kokoro-v1.0.int8.onnx";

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
        if (options.ReplayDir is null || options.Audio)
        {
            Log.Info($"log file: {Log.OpenFile(ResolveFromRepo("logs"))}");
        }
        try
        {
            return Run(options, stop.Token);
        }
        finally
        {
            Log.CloseFile();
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

        var settings = new SettingsStore(ResolveFromRepo("settings.json"));
        SomaSettings start = settings.Current;
        string model = ResolveFromRepo(options.Model ?? DefaultModel);
        Log.Info($"loading Kokoro ({model}; spotter {start.SpotterVoice}, engineer {start.EngineerVoice})...");
        var timer = Stopwatch.StartNew();
        using var voice = new VoiceBank(model, options.Voice ?? start.SpotterVoice, options.Voice ?? start.EngineerVoice);
        using var audio = new AudioOut();
        using var engineer = new Engineer(voice, audio);
        Log.Info($"voice ready in {timer.ElapsedMilliseconds} ms");
        audio.RadioAmount = start.RadioEffect;
        audio.Squelch = start.Squelch;
        audio.Volume = start.Volume;
        settings.Changed += (before, after) =>
        {
            audio.RadioAmount = after.RadioEffect;
            audio.Squelch = after.Squelch;
            audio.Volume = after.Volume;
            ApplyVoices(voice, before, after);
        };
        Pipeline pipeline = Speak(voice, audio, engineer, settings);

        LiveSource? live = null;
        using Recorder? recorder = options.Record && options.ReplayDir is null
            ? new Recorder(ResolveFromRepo("recordings"))
            : null;
        var started = DateTime.Now;
        using WebUi? ui = TryStartUi(
            settings,
            () => new { iracing = live?.IsConnected ?? false, recording = recorder?.Folder, started },
            name => audio.PlaySpotter(voice.Preview("Car left. Clear. Gap to P4 is 0.9 seconds.", name)));
        if (ui is null)
        {
            // Two Somas would both talk: stop this one, window kept up so the reason gets read.
            Console.WriteLine("Press Enter to close.");
            _ = Console.ReadLine();
            return 1;
        }
        Log.Info($"settings page: {WebUi.Url}");
        if (options.ReplayDir is null)
        {
            OpenSettingsPage();
        }

        if (options.ReplayDir is { } replayDir)
        {
            Replay(replayDir, pipeline, options.Realtime, stop);
            return 0;
        }

        // Startup line (Chris, 12-08): picked by ear from five takes; the period and 1.2x pace
        // stop Kokoro dragging out "ready".
        engineer.Say("Soma ready.", 1.2);
        if (recorder is not null)
        {
            Log.Info($"recording to {recorder.Folder}");
        }
        live = new LiveSource(pipeline.Handle, line => engineer.Say(line), recorder);
        using (live)
        {
            live.Start();
            Log.Info("waiting for iRacing. Ctrl+C or closing this window stops.");
            stop.WaitHandle.WaitOne();
            Log.Info("stopping");
        }
        return 0;
    }

    /// <summary>A new spotter voice renders its calls in the background (~6 s the first time,
    /// cached after); the old calls keep playing until the new ones are ready.</summary>
    private static void ApplyVoices(VoiceBank voice, SomaSettings before, SomaSettings after)
    {
        if (before.EngineerVoice != after.EngineerVoice)
        {
            voice.SetEngineerVoice(after.EngineerVoice);
            Log.Info($"engineer voice: {after.EngineerVoice}");
        }
        if (before.SpotterVoice != after.SpotterVoice)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    voice.SetSpotterVoice(after.SpotterVoice);
                    Log.Info($"spotter voice: {after.SpotterVoice}");
                }
                catch (Exception e) when (e is ArgumentException or IOException)
                {
                    Log.Error($"spotter voice {after.SpotterVoice} not applied", e);
                }
            });
        }
    }

    /// <summary>Starts the settings page; null (reason logged) when its port is taken,
    /// which in practice means another Soma is running.</summary>
    private static WebUi? TryStartUi(SettingsStore settings, Func<object> status, Action<string> preview)
    {
        try
        {
            return new WebUi(settings, status, preview);
        }
        catch (System.Net.HttpListenerException e)
        {
            Log.Error($"{WebUi.Url} is taken: is another Soma running (a dev window?). This one stops", e);
            return null;
        }
    }

    /// <summary>Opens the settings page in the default browser. Under dotnet watch only on the
    /// first start, so a rebuild doesn't open another tab (the open page reconnects itself).</summary>
    private static void OpenSettingsPage()
    {
        string? iteration = Environment.GetEnvironmentVariable("DOTNET_WATCH_ITERATION");
        if (iteration is not null && iteration != "1")
        {
            return;
        }
        // Edge's app mode: a window without tabs or address bar, like the installed app.
        string edge = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe");
        ProcessStartInfo start = File.Exists(edge)
            ? new ProcessStartInfo(edge, $"--app={WebUi.Url}")
            : new ProcessStartInfo(WebUi.Url) { UseShellExecute = true };
        try
        {
            using Process? browser = Process.Start(start);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            Log.Info($"couldn't open the browser ({e.Message}); open {WebUi.Url} yourself");
        }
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
        null,
        (call, t) => Console.WriteLine($"{t,9:F2}  spotter   {Spotter.Phrase(call)}"),
        (fact, t) => Console.WriteLine($"{t,9:F2}  engineer  {fact.ToSpeech().ReplaceLineEndings(" / ")}"));

    private static Pipeline Speak(VoiceBank voice, AudioOut audio, Engineer engineer, SettingsStore settings) => new(
        new Player(Constants),
        settings,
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

    private sealed record Options(string? ReplayDir, bool Audio, bool Realtime, bool Record, string? Model, string? Voice)
    {
        public static Options? Parse(string[] args)
        {
            string? replay = null;
            string? model = null;
            string? voice = null;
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
