namespace Soma.App;

/// <summary>The call windows in use and the track they're for.</summary>
internal sealed record CallWindowsNow(int TrackId, IReadOnlyList<StraightWindow> Windows);

/// <summary>Frame in, calls out: the spotter first (lowest latency), then the engineer's
/// facts. Live and replay both feed it.</summary>
internal sealed class Pipeline(
    Player player, SettingsStore? settings, Action<SpotterCall, double> onSpotter, Action<EventFact, double> onFact,
    RaceHistoryStore? history = null, Func<int, double, (int[] Laps, int[] Calm)>? recordedBins = null)
{
    /// <summary>Errors logged in full before going quiet (then every Nth), so a bad var
    /// can't flood the console at 60 Hz.</summary>
    private const int ErrorsLoggedInFull = 5;
    private const int ErrorLogEvery = 600;

    private readonly Spotter _spotter = new();

    /// <summary>Everything Soma knows of the event it's in; another event starts a new one (<see cref="StartEvent"/>).</summary>
    private Player _player = player;

    /// <summary>Calls held for a spot on track; another event drops them.</summary>
    private CallScheduler _scheduler = new();
    private WindowQueue _windowQueue = new();
    /// <summary>The call windows of the track in use, and which track and calm limit they're for.</summary>
    private (int TrackId, double FlatDegS, int LiveLaps, IReadOnlyList<StraightWindow> Windows) _windows = (0, 0, -1, []);
    /// <summary>The recorded counts for the track in use (read once per track and calm limit).</summary>
    private (int TrackId, double FlatDegS, (int[] Laps, int[] Calm) Bins)? _recorded;
    /// <summary>Learned live (12-10, his): his clean laps this run at the track in use, added to the recorded ones,
    /// so a new track gets its windows within a few clean laps instead of after a restart.</summary>
    private StraightBins _live = new();
    private int _liveTrack;
    private int _forgetRecorded;
    private CallWindowsNow _published = new(0, []);

    /// <summary>The call windows in use now, for the map (any thread).</summary>
    public CallWindowsNow CallWindows => Volatile.Read(ref _published);

    /// <summary>The recordings were read into races.db again: re-read the counts on the next frame (any thread).</summary>
    public void ForgetRecordedWindows() => Interlocked.Exchange(ref _forgetRecorded, 1);
    private CautionClock _cautionClock = new();

    /// <summary>Lap calls the spotter cut off, from the audio thread; moved to the next spot on the
    /// next frame. Rule 3: a few at most (one call plays at a time).</summary>
    private readonly System.Collections.Concurrent.ConcurrentQueue<EventFact> _cut = new();
    private const int MaxCut = 8;

    /// <summary>The facts as said (gaps measured then) and the ones scheduled, last few.</summary>
    private readonly List<(EventFact Said, EventFact Scheduled)> _said = [];
    private readonly Lock _saidLock = new();

    /// <summary>The last call said, null after the spotter: a countdown it came in on says what it's counting (12-20).</summary>
    private EventFact? _lastSaid;

    private readonly DriverNames _names = new();

    /// <summary>Drivers by name (his, 12-24); false in a replay for the golden transcripts, which are public: by position.</summary>
    public bool NameDrivers { get; init; } = true;

    /// <summary>A car was alongside at this session time; the lap calls are short until <see cref="SomaSettings.TrafficS"/> after it.</summary>
    private double? _alongsideAt;

    private bool _traffic;

    /// <summary>The gap as it was rendered, while it still holds: measured afresh it was nearly always a tenth off, and the whole line was
    /// rendered again at the spot, 1.3 to 7.5 s late (12-25, Michigan).</summary>
    private const double GapHoldsS = 0.2;

    /// <summary>A lap call as it's said now: measured again unless what was rendered still holds, short in traffic.</summary>
    private EventFact AsSaidNow(EventFact fact, Session session, SomaSettings rules)
    {
        EventFact now = Measured(fact, session, rules);
        if (_ahead.Find(a => ReferenceEquals(a.Fact, fact)).Measured is { } rendered && StillHolds(rendered, now))
        {
            now = rendered;
        }
        return _traffic && CallScheduler.IsLapFact(now) ? now with { Brief = true } : now;
    }

    /// <summary>A call's numbers as they are now: gaps measured again (<see cref="Handler.AtSayTime"/>), and an answer worked out
    /// again from the race as it's said, not as it was when he let go of the key (his, 12-30).</summary>
    private EventFact Measured(EventFact fact, Session session, SomaSettings rules) => fact is AnswerFact { Request: { } request } answer
        ? answer with { Text = AskRequests.Answer(request, session, _player, (RaceClock.Of(session).Label(), rules.AroundRangeS)) }
        : Handler.AtSayTime(fact, session);

    /// <summary>A call rendered ahead whose numbers can move while it waits: rendered again, at most every <see cref="RenderAgainS"/>.</summary>
    private static bool Rerenders(EventFact fact) => CallScheduler.IsLapFact(fact) || fact is AnswerFact { Request: not null };

    /// <summary>Rule 3: his questions waiting for the next frame (one clip is heard at a time, a second or so each).</summary>
    public const int MaxAsked = 4;

    private readonly System.Collections.Concurrent.ConcurrentQueue<Heard> _asked = new();

    /// <summary>A question heard on the key (12-30), answered on the next frame: its request's answer, or "Say again" for words
    /// that ask for none. A note or no words: nothing to say (false). Any thread.</summary>
    public bool Ask(Heard heard)
    {
        ArgumentNullException.ThrowIfNull(heard);
        if (heard.Kind is not (HeardKind.Request or HeardKind.NoMatch))
        {
            return false;
        }
        if (_asked.Count >= MaxAsked)
        {
            Log.Info($"question dropped, {MaxAsked} waiting: {heard.Text}");
            return false;
        }
        _asked.Enqueue(heard);
        return true;
    }

    /// <summary>The questions heard since the last frame, as answers to say (<see cref="Measured"/> works them out again as said).</summary>
    private List<EventFact> Answers(Session session, SomaSettings rules)
    {
        List<EventFact> answers = [];
        for (int i = 0; i < MaxAsked && _asked.TryDequeue(out Heard? heard); i++)
        {
            if (heard.Request is { About: AskSubject.Admin } admin)
            {
                string done = AdminCommands.Run(admin, session, SendChatMacro); // once, as heard: never at a re-render
                Log.Info($"admin command \"{heard.Text}\": {done}");
                answers.Add(new AnswerFact(null, done));
                continue;
            }
            answers.Add(Measured(new AnswerFact(heard.Request, AnswerFact.SayAgain), session, rules));
        }
        return answers;
    }

    /// <summary>Only the gap moved, and by less than <see cref="GapHoldsS"/>.</summary>
    private static bool StillHolds(EventFact rendered, EventFact now) => (rendered, now) switch
    {
        (GapFact a, GapFact b) => Math.Abs(a.GapSAsPositive - b.GapSAsPositive) < GapHoldsS && a == b with { GapSAsPositive = a.GapSAsPositive },
        (CaughtFact a, CaughtFact b) => StillHolds(a.Gap, b.Gap) && a == b with { Gap = a.Gap },
        (BehindFact a, BehindFact b) => Math.Abs(a.GapS - b.GapS) < GapHoldsS && a == b with { GapS = a.GapS },
        _ => false,
    };

    private void WatchTraffic(Frame frame, double withinS)
    {
        if (frame.CarLeftRight >= (int)CarLeftRight.CarLeft)
        {
            _alongsideAt = frame.SessionTime;
        }
        _traffic = _alongsideAt is { } at && frame.SessionTime >= at && frame.SessionTime - at < withinS;
    }

    private EventFact Named(EventFact fact, bool said) =>
        NameDrivers && _session is { } session ? _names.Name(DriverNames.About(fact, session), session, said) : fact;

    /// <summary>A lap call as said was cut off by the spotter (Chris, 12-09): it moves to the next
    /// spot instead of being said again straight away. Any thread.</summary>
    private void SayRepeat(EventFact cut, double now)
    {
        if (Handler.Again(cut, _session!) is not { } measured)
        {
            return; // the car is past him: nothing left to warn of
        }
        EventFact again = Measured(measured, _session!, settings?.Current ?? Defaults); // an answer, from the race now
        again = Named(Handler.NamedIfInterrupted(again, _lastSaid), said: true);
        _lastSaid = again;
        lock (_saidLock)
        {
            if (_repeats.Count >= MaxCut)
            {
                _repeats.RemoveAt(0);
            }
            _repeats.Add(again);
        }
        onFact(again, now);
    }

    /// <summary>A track's call windows at a calm limit: the recorded counts plus this run's clean laps, worked
    /// out again after each clean lap; none without recordings (replays: the calls go out at once).</summary>
    private IReadOnlyList<StraightWindow> WindowsFor(int trackId, double flatDegS)
    {
        if (recordedBins is null || trackId <= 0)
        {
            return [];
        }
        if (Interlocked.Exchange(ref _forgetRecorded, 0) == 1)
        {
            _recorded = null;
            _windows = (0, 0, -1, []);
        }
        if (_recorded is not { } rec || rec.TrackId != trackId || rec.FlatDegS != flatDegS)
        {
            _recorded = (trackId, flatDegS, recordedBins(trackId, flatDegS));
        }
        if (_windows.TrackId != trackId || _windows.FlatDegS != flatDegS || _windows.LiveLaps != _live.CleanLaps)
        {
            int k = RaceDb.NearestLimit(flatDegS);
            (int[] recLaps, int[] recCalm) = _recorded.Value.Bins;
            (int[] liveLaps, int[] liveCalm) = _live.Counts(k);
            int[] laps = [.. recLaps.Zip(liveLaps, (a, b) => a + b)];
            int[] calm = [.. recCalm.Zip(liveCalm, (a, b) => a + b)];
            _windows = (trackId, flatDegS, _live.CleanLaps,
                StraightWindows.Find(laps, calm, StraightWindows.DefaultMinShare, StraightWindows.DefaultJoinBins));
            Volatile.Write(ref _published, new CallWindowsNow(trackId, _windows.Windows));
            Log.Info($"call windows: {_windows.Windows.Count} for track {trackId} at {flatDegS} deg/s ({_live.CleanLaps} clean laps this run)");
        }
        return _windows.Windows;
    }

    /// <summary>This frame of his car into the live counts; a new track starts them over.</summary>
    private void LearnTrack(Frame frame, Session session)
    {
        int trackId = frame.Info.Weekend.TrackId, me = frame.PlayerCarIdx;
        if (trackId != _liveTrack)
        {
            (_live, _liveTrack) = (new StraightBins(), trackId);
        }
        if (me < 0 || me >= frame.CarIdxLapDistPct.Count || me >= frame.CarIdxTrackSurface.Count)
        {
            return;
        }
        bool onTrack = frame.CarIdxTrackSurface[me] == (int)TrackSurface.OnTrack && frame.IsOnTrack;
        bool onPitRoad = me < frame.CarIdxOnPitRoad.Count && frame.CarIdxOnPitRoad[me];
        _live.Add(new PlayerTick(onTrack ? frame.CarIdxLapDistPct[me] : -1, frame.YawRateRadS, frame.Brake, frame.Throttle,
            frame.SpeedMs, onPitRoad, session.CautionOut, frame.PlayerIncidents));
    }

    /// <summary>Any other call the spotter cut off (his, 12-13): said again on the next frame, its gap measured again
    /// (<see cref="Handler.Again"/>); never a third time. Any thread.</summary>
    public void SayAgain(EventFact said)
    {
        ArgumentNullException.ThrowIfNull(said);
        if (_again.Count < MaxCut)
        {
            _again.Enqueue(said);
        }
    }

    /// <summary>Whether <paramref name="said"/> is itself a repeat (cut off again: not said a third time). Any thread.</summary>
    public bool IsRepeat(EventFact said)
    {
        lock (_saidLock)
        {
            return _repeats.Any(r => ReferenceEquals(r, said));
        }
    }

    private readonly System.Collections.Concurrent.ConcurrentQueue<EventFact> _again = new();
    /// <summary>The last few repeats said (rule 3: <see cref="MaxCut"/>).</summary>
    private readonly List<EventFact> _repeats = [];

    public void CutOff(EventFact said)
    {
        ArgumentNullException.ThrowIfNull(said);
        EventFact? scheduled;
        lock (_saidLock)
        {
            scheduled = _said.LastOrDefault(s => ReferenceEquals(s.Said, said)).Scheduled;
        }
        if (scheduled is not null && _cut.Count < MaxCut)
        {
            _cut.Enqueue(scheduled);
        }
    }
    private SpotIntro _spotIntro = new();
    private readonly StartWindow _startWindow = new();
    private WeekendInfo? _weekend;
    /// <summary>The settings last applied to the player's milestones (swapped whole on a change).</summary>
    private SomaSettings? _rulesSeen;
    private SessionInfo? _lastInfo;
    private int _joinedSubSession = -1;
    /// <summary>The race session opened; the race-start calls wait for him on the grid.</summary>
    private bool _raceStartHeld;

    /// <summary>The track of the latest frame (the settings page sets its spots); null before one.</summary>
    public WeekendInfo? Weekend => Volatile.Read(ref _weekend);

    private SessionInfo? _info;

    private Frame? _latest;

    /// <summary>The weather in the latest frame (12-25, the briefing's tiles); null before one.</summary>
    public SessionWeather? Weather => SessionWeather.Now(Volatile.Read(ref _latest)?.Weather);

    private int _sessionType;

    /// <summary>Rule 3: facts waiting from outside the frame loop.</summary>
    public const int MaxTold = 16;

    private readonly System.Collections.Concurrent.ConcurrentQueue<EventFact> _told = new();

    /// <summary>A fact from outside the frame loop (the practice watch, 12-11), said with the next frame's facts. Dropped
    /// (logged) when <see cref="MaxTold"/> are already waiting, which means no frames are coming.</summary>
    public void Tell(EventFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        if (_told.Count >= MaxTold)
        {
            Log.Info($"told fact dropped, {MaxTold} waiting: {fact.ToSpeech()}");
            return;
        }
        _told.Enqueue(fact);
    }

    private long _frameAtMs = long.MinValue / 2;

    /// <summary>Frames are coming (live, or a replay playing): the Ask tab's answers are the race's now.</summary>
    public bool InSession => Environment.TickCount64 - Interlocked.Read(ref _frameAtMs) < 2000;

    /// <summary>How often the Ask tab's answers are worked out (12-28): a second, like the page's poll.</summary>
    public const int AnswersNowEveryMs = 1000;

    private string[]? _answersNow;
    private long _answersAtMs = long.MinValue / 2;

    /// <summary>What each of his requests (<see cref="SomaSettings.Asks"/>) would answer now, in their order, for the Ask tab
    /// (his, 12-28); null before the first frame.</summary>
    public IReadOnlyList<string>? AnswersNow => Volatile.Read(ref _answersNow);

    private void UpdateAnswersNow(Session session, SomaSettings rules)
    {
        long now = Environment.TickCount64;
        if (now - _answersAtMs < AnswersNowEveryMs)
        {
            return;
        }
        _answersAtMs = now;
        (string, double) asOf = (RaceClock.Of(session).Label(), rules.AroundRangeS);
        Volatile.Write(ref _answersNow, [.. rules.Asks.Select(r => AskRequests.Answer(r, session, _player, asOf))]);
    }

    /// <summary>The type of the session under way (the practice call is practice only, 12-11).</summary>
    public SessionType SessionType => (SessionType)Volatile.Read(ref _sessionType);

    private int _sessionState;

    /// <summary>The state of the session under way (a race is read once it reaches cool-down, 12-11).</summary>
    public SessionState SessionState => (SessionState)Volatile.Read(ref _sessionState);

    private int _sessionNum = -1;

    /// <summary>Called on the frame he settles after a run, in his box or out of the car (<see cref="ReadMoment"/>): races.db
    /// reads the recording then, never on a timer (12-19, his: reads while driving caused lag). Set once at startup; null in
    /// a replay.</summary>
    public Action? Settled { get; set; }

    private ReadMoment _readMoment = new();

    /// <summary>Soma's turn picks for a track without his own (12-20), from its map. Set once at startup; null in a replay.</summary>
    public Func<int, double[]>? TurnPicks { get; set; }

    /// <summary>A track's sections (his, else Soma's), for "Debris" once per section (01-01); empty until worked out.</summary>
    public Func<int, IReadOnlyList<double>>? SectionCuts { get; set; }

    /// <summary>The same for the pit exit call alone (12-24), so a replay can have it without the turn numbers being
    /// said; null: <see cref="TurnPicks"/>.</summary>
    public Func<int, double[]>? PitExitTurns { get; set; }

    /// <summary>An oval's turns and straights, for where the pace car is (12-25); null: not said.</summary>
    public Func<int, IReadOnlyList<OvalPlace>>? OvalPlaces { get; set; }

    /// <summary>iRacing's number of the session under way, -1 before one (the Debrief follows it, 12-19).</summary>
    public int SessionNum => Volatile.Read(ref _sessionNum);

    /// <summary>The session YAML of the latest frame (the briefing follows its track and car, 12-11); null before one.</summary>
    public SessionInfo? Info => Volatile.Read(ref _info);

    private readonly GridNow _gridNow = new(history);

    /// <summary>The loaded event's grid, for the briefing (12-25); null without a race in it.</summary>
    public StartingGrid? Grid => _gridNow.Of(Info, SessionNum);

    /// <summary>His licence now and what the incident allowance goes by, for the settings page; null outside an official session.</summary>
    public LicenceNow? Licence => LicenceNow.From(Info, _player.Incidents.DesiredSr);

    private RaceClock? _clock;

    /// <summary>His lap and what's left of the session as of the latest frame, for "What Soma said"
    /// (Chris, 12-09). Calls made while handling a frame see that frame's clock.</summary>
    public RaceClock? Clock => Volatile.Read(ref _clock);
    private Session? _session;
    private static readonly SomaSettings Defaults = new();
    private int _errors;

    /// <summary>Frames that threw (logged, then skipped). The transcript reports it.</summary>
    public int Errors => _errors;

    /// <summary>On each new YAML: the race record updates (who he races with, 12-08). On the first
    /// frame of a new event: the join facts (strength of field, iRating line, drivers raced before).</summary>
    /// <summary>Strength of field and the iRating line for the field in this YAML.</summary>
    private static List<EventFact> FieldFacts(SessionInfo info) => FieldRatings.From(info) is { } field
        ?
        [
            new StrengthOfFieldFact(field.StrengthOfField, field.MyRank, field.Ratings.Count),
            new IRatingLineFact(IRating.BreakEvenPosition(field.Ratings, field.Me), field.Ratings.Count),
        ]
        : [];

    private List<EventFact> HistoryFacts(SessionInfo info)
    {
        if (ReferenceEquals(info, _lastInfo))
        {
            return [];
        }
        _lastInfo = info;
        string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
        if (history is not null && RaceHistory.FromSessionInfo(info, now) is { } race)
        {
            history.Upsert(race);
        }
        if (info.Weekend.SubSessionId == _joinedSubSession || info.Me is null)
        {
            return [];
        }
        _joinedSubSession = info.Weekend.SubSessionId;
        List<EventFact> join = [];
        // No race in this event (a practice server, 12-09): no iRating at stake, so neither is said.
        bool hasRace = info.Sessions.Any(s => SessionTypes.Parse(s.SessionType).IsRace());
        if (hasRace)
        {
            join.AddRange(FieldFacts(info));
        }
        if (history is null)
        {
            return join;
        }
        List<FamiliarDriver> familiar = RaceHistory.Familiar(history.All(), info);
        Log.Info($"joined {info.Weekend.TrackName}: {familiar.Count} drivers raced before"
            + (familiar.Count > 0 ? ": " + string.Join(", ", familiar.Select(f => $"{f.Name} x{f.Times}")) : ""));
        if (familiar.Count > 0)
        {
            join.Add(new FamiliarDriversFact(familiar));
        }
        return join;
    }

    /// <summary>What his earlier races say for this track and car, from races.db; null and every call learns it live. Looked up off the
    /// frame thread, unless <see cref="PriorsAtOnce"/>.</summary>
    public RacePriors? Priors { get; init; }

    /// <summary>Look the priors up before going on with the frame: a replay runs far ahead of a lookup, and would say something else each
    /// time (12-25).</summary>
    public bool PriorsAtOnce { get; init; }

    /// <summary>Sets the stop's fuel and tyres in iRacing (live only, 12-13); null in a replay.</summary>
    public Func<PitPlan, bool>? SetPitService { get; init; }

    /// <summary>Fires one of iRacing's chat macros (an admin command, 01-01); null in a replay.</summary>
    public Func<int, bool>? SendChatMacro { get; init; }

    /// <summary>Ticks exactly these pit services in iRacing (a black flag, 12-24); null in a replay.</summary>
    public Func<PitTicks, bool>? TickPitService { get; init; }

    /// <summary>Starts rendering a line that's about to be said (Ricard debrief A2, 12-22: an incident, during its settle);
    /// null without a voice.</summary>
    public Action<string>? Prepare { get; init; }

    /// <summary>After each frame is handled whole, with the session and player as they stand then (the pit wall's timeline,
    /// 12-30); null live. Not called for a frame that threw.</summary>
    public Action<Frame, Session, Player>? Handled { get; init; }

    /// <summary>The calls waiting whose lines are rendering or rendered: each once, as it's held.</summary>
    private readonly List<(EventFact Fact, EventFact Measured, double At)> _ahead = [];

    /// <summary>A line whose numbers moved is rendered again at most this often: rendering costs the CPU he races on.</summary>
    private const double RenderAgainS = 5;

    /// <summary>Renders what's known and not yet due (his, 12-23): every call held for a spot, a window or a caution moment,
    /// and the next mark of a leave-the-pits count. A number measured again when it's said costs its own sentence then.</summary>
    private void RenderAhead(Session session, SomaSettings rules)
    {
        if (Prepare is not { } prepare)
        {
            return;
        }
        List<EventFact> waiting = [.. _scheduler.Waiting, .. _windowQueue.Waiting]; // both capped
        if (_player.PitLeave.Next is { } leave && rules.MomentsOf(FactKind.PitLeave).Count > 0)
        {
            waiting.Add(leave);
        }
        _ahead.RemoveAll(a => !waiting.Contains(a.Fact));
        foreach (EventFact fact in waiting.Where(f => !Handler.OnOtherSide(f, session)))
        {
            EventFact now = Measured(fact, session, rules);
            int at = _ahead.FindIndex(a => ReferenceEquals(a.Fact, fact));
            if (at >= 0 && (!Rerenders(fact) || session.SessionTime - _ahead[at].At < RenderAgainS
                || _ahead[at].Measured == now || StillHolds(_ahead[at].Measured, now)))
            {
                continue; // rendered already, and still right
            }
            if (at >= 0)
            {
                _ahead.RemoveAt(at);
            }
            _ahead.Add((fact, now, session.SessionTime));
            prepare(Named(now, said: false).ToSpeech());
            if (CallScheduler.IsLapFact(now))
            {
                prepare(Named(now with { Brief = true }, said: false).ToSpeech()); // either may be the one said
            }
        }
    }

    /// <summary>A box call with a service sets it in iRacing (his, 12-18 after Monza: "if it says box, it should set the
    /// services for me"; before, only once a strategy was confirmed for the track and car). He can change them after.</summary>
    private void SetService(EventFact fact)
    {
        if (fact is not BoxAheadFact { Service: { } service } || SetPitService is not { } set)
        {
            return;
        }
        if (_player.PenaltyService.Holding)
        {
            _player.PenaltyService.Keep(service);
            Log.Info($"pit service kept until the black flag is cleared: {service.Say()}");
            return;
        }
        bool sent = set(service);
        Log.Info($"pit service {(sent ? "set" : "NOT set (Windows refused)")}: {service.Say()}");
    }

    /// <summary>His pit service off under a black flag, and back after it (his, 12-24).</summary>
    private void SetPenaltyTicks()
    {
        if (_player.NewTicks is not { } ticks || TickPitService is not { } tick)
        {
            return;
        }
        bool sent = tick(ticks);
        Log.Info($"pit service {(sent ? "asked" : "NOT asked (Windows refused)")} (black flag): {ticks.Service}, {ticks.FuelL:F0} L");
    }

    private bool _windowHis;

    /// <summary>The fuel window's service, set silently each line of the window (B1, 12-23); logged when he takes it over.</summary>
    private void SetWindowService()
    {
        if (_player.WindowService.His != _windowHis)
        {
            _windowHis = _player.WindowService.His;
            if (_windowHis)
            {
                Log.Info($"pit service: he changed the fuel ({_session?.PitFuelL:F1} L), left to him until his stop");
            }
        }
        if (_player.NewWindowService is not { } service || SetPitService is not { } set)
        {
            return;
        }
        bool sent = set(service);
        Log.Info($"pit service {(sent ? "set" : "NOT set (Windows refused)")} (fuel window, silent): {service.Say()}");
    }

    /// <summary>A green burn looked up for a track, car and dry / wet, as "track:car:wet".</summary>
    private sealed record PriorBurn(string Key, double? Litres, StopPrior? Stop = null, PitPrior? Pits = null, double? LapS = null);

    private string _burnKey = "";
    private PriorBurn? _burnFound;

    /// <summary>The numbers from races.db for this track, car and dry / wet are back (looked up off the frame thread).</summary>
    internal bool PriorsFound => Volatile.Read(ref _burnFound) is { } found && found.Key == _burnKey;

    /// <summary>The fuel call starts from his burn in earlier races here (12-12, his): looked up when the track, car or
    /// dry / wet changes, applied once it's back. Looked up again after anything is read into races.db (12-18 Monza: the
    /// startup lookup ran 10 s before the startup import, so the race ran without his practice burn); the old numbers
    /// stand until the new ones are back.</summary>
    private void UpdatePriorBurn(Frame frame)
    {
        if (Priors is not { } priors || LiveCombo.From(frame.Info) is not { } combo)
        {
            return;
        }
        bool wet = DbLap.IsWet(frame.TrackWetness);
        string combination = $"{combo.TrackId}:{combo.CarId}:{wet}";
        string key = $"{combination}#{RaceDb.Changes.Count}";
        if (key != _burnKey)
        {
            if (!_burnKey.StartsWith(combination + "#", StringComparison.Ordinal))
            {
                _player.Fuel.PriorLitresPerLap = null; // another track, car or dry / wet: the old numbers don't apply
                _player.BoxAhead.Prior = null;
                _player.QualiSafe.PriorLapS = null;
                _player.Fuel.PriorLapS = null;
            }
            _burnKey = key;
            // Fire and forget: the lookups log their own failures, and the calls wait (fuel for its own laps) meanwhile.
            void Find() => Volatile.Write(ref _burnFound,
                new PriorBurn(key, LookUp(priors.GreenBurn, combo.TrackId, combo.CarId, wet), LookUpStop(priors.StopCost, combo.TrackId, combo.CarId),
                    LookUpPits(priors.PitPositions, combo.TrackId), LookUpLap(priors.TypicalLap, combo.TrackId, combo.CarId, wet)));
            if (PriorsAtOnce)
            {
                Find();
            }
            else
            {
                _ = Task.Run(Find);
            }
        }
        if (Volatile.Read(ref _burnFound) is { } found && found.Key == _burnKey)
        {
            _player.Fuel.PriorLitresPerLap = found.Litres;
            _player.BoxAhead.Prior = found.Stop;
            _player.QualiSafe.PriorLapS = found.LapS;
            _player.Fuel.PriorLapS = found.LapS;
        }
    }

    private static double? LookUp(Func<int, int, bool, double?> lookup, int trackId, int carId, bool wet)
    {
        try
        {
            double? litres = lookup(trackId, carId, wet);
            Log.Info($"fuel: starting burn for track {trackId}, car {carId}{(wet ? ", wet" : "")}: {(litres is { } l ? $"{l:F3} L a lap (races.db)" : "none in races.db")}");
            return litres;
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or InvalidOperationException)
        {
            Log.Error("fuel: races.db burn not read", e);
            return null;
        }
    }

    private static double? LookUpLap(Func<int, int, bool, double?> lookup, int trackId, int carId, bool wet)
    {
        try
        {
            return lookup(trackId, carId, wet);
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or InvalidOperationException)
        {
            Log.Error("qualifying: races.db lap not read", e);
            return null;
        }
    }

    private static PitPrior? LookUpPits(Func<int, PitPrior> lookup, int trackId)
    {
        try
        {
            PitPrior pits = lookup(trackId);
            Log.Info($"pit road for track {trackId}: entry {(pits.EntryPct is { } e ? $"{e:F3}" : "not known")}, exit "
                + $"{(pits.ExitPct is { } x ? $"{x:F3}" : "not known")}, exit clock {(pits.ExitEstS is { } c ? $"{c:F1} s" : "not known")} (races.db, until cars pit)");
            return pits;
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or InvalidOperationException)
        {
            Log.Error("pit road: races.db not read", e);
            return null;
        }
    }

    private static StopPrior? LookUpStop(Func<int, int, StopPrior?> lookup, int trackId, int carId)
    {
        try
        {
            StopPrior? stop = lookup(trackId, carId);
            Log.Info($"box ahead: stop for track {trackId}, car {carId}: "
                + (stop is { } s ? $"{s.FixedS:F1} s + litres / {s.LitresPerS:F2} L/s (races.db)" : "not known (no drive-through or fill rate), silent"));
            return stop;
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or InvalidOperationException)
        {
            Log.Error("box ahead: races.db stop not read", e);
            return null;
        }
    }

    /// <summary>The panel's numbers into the parts that use them, on each change of settings. A setting copied
    /// nowhere would fail quietly (the page shows it, settings.json keeps it, the call keeps its default), so
    /// SettingsReachTests changes each one and checks something here moved (12-18).</summary>
    internal static void ApplyTuning(SomaSettings current, Player player, WindowQueue queue, Spotter spotter)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(spotter);
        player.UseConstants(current.Milestones()); // from the next session
        player.Passes.ClearOfPassedS = current.PassClearS;
        player.Passes.GroupGapS = current.PassGroupS;
        player.Passes.SettleS = current.PassSettleS;
        player.Qualifying.DropSettleS = current.QualifyingDropSettleS;
        player.Offs.WindowS = current.WentOffWindowS;
        player.Offs.UpToSpeed = current.WentOffUpToSpeed;
        player.Offs.SettleS = current.WentOffSettleS;
        queue.WentOffWindowS = current.WentOffWindowS;
        queue.MaxAgePercent = current.CallMaxAgePercent;
        queue.RacingRangeS = current.RacingRangeS;
        player.Pace.QuietAfterLaps = current.QuietAfterLaps;
        player.Pace.BehindRangeS = current.BehindRangeS;
        player.Passes.VisibleS = current.PassVisibleS;
        player.PaceWindow.Laps = current.PaceLaps;
        player.Pace.LappedWithinLaps = current.LappedWithinLaps;
        player.BoxAhead.WithinLaps = current.BoxAheadWithinLaps;
        player.BoxAhead.MarginS = current.BoxAheadMarginS;
        player.BoxAhead.TyresS = current.BoxAheadTyresS;
        player.BoxAhead.SpareMinutes = current.StrategySpareMinutes;
        player.BoxAhead.TogetherTyresS = current.TogetherTyresS;
        player.BoxAhead.TyreLifePercent = current.TyreLifePercent;
        player.BoxReminder.WindowsBefore = current.BoxReminderWindows;
        player.BoxReminder.OvalAtSpot2 = current.BoxReminderOvalAt == 0;
        player.PaceWindow.Trim = current.PaceTrim;
        player.Pace.SlowestAheadPercent = current.SlowestAheadPercent;
        player.PitBox.MarksS = current.PitBoxMarksS;
        player.Fuel.EveryLaps = current.FuelEveryLaps;
        player.Fuel.SpareLaps = current.FuelSpareLaps;
        player.Fuel.BurnOverPercent = current.FuelBurnOverPercent;
        player.Fuel.CloseLaps = current.FuelCloseLaps;
        player.Tyres.SlicksWetFrom = current.TyreSlicksWetFrom;
        player.Tyres.WetsDryUpTo = current.TyreWetsDryUpTo;
        player.Fuel.BorderS = current.FuelBorderS;
        player.BoxAhead.OvalMarginLaps = current.FuelOvalMarginLaps;
        player.BoxAhead.RoadMarginL = current.FuelRoadMarginL;
        player.Fuel.OvalMarginLaps = current.FuelOvalMarginLaps; // the fuel call's stops count as the plan's (12-20)
        player.Fuel.RoadMarginL = current.FuelRoadMarginL;
        player.Turns.LeadS = current.TurnLeadS;
        player.MinSpeeds.FromKph = current.MinSpeedFromKph;
        player.MinSpeeds.UpToKph = current.MinSpeedUpToKph;
        player.PaceCar.ApartS = current.PaceCarApartS;
        player.PaceCar.PackGapM = current.PaceCarPackGapM;
        player.PaceCar.PackSpeed = current.PaceCarPackSpeed;
        player.BlueFlags.WindowS = current.LappingWindowS;
        player.BlueFlags.GroupGapS = current.LappingGroupS;
        player.Approach.WindowS = current.LappingWindowS;
        player.Approach.MarksS = current.ApproachMarksS;
        player.Approach.GroupGapS = current.ApproachGroupS;
        player.LappedAhead.MarkS = current.LappedAheadMarkS;
        player.LappedAhead.GroupGapS = current.PassGroupS;
        player.Grid.LengthS = current.GridLengthS;
        player.HotLap.MarksS = current.HotLapMarksS;
        player.Rejoin.SafeGapS = current.RejoinSafeGapS;
        player.Rejoin.ClearGapS = current.RejoinClearGapS;
        player.Rejoin.WaitEveryS = current.RejoinWaitEveryS;
        player.Rejoin.SlowPace = current.RejoinSlowPace;
        player.Rejoin.TroubleS = current.RejoinTroubleS;
        player.Rejoin.SpinYawRadS = current.RejoinSpinYawRadS;
        player.Rejoin.MaxSpeedKph = current.RejoinMaxSpeedKph;
        player.WindowService.MovedL = current.WindowFuelMovedL;
        player.Incidents.DesiredSr = current.DesiredSafetyRating;
        player.QualiSafe.MovedS = current.QualiSafeMovedS;
        player.Rejoin.GoingPace = current.RejoinGoingPace;
        player.PitExits.WithinS = current.PitExitWithinS;
        player.PitExits.LeadS = current.PitExitLeadS;
        player.PitOut.WithinS = current.PitOutWithinS;
        player.PitOut.LeadS = current.PitOutLeadS;
        player.AroundRangeS = current.AroundRangeS;
        player.CarPenalty.Places = current.CarPenaltyPlaces;
        player.CarPits.WithinS = current.CarPitsWithinS;
        player.Penalty.FromPitsS = current.PenaltyFromPitsS;
        player.CarPits.OverdueS = current.CarPitsOverdueS;
        player.CarPits.FourTyresAfterS = current.CarPitsFourTyresS;
        player.CarPits.TyresS = current.BoxAheadTyresS;
        player.CarPits.TogetherTyresS = current.TogetherTyresS;
        player.BestLaps.GroupGapS = current.PassGroupS;
        player.PitLeave.MarksS = current.PitLeaveMarksS;
        player.QualiExit.MarksS = current.QualiExitMarksS;
        player.PitLeave.LaunchS = current.PitLaunchS;
        player.PitLeave.CushionS = current.PitLeaveCushionS;
        player.PitLeave.CautionCushionS = current.PitLeaveCautionCushionS;
        player.ColdTyres.BeforeExitS = current.ColdTyresBeforeExitS;
        player.PitLeave.OutLapPercent = current.PitLeaveOutLapPercent;
        player.ClassStart.MarginKph = current.ClassStartMarginKph;
        player.ClassStart.HoldS = current.ClassStartHoldS;
        player.TyreStints.SetsToUse = current.TyreSetsToUse;
        player.TyreStints.CautionLaps = current.CautionLaps;
        spotter.ClearHoldS = current.ClearHoldS;
        spotter.StillThereIntervalS = current.StillThereS;
        spotter.CountDropHoldS = current.CountDropHoldS;
    }

    /// <summary>Another event (sub-session) once the switch has held: Soma starts as if just opened there, so nothing of
    /// the last one carries over (12-20: after the Nashville race, Lime Rock's cars kept Nashville's laps and the fuel call
    /// Nashville's burn, "Short 16 laps on fuel, one stop does it" with fuel for 12 spare). Kept: the settings (applied
    /// again on the next frame), the burn looked up for the track and car, the track's call windows.</summary>
    private void StartEvent(int from, int to)
    {
        Log.Info($"another event (sub-session {from} to {to}): starting fresh, nothing of the last one carries over");
        _player = _player.ForNextEvent();
        _freshSession = true; // not _session = null: a cut-off repeat on the audio thread reads it
        _scheduler = new CallScheduler();
        _windowQueue = new WindowQueue();
        _cautionClock = new CautionClock();
        _spotIntro = new SpotIntro();
        _readMoment = new ReadMoment();
        _raceStartHeld = false;
        _lastSaid = null;
        _rulesSeen = null; // the new player, queue and spotter take the settings on this frame
    }

    /// <summary>Ovals (his, 12-25): get ready for the green, and where the pace car is while he catches the pack.</summary>
    private IEnumerable<EventFact> PaceCarFacts(Session session, int trackId) =>
        new EventFact?[] { _player.GetReady.Update(session), _player.PaceCar.Update(session, OvalPlaces?.Invoke(trackId) ?? []) }.OfType<EventFact>();

    /// <summary>The next frame starts a session of its own (<see cref="StartEvent"/>).</summary>
    private bool _freshSession;

    /// <summary>Road or oval values (12-10, his: ovals run closer), by the track loaded now.</summary>
    internal static void ApplyRanges(SomaSettings ranges, bool oval, Player player)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(player);
        player.Pace.CatchWithinS = oval ? ranges.CatchWithinOvalS : ranges.CatchWithinS;
        player.Pace.SeeS = oval ? ranges.SeeOvalS : ranges.SeeS;
    }

    public void Handle(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        Interlocked.Exchange(ref _frameAtMs, Environment.TickCount64);
        if (_session is { } was && frame.Info.Weekend.SubSessionId != was.SubSessionId && !was.SwitchPending(frame))
        {
            StartEvent(was.SubSessionId, frame.Info.Weekend.SubSessionId);
        }
        else if (_session is { } before && before.Restarted(frame))
        {
            Log.Info("the session clock went back with no server: a restarted AI race or offline session");
            StartEvent(0, 0); // the same AI race or offline session, run again (12-23)
        }
        Volatile.Write(ref _weekend, frame.Info.Weekend);
        Volatile.Write(ref _info, frame.Info);
        Volatile.Write(ref _latest, frame);
        UpdatePriorBurn(frame);
        SomaSettings? current = settings?.Current;
        LiveCombo? here = LiveCombo.From(frame.Info);
        SavedRacePlan? saved = here is null || current is null ? null : SavedRacePlan.For(current.RacePlans, here.TrackId, here.CarId, here.Race);
        _player.QualiExit.LeaveByS = saved?.QualiLeaveByS; // the plan picked for this race gives its qualifying countdown (12-19)
        _player.QualiSafe.Plan = saved is { QualiRunLaps: > 0 and { } run }
            ? new QualiSafePlan(saved.QualiWindowEndS, run, saved.QualiLastLapFinishes, saved.QualiLapS)
            : null;
        if (_session is { } counting)
        {
            counting.QualiWindowEndS = saved?.QualiWindowEndS ?? 0; // "10 minutes left" is to his window's end (12-25)
        }
        // A saved plan of another length doesn't race this one: the grid plans from the fuel in the car and says so (his,
        // 12-20). Its qualifying countdown still stands.
        (SavedRacePlan? fits, RaceLength? savedFor) = SavedRacePlan.OnTheGrid(saved, here?.Race);
        _player.RacePlan = fits?.GridCall();
        _player.SavedPlanFor = savedFor;
        // The live fill follows this track and car's saved strategy (12-14); none saved for this length, his default (Full,
        // then even since 12-27, his), as the grid plan from the fuel in the car says (his, 12-19: not Save a stop unless he
        // picked it, until its fuel saving is measured; the grid plan does Full tanks or Full, then even).
        if (current is not null)
        {
            _player.BoxAhead.Strategy = fits?.Strategy ?? (current.Strategy is Strategy.FullTanks or Strategy.AggressiveTwo ? current.Strategy : Strategy.FullThenEvenSpare);
            // A costed plan's tyres are priced again at each stop (12-29, his: "we should try and rework the optimal strat").
            _player.BoxAhead.CostedTyreSPerLap = fits is { Costed: true } costed ? costed.TyreSPerLap : null;
        }
        if (current is not null && !ReferenceEquals(current, _rulesSeen))
        {
            _rulesSeen = current;
            ApplyTuning(current, _player, _windowQueue, _spotter);
        }
        ApplyRanges(current ?? Defaults, frame.Info.Weekend.IsOval, _player);
        bool level = _startWindow.Update(frame, _session?.ClassStarted ?? true) && frame.CarLeftRight == (int)CarLeftRight.Clear && Proximity.CarLevel(frame);
        if (_spotter.Update((CarLeftRight)frame.CarLeftRight, frame.SessionTime, frame.IsOnTrack, level) is { } call)
        {
            onSpotter(call, frame.SessionTime);
            _lastSaid = null;
        }

        // A bad frame costs the engineer one frame, never the spotter or the run.
        try
        {
            _player.PitExits.Turns = TrackTurnsSaved.For((current ?? Defaults).TrackTurns, frame.Info.Weekend.TrackId, PitExitTurns ?? TurnPicks);
            _player.Qualifying.Spots = (current ?? Defaults).SpotsFor(frame.Info.Weekend.TrackId);
            _player.Debris.Cuts = SectionCuts?.Invoke(frame.Info.Weekend.TrackId) ?? [];
            bool newEvent = _freshSession;
            FrameResult packet = Handler.OnFrame(newEvent ? null : _session, frame, _player);
            _freshSession = false;
            _session = packet.Session;
            if (Volatile.Read(ref _burnFound) is { } priors && priors.Key == _burnKey)
            {
                (_session.PriorPitEntryPct, _session.PriorPitExitPct, _session.PriorPitExitEstS) =
                    (priors.Pits?.EntryPct, priors.Pits?.ExitPct, priors.Pits?.ExitEstS); // for the next frame's calls
            }
            SetWindowService();
            SetPenaltyTicks();
            Volatile.Write(ref _clock, RaceClock.Of(_session));
            UpdateAnswersNow(_session, current ?? Defaults); // the Ask tab's answers now (12-28)
            Volatile.Write(ref _sessionType, (int)_session.SessionType);
            Volatile.Write(ref _sessionState, (int)_session.State);
            Volatile.Write(ref _sessionNum, _session.SessionNum);
            if (_readMoment.Update(frame.SessionTime, frame.IsOnTrack, frame.InPitStall, _session.SessionType, _session.State))
            {
                Settled?.Invoke(); // starts a background read; never blocks the frame
            }
            LearnTrack(frame, _session);
            if (_session.Events.OfType<SessionChanged>().Any())
            {
                Log.Info($"session changed to {_session.SessionNum} ({_session.SessionType}), sub-session {_session.SubSessionId}, tick {frame.SessionTick}");
            }
            // A server switch says "session changed" first, as a session change does (his sheet); a fresh session doesn't raise it.
            List<EventFact> facts = [.. packet.EventFacts, .. HistoryFacts(frame.Info)];
            if (newEvent)
            {
                facts.Insert(0, new SessionChangedFact());
            }
            for (int i = 0; i < MaxTold && _told.TryDequeue(out EventFact? told); i++)
            {
                facts.Add(told);
            }
            SomaSettings rules = current ?? Defaults;
            facts.AddRange(Answers(_session, rules)); // his questions on the key (12-30)
            if (_player.PitLeave.Counting && rules.MomentsOf(FactKind.PitLeave).Count > 0)
            {
                facts.RemoveAll(f => f is PitFact { Moment: PitMoment.Countdown }); // one count at a time; "repairs done" is still said
            }
            if (_player.Incidents.Pending is { } pending && rules.MomentsOf(FactKind.Incidents).Count > 0)
            {
                Prepare?.Invoke(pending.ToSpeech());
            }
            // Race start (Chris, 12-09: again at the grid, the field is final): held from the race session opening
            // until he's in his car on the grid (12-10, his), or gridding ends without him; said after that frame's
            // other calls, broadest to most specific (session changed, gridding, then the iRating calls).
            if (_session.IsRace && _session.Events.OfType<SessionChanged>().Any())
            {
                _raceStartHeld = true;
            }
            List<EventFact> raceStart = [];
            if (_raceStartHeld && (_session.PlayerInCar || _session.State >= SessionState.ParadeLaps
                || _session.Events.OfType<GriddingClosed>().Any()))
            {
                _raceStartHeld = false;
                raceStart = [.. FieldFacts(frame.Info).Where(f => rules.MomentsOf(CallScheduler.KindOf(f)).Contains(Moment.RaceStart))];
            }
            double? lapDist = _session.PlayerCar?.LapDist;
            TrackSpots spots = rules.SpotsFor(frame.Info.Weekend.TrackId);
            if (_spotIntro.Update(_session, spots) is { } spot)
            {
                facts.Add(spot);
            }
            if (_player.QualiSafe.Update(_session, spots) is { } safe)
            {
                facts.Add(safe);
            }
            double[] turnPcts = TrackTurnsSaved.For(rules.TrackTurns, frame.Info.Weekend.TrackId, TurnPicks);
            if (_player.Turns.Update(_session, turnPcts) is { } turn)
            {
                facts.Add(turn);
            }
            if (_player.MinSpeeds.Update(_session, turnPcts) is { } minSpeed)
            {
                facts.Add(minSpeed);
            }
            if (_player.FuelRates.Update(_session, _player.BoxAhead.Strategy == Strategy.OneStopFewer) is { } rate)
            {
                facts.Add(rate);
            }
            facts.AddRange(PaceCarFacts(_session, frame.Info.Weekend.TrackId));
            while (_cut.TryDequeue(out EventFact? cut))
            {
                _names.Forget(cut);
                _scheduler.CutOff(cut, lapDist, spots);
            }
            while (_again.TryDequeue(out EventFact? again))
            {
                _names.Forget(again);
                SayRepeat(again, frame.SessionTime);
            }
            facts = facts.ConvertAll(f => DriverNames.About(f, _session)); // the car, before its place changes
            // Calls that can wait go to the call windows (12-10); the rest to the spots and moments as before.
            foreach (EventFact fact in facts.Where(f => !CallScheduler.IsLapFact(f) && rules.MomentsOf(CallScheduler.KindOf(f)).Contains(Moment.Straight)))
            {
                _windowQueue.Hold(fact, frame.SessionTime);
            }
            facts.RemoveAll(f => !CallScheduler.IsLapFact(f) && rules.MomentsOf(CallScheduler.KindOf(f)).Contains(Moment.Straight));
            List<EventFact> due = _scheduler.Due(facts, lapDist, rules.MomentsOf, spots, rules.LapPriority);
            // Every frame, so the map sees the windows grow as he drives (12-10); worked out again only after a clean lap.
            IReadOnlyList<StraightWindow> callWindows = WindowsFor(frame.Info.Weekend.TrackId, rules.StraightFlatDegS);
            _player.BoxReminder.Windows = callWindows; // "Box, box" goes in one before pit entry (next frame on)
            _player.BoxReminder.Spots = spots; // on an oval, at spot 2 (01-01)
            if (_windowQueue.Count > 0
                && _windowQueue.Due(_session, callWindows, frame.CarLeftRight >= (int)CarLeftRight.CarLeft) is { } waited)
            {
                due.Add(waited);
            }
            WatchTraffic(frame, rules.TrafficS);
            CautionMoment? moment = _cautionClock.Update(_session);
            due.AddRange(_scheduler.AtCaution(moment, _session.CautionOut)
                .Where(f => !(f is StrategyFact && _cautionClock.PittedThisCaution))); // already pitted: stale
            due.RemoveAll(f => Handler.OnOtherSide(f, _session)); // waited for its spot, and he has passed the car since
            foreach (EventFact fact in due)
            {
                EventFact said = Named(Handler.NamedIfInterrupted(AsSaidNow(fact, _session, rules), _lastSaid), said: true);
                _lastSaid = said;
                lock (_saidLock)
                {
                    if (_said.Count >= MaxCut)
                    {
                        _said.RemoveAt(0);
                    }
                    _said.Add((said, fact));
                }
                onFact(said, frame.SessionTime);
                SetService(said);
            }
            foreach (EventFact fact in raceStart)
            {
                _lastSaid = fact;
                onFact(fact, frame.SessionTime);
            }
            RenderAhead(_session, rules);
            Handled?.Invoke(frame, _session, _player);
        }
        catch (Exception e) when (e is CorruptRecordingException or KeyNotFoundException
            or InvalidOperationException or ArgumentException)
        {
            _errors++;
            if (_errors <= ErrorsLoggedInFull || _errors % ErrorLogEvery == 0)
            {
                Log.Error($"frame at tick {frame.SessionTick} skipped ({_errors} so far)", e);
            }
        }
    }
}
