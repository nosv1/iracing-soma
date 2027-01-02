using System.Diagnostics;
using System.Globalization;

namespace Soma.App;

/// <summary>
/// Soma, live:            Soma [--no-record] [--voice NAME] [--model voices/kokoro-v1.0.int8.onnx]
///                        (records to recordings/ by default; settings page at http://localhost:5317/,
///                        voices from settings.json unless --voice)
/// Replay a recording:    Soma --replay recordings/20261019-175649 [--audio] [--realtime] [--from [SESSION:]SECONDS]
///                        (--from: full speed and silent to there, then real time with the question key heard and answered)
/// Race database:         Soma --build-db   (reads every recording not yet in history/races.db, then exits)
/// Ctrl+C stops.
/// </summary>
internal static class Program
{
    private const string DefaultModel = "voices/kokoro-v1.0.int8.onnx";

    /// <summary>Exit code when the Soma window closed it (a dev run then ends dotnet watch).</summary>
    private const int ExitWindowClosed = 3;

    /// <summary>Default race milestones (half, a quarter, 10 / 5 / 3 / 1 laps): the golden
    /// transcripts use these; live, the settings page's take over from the next session.</summary>
    internal static readonly PlayerConstants Constants = new SomaSettings().Milestones();

    public static int Main(string[] args)
    {
        Options? options = Options.Parse(args);
        if (options is null)
        {
            Console.Error.WriteLine("usage: Soma [--replay DIR [--audio] [--realtime]] [--no-record] [--voice NAME] [--model PATH] | Soma --build-db");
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
            Log.Info($"build: {Built:yyyy-MM-dd HH:mm} ({AppContext.BaseDirectory})");
        }
        int code = 1;
        try
        {
            code = Run(options, stop);
            return code;
        }
        finally
        {
            finished.Set();
            if (code == ExitWindowClosed)
            {
                DevWatch.EndWatch(); // dev only: the terminal goes with the window
            }
            Log.CloseFile();
        }
    }

    private static int Run(Options options, CancellationTokenSource stop)
    {
        if (options.BuildDb)
        {
            return BuildRaceDb();
        }
        if (options.ReplayDir is { } dir && !options.Audio)
        {
            foreach (string line in Transcript.Of(dir, Constants, priors: File.Exists(RaceDbPath) ? RacePriors.From(RaceDbPath) : null))
            {
                Console.WriteLine(line);
            }
            return 0;
        }

        var settings = new SettingsStore(ResolveFromRepo("settings.json"));
        SomaSettings start = settings.Current;
        using VoiceBank voice = LoadVoice(options, start);
        using var audio = new AudioOut();
        using var engineer = new Engineer(voice, audio);
        ApplySound(audio, start);
        settings.Changed += (before, after) => OnSettingsChanged(voice, audio, before, after);
        var said = new CallLog();
        Pipeline pipeline = Speak(voice, audio, engineer, settings, said, live: options.ReplayDir is null);
        var asked = new AskedAloud(new AskedAloudInputs(settings, pipeline, said, engineer, audio)); // the question key's clips (12-30)

        LiveSource? live = null;
        using Recorder? recorder = options.Record && options.ReplayDir is null
            ? new Recorder(ResolveFromRepo("recordings"), finished => Task.Run(() => UpdateAndArchive(null))) // read at once (12-11)
            : null;
        var started = DateTime.Now;
        _ = Task.Run(() => UpdateAndArchive(recorder?.Folder));
        TrackMaps maps = StartTrackMaps();
        pipeline.TurnPicks = maps.TurnPicks; // turn numbers without his own (12-20)
        pipeline.OvalPlaces = maps.OvalPlacesOf; // where the pace car is (12-25)
        pipeline.SectionCuts = new SectionCuts(RaceDbPath, () => settings.Current.TrackSections).For; // "Debris" once per section (01-01)
        var watch = new PracticeWatch(RaceDbPath, new BriefingSource(RaceDbPath, () => LiveCombo.From(pipeline.Info)), new PracticeWatchInputs(
            () => recorder?.Folder, () => LiveCombo.From(pipeline.Info), () => (pipeline.SessionType, pipeline.SessionState, pipeline.Weekend?.SubSessionId ?? 0),
            () => settings.Current, pipeline.Tell))
        {
            OnRead = folder => maps.BuildMissing([folder], skip: null), // a new track's map from its first clean lap (quick once traced)
        };
        var refresh = new LiveRefresh(watch, () =>
        {
            UpdateRaceDb(recorder?.Folder); // finished recordings not read yet (the scan button, 12-10, his)
            pipeline.ForgetRecordedWindows();
        });
        pipeline.Settled = () => _ = refresh.Start(); // in his box or out of the car: one read (one running already reads the same)
        using WebUi? ui = TryStartUi(
            settings,
            () => Status(live, recorder, started, pipeline, said, refresh, watch, asked.Ears?.Status, engineer.Trouble),
            (name, speed) => audio.PlaySpotter(voice.Preview("Car left. Clear. Gap to P4 ahead is 0.9 seconds.", name, speed)),
            stop.Cancel,
            maps,
            id => pipeline.CallWindows is var (track, windows) && track == id
                ? [.. windows] // the track in use: recorded plus this run's laps (12-10)
                : Straights(id, settings.Current.StraightFlatDegS),
            refresh.Start,
            () => LiveCombo.From(pipeline.Info));
        if (ui is null)
        {
            return 1;
        }
        // The question key (his, 12-27): clips of what he asks, heard and answered (12-30); in a replay only one played in real time.
        using WheelInput? wheel = options.Interactive ? new WheelInput() : null;
        using Transcriber? ears = wheel is null ? null : StartHearing(asked, start);
        asked.Ears = ears;
        using QuestionMic? mic = wheel is null ? null : StartQuestions(wheel, settings, () => recorder?.Folder, asked);
        ui.Wheel = wheel;
        ui.Drivers = () => pipeline.Info?.Drivers ?? [];
        ui.Heard = said.Heard;
        ui.PitWall = StartPitWall(settings, maps);
        ui.PitWallVideos = new PitWallVideos(ResolveFromRepo(Path.Combine("history", "videos.json")));
        Log.Info($"settings page: {WebUi.Url}");
        if (options.Interactive)
        {
            OpenSettingsPage(); // a replay played in real time too (12-27: his first one showed nothing)
        }
        if (options.ReplayDir is { } replayDir)
        {
            if (options.From is not null)
            {
                audio.Volume = 0; // the race up to the start goes by in seconds: its calls only in the chat
            }
            Replay(replayDir, pipeline, new ReplayPlan(options.Realtime, options.From, () => ApplySound(audio, settings.Current)), stop.Token);
            return 0;
        }

        // Startup line (Chris, 12-08): picked by ear from five takes; the period and 1.2x pace
        // stop Kokoro dragging out "ready".
        if (settings.Current.MomentsOf(FactKind.SomaReady).Count > 0)
        {
            engineer.Say("Soma ready.", 1.2);
        }
        live = new LiveSource(pipeline.Handle, line => SayIfOn(settings, engineer, FactKind.Connected, line), recorder);
        using (live)
        {
            live.Start();
            Log.Info("waiting for iRacing. Closing the Soma window ends it.");
            WaitUntilStopped(stop, live, ui);
            Log.Info("stopping");
        }
        return ui.ClosedByWindow ? ExitWindowClosed : 0;
    }

    /// <summary>Backstop for a window that vanished without saying so (Edge crashed): no page
    /// for <see cref="NoPageStopMs"/> while not connected to iRacing stops Soma. Never mid-session.</summary>
    private const long NoPageStopMs = 10 * 60 * 1000;

    private static void WaitUntilStopped(CancellationTokenSource stop, LiveSource live, WebUi ui)
    {
        while (!stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(30)))
        {
            if (!live.IsConnected && ui.MsSinceLastPage is > NoPageStopMs)
            {
                Log.Info($"no Soma window for {NoPageStopMs / 60_000} min and no iRacing: stopping");
                stop.Cancel();
            }
        }
    }

    /// <summary>When this Soma was built: its own DLL's write time (12-09: a release build from the
    /// night before ran a race, and nothing showed it).</summary>
    private static DateTime Built => File.GetLastWriteTime(typeof(Program).Assembly.Location);

    /// <summary>What the settings page shows at the top, and the track it sets spots for.</summary>
    private static object Status(LiveSource? live, Recorder? recorder, DateTime started, Pipeline pipeline, CallLog said,
        LiveRefresh refresh, PracticeWatch watch, string? hearing, string? voiceTrouble) => new
    {
        voiceTrouble, // the engineer's voice stuck or reloaded, in red in the header (01-01, his: "mission critical")
        hearing = hearing ?? "off in a replay that isn't played in real time", // voice requests on or off, and why (12-30)
        iracing = live?.IsConnected ?? false,
        recording = recorder?.Folder,
        started,
        built = Built.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture),
        track = pipeline.Weekend is { TrackId: > 0 } w ? new { id = w.TrackId, name = w.TrackName } : null,
        session = LiveCombo.From(pipeline.Info) is { } now ? new { trackId = now.TrackId, carId = now.CarId } : null, // the briefing follows it (12-11)
        grid = pipeline.Grid, // the briefing's grid (12-25)
        fastestClassBestS = FastestClassLap.From(pipeline.Info, 0)?.BestS, // a new best redraws the briefing's Fastest class (01-01)
        weather = pipeline.Weather, // and its weather, now
        licence = pipeline.Licence is { } lic
            ? new { text = lic.Text, wanted = lic.Wanted, climbing = lic.Climbing, cpi = lic.Cpi, holds = lic.Holds, laps = lic.LapsPerIncident }
            : null, // the safety rating setting's note (12-24)
        raceDbChanges = RaceDb.Changes.Count, // every tab draws again after anything is read into races.db (12-11)
        calls = said.Recent(),
        heard = said.Heard.Recent(), // the Ask tab's Heard list: every question this run (01-01)
        askAnswers = pipeline.InSession ? pipeline.AnswersNow : null, // the Ask tab's, in its requests' order (12-28)
        // The header's Refresh (12-19): under way, when races.db last had this session, and how the last one went.
        refresh = new { running = refresh.Running, done = refresh.Done, readUtc = watch.LastReadUtc, last = refresh.Last?.ToString() },
        // The session being recorded, as the Debrief keys it: the Debrief follows it (12-19, his).
        // Named, so the Debrief lists it the moment he joins, before races.db has a lap of it (12-19, his).
        liveSession = recorder?.Folder is { } folder && pipeline.Weekend is { } week && pipeline.SessionNum is >= 0 and var num
            ? new
            {
                recording = Path.GetFileName(folder), subsessionId = week.SubSessionId, sessionNum = num,
                type = pipeline.Info?.Sessions.FirstOrDefault(x => x.SessionNum == num)?.SessionType ?? "",
                track = week.TrackName, car = LiveCombo.From(pipeline.Info)?.Car ?? "",
            }
            : null,
    };

    /// <summary>The pit wall (12-30): each timeline replays a recording as he heard it: his settings as they are when it's built,
    /// drivers by name, his turns, an oval's places, the call windows and races.db's priors, as the live pipeline has them.</summary>
    private static PitWallSource StartPitWall(SettingsStore settings, TrackMaps maps) => new(
        AllRecordings,
        () => new DebriefSource(RaceDbPath).Sessions(),
        () =>
        {
            SomaSettings now = settings.Current;
            return new PitWallRun(now, NameDrivers: true, RacePriors.From(RaceDbPath, () => now.SavingLapPercent))
            {
                TurnPicks = maps.TurnPicks, OvalPlaces = maps.OvalPlacesOf, RecordedBins = RecordedBins,
            };
        },
        ResolveFromRepo(Path.Combine("history", "pitwall")));

    /// <summary>Cached maps now; missing ones traced in the background (seconds per recording).</summary>
    private static TrackMaps StartTrackMaps()
    {
        var maps = new TrackMaps(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "soma", "trackmaps"),
            ResolveFromRepo("recordings"), RecordingFiles.DefaultArchive());
        maps.ScanInBackground();
        return maps;
    }

    /// <summary>Lines outside the frame pipeline (startup, connect): said if their row is ticked.</summary>
    private static void SayIfOn(SettingsStore settings, Engineer engineer, FactKind kind, string line)
    {
        if (settings.Current.MomentsOf(kind).Count > 0)
        {
            engineer.Say(line);
        }
    }

    private static VoiceBank LoadVoice(Options options, SomaSettings start)
    {
        string model = ResolveFromRepo(options.Model ?? DefaultModel);
        Log.Info($"loading Kokoro ({model}; spotter {start.SpotterVoice}, engineer {start.EngineerVoice}, {start.VoiceThreads} threads)...");
        var timer = Stopwatch.StartNew();
        var voice = new VoiceBank(model, options.Voice ?? start.SpotterVoice, options.Voice ?? start.EngineerVoice,
            start.SpotterSpeed, start.EngineerSpeed, start.VoiceThreads);
        Log.Info($"voice ready in {timer.ElapsedMilliseconds} ms");
        return voice;
    }

    private static void OnSettingsChanged(VoiceBank voice, AudioOut audio, SomaSettings before, SomaSettings after)
    {
        ApplySound(audio, after);
        ApplyVoices(voice, before, after);
    }

    private static void ApplySound(AudioOut audio, SomaSettings settings)
    {
        audio.RadioAmount = settings.RadioEffect;
        audio.Squelch = settings.Squelch;
        audio.Volume = settings.Volume;
    }

    /// <summary>A new spotter voice renders its calls in the background (~6 s the first time,
    /// cached after); the old calls keep playing until the new ones are ready.</summary>
    private static void ApplyVoices(VoiceBank voice, SomaSettings before, SomaSettings after)
    {
        if (before.EngineerSpeed != after.EngineerSpeed)
        {
            voice.SetEngineerSpeed(after.EngineerSpeed);
        }
        if (before.EngineerVoice != after.EngineerVoice)
        {
            voice.SetEngineerVoice(after.EngineerVoice);
            Log.Info($"engineer voice: {after.EngineerVoice}");
        }
        if (before.SpotterVoice != after.SpotterVoice || before.SpotterSpeed != after.SpotterSpeed)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    voice.SetSpotterVoice(after.SpotterVoice, after.SpotterSpeed);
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
    private static WebUi? TryStartUi(
        SettingsStore settings, Func<object> status, Action<string, double> preview, Action stop, TrackMaps maps,
        Func<int, List<StraightWindow>> straights, Func<bool> refresh, Func<LiveCombo?> live)
    {
        try
        {
            Func<string, string?> folderOf = name => AllRecordings().Find(dir => Path.GetFileName(dir) == name);
            return new WebUi(settings, status, preview, stop, maps, straights, refresh, new BriefingSource(RaceDbPath, live),
                new DebriefSource(RaceDbPath), new SetupsSource(folderOf), new WeatherSource(folderOf));
        }
        catch (System.Net.HttpListenerException e)
        {
            // Two Somas would both talk: this one stops. If it's Soma there, show its window, but not from a dotnet watch restart
            // (01-01: each code change while the release Soma ran opened another window, 11 by 19:08).
            Log.Error($"{WebUi.Url} is taken: Soma is already running, opening its window. This one stops", e);
            OpenSettingsPage(force: !IsWatchRestart(Environment.GetEnvironmentVariable("DOTNET_WATCH_ITERATION")));
            return null;
        }
    }

    /// <summary>A start by dotnet watch after a code change (its iteration 2 on); not its first start, not a plain start.</summary>
    internal static bool IsWatchRestart(string? watchIteration) => watchIteration is not null && watchIteration != "1";

    /// <summary>Opens the settings page in the default browser. Under dotnet watch only on the
    /// first start, so a rebuild doesn't open another tab (the open page reconnects itself).</summary>
    private static void OpenSettingsPage(bool force = false)
    {
        if (!force && IsWatchRestart(Environment.GetEnvironmentVariable("DOTNET_WATCH_ITERATION")))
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

    private static string RaceDbPath => ResolveFromRepo(Path.Combine("history", "races.db"));

    /// <summary>--build-db: every recording not yet in the race database, then a count of what's in it.</summary>
    private static int BuildRaceDb()
    {
        using var db = new RaceDb(RaceDbPath);
        int read = db.ImportAll(AllRecordings(), readers: RaceDb.BuildReaders);
        Console.WriteLine($"race database: {RaceDbPath}");
        Console.WriteLine($"read {read} recording(s); now holds {db.Count("recordings")} recordings, {db.Count("sessions")} sessions, "
            + $"{db.Count("laps")} laps, {db.Count("stops")} stops, {db.Count("incidents")} incidents");
        if (RecordingFiles.DefaultArchive() is { } archive)
        {
            WriteManifest(archive);
        }
        return 0;
    }

    /// <summary>The archive's manifest.json, from what's in it now and the race database (12-16). Logged, not thrown: a
    /// file OneDrive holds open is written on the next run.</summary>
    private static void WriteManifest(string archive)
    {
        try
        {
            using var db = new RaceDb(RaceDbPath);
            int listed = ArchiveManifest.Write(archive, db);
            Log.Info(listed < 0 ? "archive manifest: nothing new" : $"archive manifest: {listed} recording(s) listed");
        }
        catch (Exception e) when (e is IOException or Microsoft.Data.Sqlite.SqliteException or UnauthorizedAccessException)
        {
            Log.Error("archive manifest: not written", e);
        }
    }

    /// <summary>A track's recorded calm counts from the race database; none (reason logged) when it can't be read.</summary>
    private static (int[] Laps, int[] Calm) RecordedBins(int trackId, double flatDegS)
    {
        try
        {
            using var db = new RaceDb(RaceDbPath);
            return db.Bins(trackId, flatDegS);
        }
        catch (Exception e) when (e is IOException or Microsoft.Data.Sqlite.SqliteException or UnauthorizedAccessException)
        {
            Log.Error("race database: call windows not read", e);
            return (new int[StraightBins.Bins], new int[StraightBins.Bins]);
        }
    }

    /// <summary>A track's call windows from the race database; none (reason logged) when it can't be read.</summary>
    private static List<StraightWindow> Straights(int trackId, double flatDegS)
    {
        try
        {
            using var db = new RaceDb(RaceDbPath);
            return db.Straights(trackId, flatDegS);
        }
        catch (Exception e) when (e is IOException or Microsoft.Data.Sqlite.SqliteException or UnauthorizedAccessException)
        {
            Log.Error("race database: straights not read", e);
            return [];
        }
    }

    /// <summary>At startup, in the background: recordings since the last run go into the race database
    /// (Chris, 12-10). The one being written now waits for the next start.</summary>
    private static void UpdateRaceDb(string? recording)
    {
        try
        {
            using var db = new RaceDb(RaceDbPath);
            int read = db.ImportAll(AllRecordings(), recording);
            Log.Info($"race database: {read} new recording(s) read");
        }
        catch (Exception e) when (e is IOException or Microsoft.Data.Sqlite.SqliteException or UnauthorizedAccessException)
        {
            Log.Error("race database: not updated", e);
        }
    }

    /// <summary>history/races.json; seeded from the recordings in the background.</summary>
    private static RaceHistoryStore StartRaceHistory()
    {
        var history = new RaceHistoryStore(ResolveFromRepo(Path.Combine("history", "races.json")));
        _ = Task.Run(() => history.SeedFrom(AllRecordings()));
        return history;
    }

    /// <summary>Raw recordings in recordings/ and archived ones in OneDrive's "Soma shares" (12-13).</summary>
    private static List<string> AllRecordings() => RecordingFiles.Find(ResolveFromRepo("recordings"), RecordingFiles.DefaultArchive());

    /// <summary>One archive run at a time; a recording finished during one waits its turn here, not for the next start.</summary>
    private static readonly Lock Archiving = new();

    /// <summary>Tries at an archive run while something still reads a finished recording, and the wait between them.</summary>
    private const int ArchiveTries = 3;
    private static readonly TimeSpan ArchiveRetry = TimeSpan.FromSeconds(30);

    /// <summary>New recordings into races.db first (it reads them raw), then finished ones into the archive, on a
    /// low-priority thread: compressing a long race takes a while and must not take the CPU from iRacing (12-13).</summary>
    private static void UpdateAndArchive(string? recording)
    {
        UpdateRaceDb(recording);
        if (RecordingFiles.DefaultArchive() is not { } archive)
        {
            return;
        }
        var thread = new Thread(() => ArchiveAll(archive)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "archiver" };
        thread.Start();
    }

    private static void ArchiveAll(string archive)
    {
        string recordings = ResolveFromRepo("recordings");
        lock (Archiving)
        {
            for (int i = 0; i < ArchiveTries; i++)
            {
                int done = RecordingArchiver.ArchiveFinished(recordings, archive);
                Log.Info($"archive: {done} recording(s) compressed into {archive}");
                WriteManifest(archive);
                if (!RecordingArchiver.AnyFinished(recordings))
                {
                    return;
                }
                Thread.Sleep(ArchiveRetry);
            }
        }
    }

    /// <summary>The question key set on the page is saved; each clip saved gets a blip, unless a call is playing, and is heard.</summary>
    private static QuestionMic StartQuestions(WheelInput wheel, SettingsStore settings, Func<string?> recording, AskedAloud asked)
    {
        wheel.Captured += key => settings.Update(settings.Current with { QuestionButtons = key });
        return QuestionMic.Start(new QuestionMicInputs(wheel, () => settings.Current.QuestionButtons, recording, ResolveFromRepo(QuestionMic.Folder))
        {
            Mic = () => settings.Current.QuestionMicName,
            Saved = asked.Saved,
        });
    }

    /// <summary>Whisper on its own thread (12-30): the model from voices/, fetched once if missing; the question threads setting's
    /// count, on the last cores beside Kokoro.</summary>
    private static Transcriber StartHearing(AskedAloud asked, SomaSettings start) => new(new TranscriberInputs(
        ResolveFromRepo(Path.Combine(Transcriber.ModelFolder, WhisperModel.FileName)), start.QuestionThreads, asked.Prompt, asked.Heard));

    private static Pipeline Speak(VoiceBank voice, AudioOut audio, Engineer engineer, SettingsStore settings, CallLog said, bool live)
    {
        Pipeline? pipeline = null; // the calls below run inside pipeline.Handle, after it's assigned
        byte[] alarm = AudioOut.AlarmClip();
        pipeline = new(
        new Player(Constants),
        settings,
        (call, t) =>
        {
            if (call != SpotterCall.StillThere)
            {
                audio.PlaySpotter(voice.SpotterClip(call));
            }
            else if (!audio.TryPlaySpotter(voice.SpotterClip(call)))
            {
                Log.Info("spotter: Still there, not said over the engineer");
                return;
            }
            said.Add("spotter", Spotter.Phrase(call), t, pipeline?.Clock);
            Log.Info($"spotter: {Spotter.Phrase(call)} (session {t.ToString("F2", CultureInfo.InvariantCulture)} s)");
        },
        (fact, t) =>
        {
            if (fact is GridAlarmFact)
            {
                // Behind the voice (01-01, his: "The alarm needs to come behind the engineer calls. Engineer should have
                // priority"): a beep isn't played over a line; the next one, a second later, tries again.
                if (!audio.TryPlaySpotter(alarm))
                {
                    return;
                }
                said.Add("engineer", fact.ToSpeech(), t, pipeline?.Clock);
                Log.Info($"grid alarm: {fact.ToSpeech()}");
                return;
            }
            if (fact is RejoinFact rejoin)
            {
                audio.PlaySpotter(voice.SpotterPhrases(rejoin.Parts)); // clips rendered ahead, the spotter's voice (12-13)
                said.Add("spotter", fact.ToSpeech(), t, pipeline?.Clock);
                Log.Info($"spotter: {fact.ToSpeech()} (session {t.ToString("F2", CultureInfo.InvariantCulture)} s)");
                return;
            }
            if (fact is PitExitFact or PitOutFact)
            {
                audio.PlaySpotter(voice.SpotterPhrases([fact.ToSpeech()])); // safety: the spotter's voice, a clip rendered ahead (12-24)
                said.Add("spotter", fact.ToSpeech(), t, pipeline?.Clock);
                Log.Info($"spotter: {fact.ToSpeech()} (session {t.ToString("F2", CultureInfo.InvariantCulture)} s)");
                return;
            }
            string line = fact.ToSpeech();
            said.Add("engineer", line.Replace('\n', ' '), t, pipeline?.Clock);
            // Cut off by the spotter, or a car coming: a lap call moves to the next spot (12-09); any other is said again once,
            // measured again (12-13); a repeat cut off again isn't said a third time. A car coming goes before the engineer (A3, 12-30).
            engineer.Say(line, onCut: CallScheduler.IsLapFact(fact) ? () => pipeline?.CutOff(fact)
                : pipeline?.IsRepeat(fact) == true ? () => Log.Info($"engineer repeat cut off again, not said a third time: {line}")
                : () => pipeline?.SayAgain(fact), carComing: CallScheduler.IsCarComing(fact), asked: fact is AnswerFact);
        },
        StartRaceHistory(),
        RecordedBins)
        {
            Priors = RacePriors.From(RaceDbPath, () => settings.Current.SavingLapPercent),
            SetPitService = live ? PitCommands.Set : null, // live only: never from a replay
            TickPitService = live ? PitCommands.Tick : null,
            SendChatMacro = live ? PitCommands.ChatMacro : null, // the Ask tab's admin commands (01-01)
            Prepare = voice.Prepare, // an incident line renders during its settle (12-22)
        };
        return pipeline;
    }

    /// <summary>A recording through the pipeline. With a start (his, 12-27: "loading a recording or a session at a certain
    /// time"), the frames before it run through at full speed, the calls silent (the chat shows them), then real time.</summary>
    private static void Replay(string dir, Pipeline pipeline, ReplayPlan plan, CancellationToken stop)
    {
        var loader = new RecordingLoader(dir);
        double? previousTime = null;
        bool reached = plan.From is null;
        foreach (Frame frame in loader.Frames())
        {
            if (stop.IsCancellationRequested)
            {
                return;
            }
            if (!reached && plan.From is { } from && from.Reached(frame.SessionNum, frame.SessionTime))
            {
                reached = true;
                Log.Info($"replay: playing from {from}");
                plan.OnReached();
            }
            if (reached && plan.Realtime && previousTime is { } prev && frame.SessionTime > prev)
            {
                // Bounded: a gap in the recording waits at most 1 s.
                Thread.Sleep(TimeSpan.FromSeconds(Math.Min(frame.SessionTime - prev, 1.0)));
            }
            previousTime = frame.SessionTime;
            pipeline.Handle(frame);
        }
    }

    /// <summary>How a replay plays: in real time or not, from where, and what to do when it gets there.</summary>
    private sealed record ReplayPlan(bool Realtime, ReplayStart? From, Action OnReached);

    private sealed record Options(string? ReplayDir, bool Audio, bool Realtime, bool Record, string? Model, string? Voice, bool BuildDb = false)
    {
        /// <summary>--from [session:]seconds: a replay plays in real time from there (12-27).</summary>
        public ReplayStart? From { get; init; }

        /// <summary>Live, or a replay played in real time: the chat, the wheel key and the mic work (12-27).</summary>
        public bool Interactive => ReplayDir is null || Realtime;

        public static Options? Parse(string[] args)
        {
            string? replay = null;
            string? model = null;
            string? voice = null;
            bool audio = false;
            bool realtime = false;
            bool record = true;
            bool buildDb = false;
            ReplayStart? from = null;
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
                    case "--build-db": buildDb = true; break;
                    case "--from" when hasValue:
                        from = ReplayStart.Parse(args[++i]);
                        if (from is null)
                        {
                            return null; // not [session:]seconds
                        }
                        break;
                    default: return null;
                }
            }
            bool playing = realtime || from is not null; // a start point plays from there in real time, aloud
            return new Options(replay, audio || playing, playing, record, model, voice, buildDb) { From = from };
        }
    }
}
