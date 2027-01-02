using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Soma.App;

/// <summary>The settings page at http://localhost:5317/ while Soma runs. Changes apply live.</summary>
internal sealed class WebUi : IDisposable
{
    public const string Url = "http://localhost:5317/";

    /// <summary>The wheel's buttons, for setting the question key; none in a replay.</summary>
    public WheelInput? Wheel { get; set; }

    /// <summary>This session's drivers, for the Ask tab's checks (12-28); none before a session loads.</summary>
    public Func<IReadOnlyList<DriverEntry>>? Drivers { get; set; }

    /// <summary>His questions this run, for the Ask tab's Heard list and its clips (01-01); null until Program sets it.</summary>
    public HeardLog? Heard { get; set; }

    /// <summary>The pit wall's sessions and timelines (12-30); null until Program sets it.</summary>
    public PitWallSource? PitWall { get; set; }

    /// <summary>The pit wall's videos and their sync points, saved in Soma (12-30); null until Program sets it.</summary>
    public PitWallVideos? PitWallVideos { get; set; }

    /// <summary>Rule 3: a request body bigger than this is refused.</summary>
    private const int MaxBodyBytes = 64 * 1024;

    /// <summary>The rows of "When it's said". Examples come from the calls' own wording
    /// (ToSpeech on a sample), so the page can't fall behind what Soma says (Chris, 12-09); only the
    /// note in brackets is written by hand. Tests check every FactKind has a row.</summary>
    internal static readonly FactInfo[] Catalog =
    [
        new("caughtCall", "Faster than the car ahead", Ex("your last lap against their usual pace; only a car you'll reach before the flag, once until you stop catching it", new CaughtFact(5, 0.4, new GapFact(5, 2.3) { Name = "Smith" }, new CatchProjection(3, 1)) { Name = "Smith" }), true, [Moment.Spot1, Moment.Spot2]),
        new("slowestAhead", "Slowest car ahead", Ex("laps you caught nobody, only when that car was quicker by at most a set share of your lap (1 % to start)", new SlowestAheadFact(3, 0.2) { Name = "Smith" }), true, [Moment.Spot1, Moment.Spot2]),
        new("raceMilestone", "Race milestones", Ex("always at the line",
            new MilestoneFact(new PercentRemainingMilestone(0.5), DurationType.Timed, 900, null),
            new MilestoneFact(new LapsRemainingMilestone(5), DurationType.Laps, null, 5),
            new MilestoneFact(new LapsRemainingMilestone(1), DurationType.Laps, null, 1)), true, [Moment.OnChange]),
        new("fastestBehind", "Fastest car behind", Ex("only a car that reaches you before the flag at that rate; once, until one of you pulls away", new BehindFact(5, 0.4, 1.8, Projection: new CatchProjection(6, 1)) { Name = "Smith" }, new PullingAwayFact(5, 0) { Name = "Smith" }), true, [Moment.Spot1, Moment.Spot2]),
        new("gapAhead", "Gap to the car ahead", Ex("the fallback when Slowest car ahead is off", new GapFact(4, 0.9) { Name = "Smith" }), true, [Moment.Spot1, Moment.Spot2]),
        new("rain", "Rain", Ex("in the car: rain starting, stopping, getting heavier or easing (held 30 s), with the track and which way it's headed",
            new RainFact(RainBand.Light, RainBand.None, 4), new RainFact(RainBand.Moderate, RainBand.Light, 5), new RainFact(RainBand.Drizzle, RainBand.Light, 5),
            new RainFact(RainBand.None, RainBand.Drizzle, 5)), true, [Moment.OnChange]),
        new("flags", "Flags", Ex(null, new FlagsChangedFact(SessionFlags.Green), new FlagsChangedFact(SessionFlags.YellowWaving, new YellowCause(4, false)) { Name = "Smith" },
            new YellowClearedFact(), new FlagsChangedFact(SessionFlags.Checkered), new FlagsChangedFact(SessionFlags.Meatball)), true, [Moment.OnChange]),
        new("penalty", "Black flag", Ex("races: out, the laps left to serve it at each line, going in, held in the box, released, cleared. iRacing's data doesn't say drive-through or stop. Your pit service is unticked while it's out and put back once it's cleared",
            new PenaltyFact(PenaltyMoment.Out, PenaltyCause.Pits, PenaltyWatch.LapsToServe), new PenaltyFact(PenaltyMoment.LapsLeft, LapsLeft: 2), new PenaltyFact(PenaltyMoment.In),
            new PenaltyFact(PenaltyMoment.Held), new PenaltyFact(PenaltyMoment.Go), new PenaltyFact(PenaltyMoment.Cleared), new PenaltyFact(PenaltyMoment.StillOn)), true, [Moment.OnChange]),
        new("spotIntro", "Where the spots are", Ex("as you pass spot 2, first lap of practice and qualifying", new SpotFact(2)), true, [Moment.OnChange]),
        new("turnIntro", "Turn numbers", Ex("first out lap of practice: each turn on the Track tab (yours, else Soma's picks), just before you reach it",
            new TurnFact([3]), new TurnFact([8, 9])), true, [Moment.OnChange]),
        new("minSpeed", "Minimum speeds", Ex("practice, on the way out of each turn: your slowest speed there against your best lap's, when it's far enough off. Not on the out lap or after going off",
            new MinSpeedFact(5, -4), new MinSpeedFact(8, 3)), true, [Moment.OnChange]),
        new("fuelRate", "Burn each lap", Ex("after the line, in practice and test drives, and in a race with Save a stop your strategy: the lap's litres a minute, then a lap. A slower lap lowers the minute's rate on the same burn. Not a lap that touched pit road",
            new FuelRateFact(1.77, 3.21)), true, [Moment.OnChange]),
        new("qualifyingResult", "Qualifying result", Ex("after each of your laps; places lost, on track at spot 1 or spot 2, in the pits as results come in; and where you qualified when it ends",
            new QualifyingFact(6, 0.5, 4, 0.3, QualifyingCall.FirstLap), new QualifyingFact(6, 0.2, null, null, QualifyingCall.Improved) { Before = 6 },
            new QualifyingFact(6, null, null, null, QualifyingCall.Invalid) { Before = 6 },
            new QualifyingFact(7, null, null, null, QualifyingCall.Dropped), new QualifyingFact(7, 0.2, null, null, QualifyingCall.Final)), true, [Moment.OnChange]),
        new("fasterApproaching", "Faster car approaching", Ex("race: cars of a faster class, lapping you or not; practice: anyone faster. Their typical lap against yours, once they'd reach you within a lap; cars close together are one call",
            new ApproachFact(5, First: true, -1, 1, "prototype"), new ApproachFact(5, First: true, -1, 3, "prototype"), new ApproachFact(3, First: false, -1, 1, "prototype"),
            new ApproachFact(3, First: false, -1, 1, "prototype") { Interrupted = true }, new ApproachFact(5, First: true, -1, 1, null)), true, [Moment.OnChange]),
        new("lappedComing", "Car lapping you", Ex("at the line when the leader will lap you at this pace, once; then a countdown as the nearest lapping car of your class arrives; cars close together are one call",
            new LappedFact(1, 0, 6), new BlueFact(1, 5, First: true) { Name = "Smith" }, new BlueFact(1, 5, First: true, Cars: 2) { Name = "Smith" }, new BlueFact(1, 3, First: false), new BlueFact(1, 1, First: false)), true, [Moment.OnChange]),
        new("lappedAhead", "Lapped car ahead", Ex("once, as you close to 3 s of a car you're lapping, or at once if it's already that close as you leave the pits; a clump of them within the group gap is one call",
            new LappedAheadFact(1, 3, []), new LappedAheadFact(3, 3, []), new LappedAheadFact(3, 3, [1])), true, [Moment.OnChange]),
        new("hotLapBehind", "Hot lap behind", Ex("practice and open qualifying, on your out lap: a car on any later lap closing from behind, counted in; at once if it's already close when you come out",
            new HotLapFact(5, First: true), new HotLapFact(3, First: false), new HotLapFact(1, First: false)), true, [Moment.OnChange]),
        new("rejoin", "Safe to rejoin", Ex("any session, green: after a spin or an off, once you can decide (slow, and stopped or off the track); the spotter, from clips rendered ahead",
            new RejoinFact([RejoinPhrases.Wait, RejoinPhrases.After(5), RejoinPhrases.Seconds(14)]), new RejoinFact([RejoinPhrases.Wait, RejoinPhrases.Seconds(12)]),
            new RejoinFact([RejoinPhrases.Safe])), true, [Moment.OnChange]),
        new("pitExit", "Car exiting the pits", Ex("road courses, any session, any class, green: a car leaving the pits that you'd meet before or at the first turn after pit exit; the spotter",
            new PitExitFact(1, PitExitPlace.Ahead), new PitExitFact(1, PitExitPlace.Closing), new PitExitFact(2, PitExitPlace.Beside)), true, [Moment.OnChange]),
        new("pitOut", "Cars coming as you leave the pits", Ex("road courses, races, practice and open qualifying, green: cars on track that will be at the first turn after pit exit when you are, from the spotter; nobody, from the engineer",
            new PitOutFact(1, PitOutPlace.Level, TurnOne: true), new PitOutFact(1, PitOutPlace.Behind, TurnOne: true), new PitOutFact(2, PitOutPlace.Level, TurnOne: true), new PitClearFact()), true, [Moment.OnChange]),
        new("aroundHim", "Who's around you after a stop", Ex("road courses, races, green: once you're through the first turn after a stop, in a call window with nobody alongside",
            new AroundFact(8, new Neighbour("Smith", 4.2), new Neighbour("a prototype", 2.1), 10), new AroundFact(8, null, new Neighbour("Jones", 6.3, LapsUp: 1), 10), new AroundFact(8, null, null, 10)), true, [Moment.Straight, Moment.OnChange]),
        new("carPits", "A car you're racing pits", Ex("road courses, races, green, once you've made your own stop: a car of your class going into the pits that comes out near you if it only takes fuel; then what it did",
            Pits(CarPitsMoment.Entered, 2, StopKind.Unknown), Pits(CarPitsMoment.TakingTyres, -18, StopKind.FourTyres), Pits(CarPitsMoment.Leaving, 1, StopKind.FuelOnly)), true, [Moment.Straight, Moment.OnChange]),
        new("carPenalty", "A car near you serves a black flag", Ex("races: the car a place ahead of you or behind goes into the pits with its black flag already out",
            new CarPenaltyFact(7, 8) { Name = "Smith" }), true, [Moment.Straight, Moment.OnChange]),
        new("pitStop", "Pit repairs", Ex("then a countdown",
            new PitFact(PitMoment.Stopped, 393, 132), new PitFact(PitMoment.Countdown, 60, 0), new PitFact(PitMoment.RequiredDone, 0, 132)), true, [Moment.OnChange]),
        new("racePlan", "Race plan on the grid", Ex("as you get in the car on the grid: the plan you saved for this track, car and race length; none of this length, Full tanks from the fuel in the car, and it says your saved plan's length",
            new RacePlanFact(Strategy.FullTanks, [24], [true]), new RacePlanFact(Strategy.Aggressive, [18, 36], [false, true]),
            new RacePlanFact(Strategy.FullTanks, [24, 48], [false, true], new RaceLength(null, 90))), true, [Moment.OnChange]),
        new("qualiExit", "Leave your box (qualifying)", Ex("timed qualifying, in the garage or the box: counting down to the leave-by time of the race plan picked for this race (its length, else your pick)",
            new QualiExitFact(60, First: true), new QualiExitFact(30, First: false), new QualiExitFact(0, First: false)), true, [Moment.OnChange]),
        new("qualiSafe", "Safe by (qualifying)", Ex("qualifying with a set number of laps (the session's laps, its clock at 0 the end), or timed with a saved plan: the time you can give away and still start your last planned lap before your window ends (no buffer); leaving the pits, at spot 2 of the out lap, and at the line when it moved",
            new QualiSafeFact(34), new QualiSafeFact(150), new QualiSafeFact(0, 1)), true, [Moment.OnChange]),
        new("pitLeave", "Leave or lose a lap", Ex("in the stall while repairing: the pace car (caution) or leader to pit exit, less your drive out and a cushion",
            new LeaveFact(30, First: true), new LeaveFact(10, First: false), new LeaveFact(1, First: false), new LeaveFact(0, First: false),
            new LeaveFact(30, First: true) { For = LeaveFor.Place, Position = 7 }, new LetByFact(12, 3)), true, [Moment.OnChange]),
        new("coldTyres", "Cold tyres", Ex("after new tyres, or getting in the car in the pits: right before the pit exit line, then a reminder at the next spot",
            new ColdTyresFact(Reminder: false), new ColdTyresFact(Reminder: true)), true, [Moment.OnChange]),
        new("boxAhead", "Box ahead of the leader", Ex("at the line, races with a stop due: every lap once a stop would put you behind your class leader within a few laps; then once when it has. Just past pit entry when the fuel won't reach your box the time after next: in a race with the service, in practice and test drives with the reason",
            new BoxAheadFact(BoxAheadCall.Fuel) { Service = new PitPlan(false, 37) }, new BoxAheadFact(BoxAheadCall.PracticeFuel), new BoxAheadFact(BoxAheadCall.Within, 3), new BoxAheadFact(BoxAheadCall.Within, 1), new BoxAheadFact(BoxAheadCall.Missed),
            new BoxAheadFact(BoxAheadCall.Catching)), true, [Moment.OnChange, Moment.Straight]),
        new("boxReminder", "Box, box", Ex("on the lap you're coming in, after the box call: as you enter the call window before pit entry, racing or not; on an oval, at spot 2",
            new BoxReminderFact()), true, [Moment.OnChange]),
        new("fuel", "Fuel to the end", Ex("at the line once it can tell, when it changes, and leaving the box; races. Short means short of the laps left; within the close mark it's said in litres; in a timed race, the leader's extra lap when it would leave you short",
            new FuelFact(23.4, 20, true, false), new FuelFact(20.3, 20, true, false) { CloseLaps = 0.5, LitresPerLap = 3.65 },
            new FuelFact(19.8, 20, true, false) { CloseLaps = 0.5, LitresPerLap = 3.65 },
            new FuelFact(20.7, 20, true, false) { CloseLaps = 0.5, LitresPerLap = 3.65, ExtraLapGainS = 0.3 },
            new FuelFact(17.2, 20, true, false)), true, [Moment.OnChange]),
        new("fuelWindow", "Fuel window", Ex("races, at the line: once a stint, when boxing that lap adds no stop even at your highest burn of the last 5 laps; and the least laps you can stop early over the race (said on the grid and leaving the box) when they change by more than your burn's spread explains; each line while it's open, the stop's fuel and tyres set in iRacing, silently, until you change the fuel yourself",
            new FuelWindowFact(31), new SpareFact(9, 12, 61), new SpareFact(0, 2, 61), new SpareFact(30, 1, 40, 2)), true, [Moment.OnChange]),
        new("cautionStrategy", "Pit call under caution", Ex("fuel to the flag and the tyre sets shared over the green laps left; skipped once you've pitted",
            new StrategyFact(new FuelFact(17.2, 20, true, true), new TyreStintFact(1, 9, 12.4), 2.9),
            new StrategyFact(new FuelFact(9, 40, false, true), new TyreStintFact(2, 14, 12.1), 2.9),
            new StrategyFact(new FuelFact(22.4, 20, true, true), new TyreStintFact(1, 9, 12.4), 2.9)), true, [Moment.OnChange, Moment.CautionFirstLine, Moment.CautionAfterPits]),
        new("pitService", "Pit service", Ex("on entering pit road from the track",
            new PitServiceFact(PitService.Tyres | PitService.Fuel | PitService.Tearoff, 40), new PitServiceFact(PitService.None, 0)), true, [Moment.OnChange]),
        new("pitBox", "Pit box countdown", Ex("seconds to your stall at the pit speed limit",
            new PitBoxFact(5, First: true), new PitBoxFact(3, First: false), new PitBoxFact(2, First: false), new PitBoxFact(1, First: false)), true, [Moment.OnChange]),
        new("tyres", "Tyres vs track", Ex("once, when the right tyre changes", new TyreFact(3, OnWets: true) { Rain = RainBand.None }, new TyreFact(5, OnWets: false, InCar: false) { Rain = RainBand.Light }), true, [Moment.OnChange]),
        new("wentOff", "Car ahead went off", Ex("a car ahead within 10 s, past the yellow call's range: once it's back up to speed, when it's towed, or your place once you've passed it",
            new WentOffFact(6, 0, 5.8, 0.9, false) { Name = "Smith" }, new WentOffFact(6, 0, 6.1, 2.4, true) { Name = "Smith" }, new TowedFact(9, 0) { Name = "Smith" }, new OffGainFact(13)), true, [Moment.Straight, Moment.OnChange]),
        new("positionGained", "After a pass", Ex("5 s after your last pass, once 0.5 s clear of the car passed; the gap only past 3 s; a place gained with the same car still ahead isn't a pass", new PassFact(4, 4, null, 0.3, IRatingAvailable: 14) { Name = "Smith", OwnPlace = 5 }, new PassFact(4, 2, 4.6, -0.2, IRatingAvailable: 33)), true, [Moment.OnChange]),
        new("incidents", "Incidents", Ex("each one, with your count. Official races: on the grid, the race's allowance (the laps you expect × the turns ÷ the corners per incident your desired safety rating needs), and each incident what's left of it. Hosted races: when your rate is over the first penalty spread over the race, the clean laps to get it back, and at the next spot after the lap that brings you back, that it is. Within 4 of a penalty or the DQ, how close",
            new IncidentAllowanceFact(6), new IncidentFact(1, 1, null, null, 5), new IncidentFact(4, 10, null, null, -4),
            new IncidentFact(1, 6, (25, false), 3), new IncidentFact(4, 22, (25, false), null), new IncidentRateBackFact()), true, [Moment.OnChange]),
        new("sessionTiming", "Session timing", Ex(null, new GridUpFact(), new TimeLeftFact(60, SessionType.Race, Gridding: true),
            new TimeLeftFact(30, SessionType.Race, Gridding: true), new GriddingClosedFact(), new TimeLeftFact(300, SessionType.Practice, Gridding: false)), true, [Moment.OnChange]),
        new("gridAlarm", "Grid alarm", Ex("an alarm, not this line: three beeps every second while you're out of the car in gridding, from its first second, never over the engineer; the spoken countdown steps aside", new GridAlarmFact(10)), true, [Moment.OnChange]),
        new("sessionBest", "Fastest lap of the session", Ex("races and practice, green laps from lap 2; once the chunk of cars crossing the line is across; the first only sets the mark",
            new BestLapFact(29.98, 3, Mine: false, SessionBest: true), new BestLapFact(29.91, null, Mine: true, SessionBest: true)), true, [Moment.Straight, Moment.OnChange]),
        new("personalBest", "Your best lap", Ex("races and practice, when you beat your best this session", new BestLapFact(30.12, null, Mine: true, SessionBest: false)), true, [Moment.Straight, Moment.OnChange]),
        new("familiarDrivers", "Drivers you've raced", Ex(null, new FamiliarDriversFact(
            [new FamiliarDriver(1, "Sam Smith", 2, "Spa", null, null), new FamiliarDriver(2, "Ana Lopez", 1, "Spa", null, null)])), true, [Moment.Joining]),
        new("practiceProgress", "Practice: what's known", Ex("in practice, when your laps make a race briefing line Known, and what to get next",
            new PracticeProgressFact(["Fuel", "Lap pace"], "a lap through pit lane at the limit, no stop"),
            new PracticeProgressFact(["Fill rate", "Box in and out"], null)), true, [Moment.OnChange]),
        new("paceCar", "Pace car", Ex(null, new PaceCarFact(true), new PaceCarFact(false)), true, [Moment.OnChange]),
        new("paceCarAt", "Where the pace car is", Ex("ovals, race cautions: at each turn and straight until you've caught the pack; quiet on pit road",
            new PaceCarAtFact(OvalSpot.Turn2), new PaceCarAtFact(OvalSpot.BackStraight), new PaceCarAtFact(OvalSpot.Turn3)), true, [Moment.OnChange]),
        new("getReady", "Get ready for the green", Ex("ovals, races: iRacing holds the green, 13 to 25 s before it and before the pace car pits", new GetReadyFact()), true, [Moment.OnChange]),
        new("answer", "Answers to your requests", Ex("what you asked on the question key, from the race as it's said. When asked: as soon as Soma has heard you; Call window: in the next one, rendered while it waits (at your next line if none opens)",
            new AnswerFact(AskRequests.Starting[4], new FuelFact(23.4, 20, true, false).ToSpeech())), true, [Moment.WhenAsked, Moment.Straight]),
        new("sayAgain", "Say again", Ex("a question on the key that asks for none of your requests (a note never gets it)", new AnswerFact(null, AnswerFact.SayAgain)), true, [Moment.WhenAsked, Moment.Straight]),
        new("somaReady", "Soma ready", "Soma ready. (once when Soma starts)", true, [Moment.OnChange]),
        new("connected", "Connected", "Connected (when iRacing connects)", true, [Moment.OnChange]),
        new("sessionChanged", "Session changed", Ex("practice to qualifying, server switch", new SessionChangedFact()), true, [Moment.OnChange]),
        new("iRatingLine", "iRating line", Ex("estimate, your class; races only", new IRatingLineFact(15, 30)), true, [Moment.Joining, Moment.RaceStart]),
        new("strengthOfField", "Strength of field", Ex("races only", new StrengthOfFieldFact(1893, 15, 30)), true, [Moment.Joining, Moment.RaceStart]),
    ];

    /// <summary>Sample calls in their real wording, joined; a hand-written note in brackets.</summary>
    private static CarPitsFact Pits(CarPitsMoment moment, double aheadS, StopKind stop) =>
        new(moment, 7, 8, aheadS, stop, new CarExit(0, 0, 0)) { Name = "Smith" };

    private static string Ex(string? note, params EventFact[] samples)
    {
        string said = string.Join(" · ", samples.Select(f => f.ToSpeech().Replace("\n", " / ", StringComparison.Ordinal)));
        return note is null ? said : $"{said} ({note})";
    }

    /// <summary>How long the page waits for the question key's buttons.</summary>
    private const int QuestionKeyWaitMs = 15_000;

    private readonly HttpListener _listener = new();
    private readonly SettingsStore _settings;
    private readonly Func<object> _status;
    private readonly Action<string, double> _preview;
    private readonly Action _requestStop;
    private readonly TrackMaps _maps;
    /// <summary>A track's call windows at the current setting, from the race database.</summary>
    private readonly Func<int, List<StraightWindow>> _straights;
    /// <summary>The live recording, then finished ones, into races.db in the background (the header's Refresh, 12-19; the
    /// scan button, 12-10); false when one is already running.</summary>
    private readonly Func<bool> _refresh;
    /// <summary>Environment.TickCount64 of the last page poll (/api/state); 0 = none yet.</summary>
    private long _lastPageMs;

    private readonly OpenPages _pages = new();

    /// <summary>Soma is stopping because its window closed (not a stop request or Ctrl+C).</summary>
    public bool ClosedByWindow { get; private set; }

    /// <summary>Milliseconds since a page last asked for the state; null if none has.</summary>
    public long? MsSinceLastPage =>
        Volatile.Read(ref _lastPageMs) is var last and > 0 ? Environment.TickCount64 - last : null;
    private readonly string _pagePath;
    private readonly BriefingSource _briefing;
    private readonly DebriefSource _debrief;
    private readonly SetupsSource _setups;
    private readonly WeatherSource _weather;
    private readonly Task _loop;
    private readonly CancellationTokenSource _stop = new();

    public WebUi(SettingsStore settings, Func<object> status, Action<string, double> preview, Action stop, TrackMaps maps,
        Func<int, List<StraightWindow>> straights, Func<bool> refresh, BriefingSource briefing, DebriefSource debrief, SetupsSource setups,
        WeatherSource weather)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _status = status ?? throw new ArgumentNullException(nameof(status));
        _preview = preview ?? throw new ArgumentNullException(nameof(preview));
        _requestStop = stop ?? throw new ArgumentNullException(nameof(stop));
        _maps = maps ?? throw new ArgumentNullException(nameof(maps));
        _straights = straights ?? throw new ArgumentNullException(nameof(straights));
        _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
        _briefing = briefing ?? throw new ArgumentNullException(nameof(briefing));
        _debrief = debrief ?? throw new ArgumentNullException(nameof(debrief));
        _setups = setups ?? throw new ArgumentNullException(nameof(setups));
        _weather = weather ?? throw new ArgumentNullException(nameof(weather));
        _pagePath = Path.Combine(AppContext.BaseDirectory, "ui", "settings.html");
        _listener.Prefixes.Add(Url);
        _listener.Start();
        _loop = Task.Run(() => Serve(_stop.Token));
        // An error the serve loop doesn't expect ends it; Soma runs on with no page server (12-30), so say so in the log.
        _ = _loop.ContinueWith(t => Log.Error("settings page: stopped serving, restart Soma", t.Exception!), CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // the listener's stop ends the pending accept with an exception; nothing to do
        }
        _listener.Close();
        _stop.Dispose();
    }

    private async Task Serve(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().WaitAsync(stop).ConfigureAwait(false);
            }
            catch (Exception e) when (e is HttpListenerException or OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            try
            {
                Handle(context);
            }
            catch (ObjectDisposedException) when (stop.IsCancellationRequested)
            {
                return; // a request that landed as Soma stopped (12-23: logged as an error at every close); nothing to answer
            }
            catch (Exception e) when (e is JsonException or ArgumentException or IOException or HttpListenerException
                or KeyNotFoundException or InvalidOperationException)
            {
                Log.Error($"settings page: {context.Request.HttpMethod} {context.Request.Url?.AbsolutePath}", e);
                TryRespond(context, 400, e.Message);
            }
        }
    }

    /// <summary>The 400 after a failed request. The failure may be the page itself gone mid-answer (12-30: a reader that hung up
    /// 60 bytes into a 2 MB pit wall timeline); answering it again then throws too, and that throw ended the serve loop, leaving
    /// Soma running with no page server. A page that's gone has nothing to be told.</summary>
    private static void TryRespond(HttpListenerContext context, int code, string message)
    {
        try
        {
            Respond(context, code, "text/plain", message);
        }
        catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            Log.Info($"settings page: {context.Request.Url?.AbsolutePath}: the page went away before its answer ({e.Message})");
        }
    }

    private void Handle(HttpListenerContext context)
    {
        string path = context.Request.Url?.AbsolutePath ?? "/";
        if (context.Request.HttpMethod != "POST")
        {
            HandleGet(context, path);
        }
        else if (IsJson(context.Request))
        {
            HandlePost(context, path);
        }
        else
        {
            // Every POST is JSON: a page on another site can't send that without a preflight the
            // listener never answers, so it can't change settings or stop Soma.
            Respond(context, 415, "text/plain", "JSON only");
        }
    }

    private void HandleGet(HttpListenerContext context, string path)
    {
        switch (path)
        {
            case "/":
                Respond(context, 200, "text/html; charset=utf-8", File.ReadAllText(_pagePath));
                break;
            // The installed app's name and icon; fixed names only, nothing from the request reaches the disk.
            case "/manifest.webmanifest":
                RespondFile(context, "application/manifest+json", "manifest.webmanifest");
                break;
            case "/icon-192.png":
                RespondFile(context, "image/png", "icon-192.png");
                break;
            case "/icon-512.png":
                RespondFile(context, "image/png", "icon-512.png");
                break;
            case "/tiles.js":
                RespondFile(context, "text/javascript; charset=utf-8", "tiles.js");
                break;
            case "/briefing.js":
                RespondFile(context, "text/javascript; charset=utf-8", "briefing.js");
                break;
            case "/debrief.js":
                RespondFile(context, "text/javascript; charset=utf-8", "debrief.js");
                break;
            case "/setups.js":
                RespondFile(context, "text/javascript; charset=utf-8", "setups.js");
                break;
            case "/picker.js":
                RespondFile(context, "text/javascript; charset=utf-8", "picker.js");
                break;
            // The pit wall (12-30): its page, its script, the video's pop-out window.
            case "/pitwall":
                RespondFile(context, "text/html; charset=utf-8", "pitwall.html");
                break;
            case "/pitwall.js":
                RespondFile(context, "text/javascript; charset=utf-8", "pitwall.js");
                break;
            case "/makes.js": // the car makers' marks on the pit wall (12-31)
                RespondFile(context, "text/javascript; charset=utf-8", "makes.js");
                break;
            case "/pitwall-video.html":
                RespondFile(context, "text/html; charset=utf-8", "pitwall-video.html");
                break;
            case "/api/pitwall/sessions":
            case "/api/pitwall":
                RespondPitWall(context, path);
                break;
            case PitWallVideoRoutes.List:
                RespondPitWallVideos(context, path);
                break;
            case "/api/briefing/options":
            case "/api/briefing":
                RespondBriefing(context, path);
                break;
            case "/api/turns":
                RespondTurns(context);
                break;
            case "/api/sections":
                RespondSections(context);
                break;
            case "/api/debrief/sessions":
            case "/api/debrief":
            case "/api/debrief/weather":
            case "/api/debrief/against":
                RespondDebrief(context, path);
                break;
            case "/api/setups":
                RespondSetups(context);
                break;
            case "/api/tracks":
                Respond(context, 200, "application/json", JsonSerializer.Serialize(
                    TrackMaps.Options(_maps.Known(), RecordedTracks()).Select(t => new { id = t.Id, name = t.Name }), SettingsStore.Json));
                break;
            case "/api/trackmap":
                int trackId = int.TryParse(context.Request.QueryString["id"], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int id) ? id : 0;
                TrackMap? map = _maps.Get(trackId);
                Respond(context, map is null ? 404 : 200, "application/json", JsonSerializer.Serialize(map, SettingsStore.Json));
                break;
            case "/api/straights":
                int straightsId = int.TryParse(context.Request.QueryString["id"], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int sid) ? sid : 0;
                Respond(context, 200, "application/json", JsonSerializer.Serialize(
                    sid > 0 ? _straights(straightsId).Select(w => new { start = w.Start, end = w.End }) : [], SettingsStore.Json));
                break;
            case "/api/heard/clip":
                RespondHeardClip(context);
                break;
            case "/api/state":
                Volatile.Write(ref _lastPageMs, Environment.TickCount64);
                _pages.Seen(context.Request.QueryString["page"], Environment.TickCount64);
                Respond(context, 200, "application/json", State());
                break;
            default:
                Respond(context, 404, "text/plain", "not found");
                break;
        }
    }

    /// <summary>The briefing's strategy (12-13): his choice, and whether he's confirmed it for this track and car. A new
    /// choice is unconfirmed until he ticks it again. Asked as the briefing is (its length and inputs), so a confirmed pick
    /// takes the strategy's stops as the briefing shows them (A1, 12-30).</summary>
    private void SetStrategy(HttpListenerContext context)
    {
        BriefingAsk ask = BriefingAskOf(context.Request);
        StrategyChoice choice = JsonSerializer.Deserialize<StrategyChoice>(ReadBody(context), SettingsStore.Json)
            ?? throw new ArgumentException("empty strategy");
        if (!Enum.IsDefined(choice.Strategy))
        {
            throw new ArgumentException("unknown strategy");
        }
        SomaSettings current = _settings.Current;
        // The briefing is worked out only when there's a saved plan for it to change (it reads races.db).
        bool planned = choice.Confirmed && current.RacePlans.Any(p => p.SavedAs(ask.TrackId, ask.CarId, ask.Laps, ask.Minutes));
        _settings.Update(Picked(current, ask, choice, planned ? _briefing.Report(ask, current).Strategies : [], DateTime.UtcNow));
        Log.Info($"strategy: {choice.Strategy}{(choice.Costed ? " (costed)" : "")}{(choice.Confirmed ? $", confirmed for track {ask.TrackId}, car {ask.CarId}" : ", not confirmed")}");
        Respond(context, 200, "application/json", "{}");
    }

    /// <summary>A strategy picked on the briefing: which, confirmed or not, and its costed twin or the plain one (12-29).</summary>
    internal sealed record StrategyChoice(Strategy Strategy, bool Confirmed, bool Costed = false);

    /// <summary>The settings after a pick: the strategy, its costed twin or not, confirmed for this track and car or not. Confirmed,
    /// the plan saved for the briefing's race length races it with its own stops (<see cref="SavedRacePlan.Racing"/>; A1, 12-30:
    /// on the Motegi grid the plan saved the day before named another strategy). <paramref name="lines"/>: the briefing's
    /// strategies as he saw them.</summary>
    internal static SomaSettings Picked(SomaSettings current, BriefingAsk ask, StrategyChoice choice, IReadOnlyList<StrategyLine> lines, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(ask);
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(lines);
        StrategyLine? line = choice.Confirmed ? lines.FirstOrDefault(l => l.Strategy == choice.Strategy && l.Costed == choice.Costed) : null;
        return current with
        {
            Strategy = choice.Strategy,
            StrategyCosted = choice.Costed,
            StrategyConfirmed = choice.Confirmed ? new StrategyConfirmation(ask.TrackId, ask.CarId, nowUtc) : null,
            RacePlans = line is null ? current.RacePlans : SavedRacePlan.Racing(current.RacePlans, ask, line, nowUtc),
        };
    }

    /// <summary>Save race plan (12-14, his): the briefing's inputs for this track and car (asked as the briefing is), its
    /// strategy confirmed, and its qualifying leave-by time for the live countdown, all at once.</summary>
    private void SaveRacePlan(HttpListenerContext context)
    {
        BriefingAsk ask = BriefingAskOf(context.Request);
        StrategyChoice choice = JsonSerializer.Deserialize<StrategyChoice>(ReadBody(context), SettingsStore.Json)
            ?? throw new ArgumentException("empty race plan");
        if (!Enum.IsDefined(choice.Strategy))
        {
            throw new ArgumentException("unknown strategy");
        }
        SomaSettings current = _settings.Current;
        BriefingReport report = _briefing.Report(ask, current);
        double? leaveBy = report.QualiLeaveByS;
        StrategyLine? line = report.Strategies.FirstOrDefault(l => l.Strategy == choice.Strategy && l.Costed == choice.Costed);
        (int[] stopLaps, bool[] stopTyres) = line is null ? ([], []) : SavedRacePlan.StopsOf(line);
        DateTime now = DateTime.UtcNow;
        _settings.Update(current with
        {
            Strategy = choice.Strategy,
            StrategyCosted = choice.Costed,
            StrategyConfirmed = new StrategyConfirmation(ask.TrackId, ask.CarId, now),
            RacePlans = SavedRacePlan.Saving(current.RacePlans, SavedRacePlan.From(ask, now) with
            {
                Strategy = choice.Strategy, StopLaps = stopLaps, StopTyres = stopTyres, QualiLeaveByS = leaveBy,
                Costed = choice.Costed, TyreSPerLap = line?.TyreSPerLap ?? 0,
                QualiRunLaps = report.QualiRun, QualiLapS = report.TypicalLapS,
            }),
        });
        Log.Info($"race plan saved: track {ask.TrackId}, car {ask.CarId}, {choice.Strategy}{(choice.Costed ? " (costed)" : "")} confirmed, leave-by {(leaveBy is { } t ? Num.Clock(t) : "none")}");
        Respond(context, 200, "application/json", "{}");
    }

    /// <summary>The race briefing tab (Chris, 12-11): the tracks and cars in races.db, or one's briefing.</summary>
    /// <summary>A question's clip by its number in the Heard list (01-01): the page names no file, so it can't ask for another.</summary>
    private void RespondHeardClip(HttpListenerContext context)
    {
        bool numbered = long.TryParse(context.Request.QueryString["n"], System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out long seq);
        if (!numbered || Heard?.ClipOf(seq) is not { } wav || !File.Exists(wav))
        {
            Respond(context, 404, "text/plain", "no such clip");
            return;
        }
        try
        {
            Respond(context, 200, "audio/wav", File.ReadAllBytes(wav));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"question clip not read: {wav}", e);
            Respond(context, 500, "text/plain", "clip not read");
        }
    }

    private void RespondBriefing(HttpListenerContext context, string path)
    {
        try
        {
            object body = path == "/api/briefing/options" ? _briefing.Options() : _briefing.Report(BriefingAskOf(context.Request), _settings.Current);
            Respond(context, 200, "application/json", JsonSerializer.Serialize(body, SettingsStore.Json));
        }
        catch (Microsoft.Data.Sqlite.SqliteException e)
        {
            Log.Error("race briefing: races.db not read", e);
            Respond(context, 503, "text/plain", "races.db can't be read: " + e.Message);
        }
    }

    /// <summary>The page's settings, with what the page doesn't edit kept from the current ones: the strategy, the
    /// qualifying leave-by, the race plans (the briefing's, 12-13, 12-14) and the track's turns (the Track tab's).
    /// The page sends its whole copy, maybe older; PageTests checks every setting the panel doesn't show is kept here.</summary>
    internal static SomaSettings FromPage(SomaSettings page, SomaSettings current)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(current);
        return page with
        {
            Strategy = current.Strategy,
            StrategyCosted = current.StrategyCosted,
            StrategyConfirmed = current.StrategyConfirmed,
            RacePlans = current.RacePlans,
            TrackTurns = current.TrackTurns,
            TrackSections = current.TrackSections,
            QuestionButtons = current.QuestionButtons, // set by holding the buttons (/api/question/bind)
            QuestionMicName = current.QuestionMicName, // set by its own list (/api/question/mic)
            Asks = current.Asks, // the Ask tab's own save (/api/asks)
            Unknown = current.Unknown,
        };
    }

    /// <summary>The Debrief tab (12-18, his): the sessions he drove, or one session's data; fuel cost from his settings.</summary>
    private void RespondDebrief(HttpListenerContext context, string path)
    {
        try
        {
            if (path == "/api/debrief/sessions")
            {
                Respond(context, 200, "application/json", JsonSerializer.Serialize(_debrief.Sessions(), SettingsStore.Json));
                return;
            }
            System.Collections.Specialized.NameValueCollection q = context.Request.QueryString;
            SessionKey key = SessionKey.Of(q["rec"], q["sub"], q["num"]);
            if (path == "/api/debrief/against")
            {
                DebriefVersus? against = int.TryParse(q["car"], NumberStyles.None, CultureInfo.InvariantCulture, out int car)
                    ? _debrief.Against(key.Recording, key.SubsessionId, key.SessionNum, car) : null;
                Respond(context, against is null ? 404 : 200, "application/json", JsonSerializer.Serialize(against, SettingsStore.Json));
                return;
            }
            DebriefReport? report = _debrief.Report(key.Recording, key.SubsessionId, key.SessionNum, _settings.Current.FuelCostSPerKg,
                _settings.Current.DebriefSlowPercent, BriefingSource.RulesOf(_settings.Current),
                track => TrackTurnsSaved.For(_settings.Current.TrackTurns, track, _maps.TurnPicks),
                _settings.Current.TrackSections);
            // The weather comes from the recording, which takes a few seconds the first time: the page asks for it after drawing the rest.
            object? answer = path == "/api/debrief/weather" && report is not null ? _weather.Report(key, report) : report;
            Respond(context, report is null ? 404 : 200, "application/json", JsonSerializer.Serialize(answer, SettingsStore.Json));
        }
        catch (Exception e) when (e is CorruptRecordingException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Error("debrief: recording not read", e);
            Respond(context, 503, "text/plain", "the recording can't be read: " + e.Message);
        }
        catch (Microsoft.Data.Sqlite.SqliteException e)
        {
            Log.Error("debrief: races.db not read", e);
            Respond(context, 503, "text/plain", "races.db can't be read: " + e.Message);
        }
    }

    /// <summary>The pit wall (12-30): the sessions to pick from, or one session's timeline, gzipped as it's kept (202 while it builds).</summary>
    private void RespondPitWall(HttpListenerContext context, string path)
    {
        if (PitWall is not { } pitWall)
        {
            Respond(context, 503, "application/json", "{\"error\":\"the pit wall isn't ready\"}");
            return;
        }
        try
        {
            PitWallAnswer answer = path == "/api/pitwall/sessions" ? pitWall.Sessions(PitWallVideos?.Counts())
                : pitWall.Get(context.Request.QueryString["key"], context.Request.QueryString["session"]);
            if (!answer.Gzipped)
            {
                Respond(context, answer.Code, "application/json", answer.Body);
            }
            else if (context.Request.Headers["Accept-Encoding"]?.Contains("gzip", StringComparison.OrdinalIgnoreCase) == true)
            {
                context.Response.Headers["Content-Encoding"] = "gzip";
                Respond(context, answer.Code, "application/json", answer.Body);
            }
            else
            {
                Respond(context, answer.Code, "application/json", PitWallSource.Unzipped(answer.Body));
            }
        }
        catch (Microsoft.Data.Sqlite.SqliteException e)
        {
            Log.Error("pit wall: races.db not read", e);
            Respond(context, 503, "application/json", JsonSerializer.Serialize(new { error = "races.db can't be read: " + e.Message }));
        }
    }

    /// <summary>The pit wall's videos (12-30): a recording's list (GET), or attach, detach and a sync point (POST, JSON), each
    /// answered with <c>{error}</c> when refused (<see cref="PitWallVideoRoutes"/>).</summary>
    private void RespondPitWallVideos(HttpListenerContext context, string path)
    {
        if (PitWallVideos is not { } videos)
        {
            Respond(context, 503, "application/json", "{\"error\":\"the pit wall isn't ready\"}");
            return;
        }
        if (context.Request.HttpMethod != "POST")
        {
            Respond(context, PitWallVideoRoutes.Get(videos, context.Request.QueryString["key"]), "application/json");
            return;
        }
        if (context.Request.ContentLength64 > MaxBodyBytes)
        {
            Respond(context, 400, "application/json", $"{{\"error\":\"request over {MaxBodyBytes} bytes\"}}");
            return;
        }
        Respond(context, PitWallVideoRoutes.Post(videos, path, ReadBody(context)), "application/json");
    }

    private static void Respond(HttpListenerContext context, PitWallAnswer answer, string type) =>
        Respond(context, answer.Code, type, answer.Body);

    /// <summary>The Setups tab (12-24, his): two sessions' setups side by side.</summary>
    private void RespondSetups(HttpListenerContext context)
    {
        System.Collections.Specialized.NameValueCollection q = context.Request.QueryString;
        try
        {
            SetupsReport report = _setups.Report(SessionKey.Parse(q["a"]), SessionKey.Parse(q["b"]));
            Respond(context, 200, "application/json", JsonSerializer.Serialize(report, SettingsStore.Json));
        }
        catch (Exception e) when (e is CorruptRecordingException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Error("setups: recording not read", e);
            Respond(context, 503, "text/plain", "a recording can't be read: " + e.Message);
        }
    }

    /// <summary>Pick a saved plan (it becomes his pick for its track and car) or delete it (12-19, the picker). A plan
    /// is named by its track, car and the time it was saved.</summary>
    private void ChangeRacePlan(HttpListenerContext context, bool delete)
    {
        PlanRef which = JsonSerializer.Deserialize<PlanRef>(ReadBody(context), SettingsStore.Json) ?? throw new ArgumentException("empty plan");
        SomaSettings current = _settings.Current;
        SavedRacePlan plan = current.RacePlans.FirstOrDefault(p => p.Is(which.TrackId, which.CarId) && p.SavedUtc == which.SavedUtc.ToUniversalTime())
            ?? throw new ArgumentException("no such plan");
        // A plan picked is his strategy too, so the briefing's Race this shows the strategy the plan races (A1's twin, 12-30).
        _settings.Update(delete ? current with { RacePlans = [.. current.RacePlans.Where(p => p != plan)] } : current with
        {
            RacePlans = [.. current.RacePlans.Select(p => p == plan ? p with { PickedUtc = DateTime.UtcNow } : p)],
            Strategy = plan.Strategy,
            StrategyCosted = plan.Costed,
            StrategyConfirmed = new StrategyConfirmation(plan.TrackId, plan.CarId, DateTime.UtcNow),
        });
        Log.Info($"race plan {(delete ? "deleted" : "picked")}: track {plan.TrackId}, car {plan.CarId}, saved {plan.SavedUtc:u}");
        Respond(context, 200, "application/json", "{}");
    }

    /// <summary>A track's turns (12-18): Soma's picks from the map, and his edited list if he has one.</summary>
    private void RespondTurns(HttpListenerContext context)
    {
        int id = int.TryParse(context.Request.QueryString["id"], System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int t) ? t : 0;
        double[] auto = _maps.TurnPicks(id);
        double[]? saved = _settings.Current.TrackTurns.LastOrDefault(s => s.TrackId == id)?.Pcts;
        Respond(context, 200, "application/json", JsonSerializer.Serialize(new { auto, saved }, SettingsStore.Json));
    }

    /// <summary>His turns for a track (a click removes or adds one); no list puts Soma's picks back.</summary>
    private void SaveTurns(HttpListenerContext context)
    {
        TrackPctsAsk ask = JsonSerializer.Deserialize<TrackPctsAsk>(ReadBody(context), SettingsStore.Json) ?? throw new ArgumentException("empty turns");
        if (ask.TrackId <= 0)
        {
            throw new ArgumentException("a track is needed");
        }
        SomaSettings current = _settings.Current;
        TrackTurnsSaved[] others = [.. current.TrackTurns.Where(s => s.TrackId != ask.TrackId)];
        _settings.Update(current with
        {
            TrackTurns = ask.Pcts is null ? others : [.. others.TakeLast(TrackTurnsSaved.MaxTracks - 1), new TrackTurnsSaved(ask.TrackId, TrackTurnsSaved.Clean(ask.Pcts))],
        });
        Log.Info($"turns: track {ask.TrackId}, {(ask.Pcts is null ? "back to Soma's" : $"{ask.Pcts.Length} saved")}");
        Respond(context, 200, "application/json", "{}");
    }

    private sealed record TrackPctsAsk(int TrackId, double[]? Pcts);

    /// <summary>A track's sections (12-20): Soma's picks from every session there, and his edited ones if he has them.</summary>
    private void RespondSections(HttpListenerContext context)
    {
        int id = int.TryParse(context.Request.QueryString["id"], System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int t) ? t : 0;
        List<double> auto = [];
        try
        {
            auto = id > 0 ? _debrief.AutoSections(id) : [];
        }
        catch (Microsoft.Data.Sqlite.SqliteException e)
        {
            Log.Error("sections: races.db not read", e);
        }
        double[]? saved = _settings.Current.TrackSections.LastOrDefault(s => s.TrackId == id)?.Pcts;
        Respond(context, 200, "application/json", JsonSerializer.Serialize(new { auto, saved }, SettingsStore.Json));
    }

    /// <summary>His sections for a track (a click removes or adds a cut); no list puts Soma's picks back.</summary>
    private void SaveSections(HttpListenerContext context)
    {
        TrackPctsAsk ask = JsonSerializer.Deserialize<TrackPctsAsk>(ReadBody(context), SettingsStore.Json) ?? throw new ArgumentException("empty sections");
        if (ask.TrackId <= 0)
        {
            throw new ArgumentException("a track is needed");
        }
        SomaSettings current = _settings.Current;
        TrackSectionsSaved[] others = [.. current.TrackSections.Where(s => s.TrackId != ask.TrackId)];
        _settings.Update(current with
        {
            TrackSections = ask.Pcts is null ? others
                : [.. others.TakeLast(TrackSectionsSaved.MaxTracks - 1), new TrackSectionsSaved(ask.TrackId, TrackSectionsSaved.Clean(ask.Pcts))],
        });
        Log.Info($"sections: track {ask.TrackId}, {(ask.Pcts is null ? "back to Soma's" : $"{ask.Pcts.Length} saved")}");
        Respond(context, 200, "application/json", "{}");
    }

    private sealed record PlanRef(int TrackId, int CarId, DateTime SavedUtc);

    private static BriefingAsk BriefingAskOf(HttpListenerRequest request)
    {
        static double? Number(string? s) => double.TryParse(s, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double v) && double.IsFinite(v) && v > 0 ? v : null;
        int track = (int)(Number(request.QueryString["track"]) ?? 0), car = (int)(Number(request.QueryString["car"]) ?? 0);
        if (track <= 0 || car <= 0)
        {
            throw new ArgumentException("track and car are needed");
        }
        int? laps = Number(request.QueryString["laps"]) is { } l and < 10_000 ? (int)l : null;
        double? minutes = Number(request.QueryString["minutes"]) is { } m and < 10_000 ? m : null;
        int? qLaps = Number(request.QueryString["qlaps"]) is { } ql and < 1000 ? (int)ql : null;
        double? qMinutes = Number(request.QueryString["qminutes"]) is { } qm and < 1000 ? qm : null;
        return new BriefingAsk(track, car, laps, minutes, request.QueryString["wet"] == "1")
        {
            Quali = qLaps is null && qMinutes is null ? null : new RaceLength(qLaps, qLaps is null ? qMinutes : null),
            QualiLastLapFinishes = request.QueryString["qfinish"] != "0",
            PitRule = request.QueryString["pits"] switch { "together" => PitRule.Together, "fuel" => PitRule.FuelThenTyres, _ => null },
            QualiRun = Number(request.QueryString["qrun"]) is { } qr and < 1000 ? (int)qr : null,
            QualiWindowEndS = Number(request.QueryString["qend"]) is { } qe and < SavedRacePlan.MaxClockS ? qe : 0,
            OverallLeaderLapS = Number(request.QueryString["lead"]) is { } ld and >= 10 and < 1000 ? ld : null,
            TankL = Number(request.QueryString["tank"]) is { } tk and >= 1 and < 1000 ? tk : null,
            BeforeGreenLaps = double.TryParse(request.QueryString["green"], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double g) && g is >= 0 and <= 5 ? g : null,
        };
    }

    private void HandlePost(HttpListenerContext context, string path)
    {
        switch (path)
        {
            case "/api/closing":
                Respond(context, 200, "application/json", "{}");
                StopIfNoPageIsLeft(context.Request.QueryString["page"]);
                break;
            case "/api/settings":
                SomaSettings next = JsonSerializer.Deserialize<SomaSettings>(ReadBody(context), SettingsStore.Json)
                    ?? throw new ArgumentException("empty settings");
                _settings.Update(FromPage(next, _settings.Current));
                Respond(context, 200, "application/json", State());
                break;
            // Stop Soma cleanly (recording flushed), for restarts from scripts.
            case "/api/strategy":
                SetStrategy(context);
                break;
            case "/api/raceplan":
                SaveRacePlan(context);
                break;
            case "/api/raceplan/pick":
                ChangeRacePlan(context, delete: false);
                break;
            case "/api/raceplan/delete":
                ChangeRacePlan(context, delete: true);
                break;
            case "/api/turns":
                SaveTurns(context);
                break;
            case "/api/sections":
                SaveSections(context);
                break;
            case PitWallVideoRoutes.Attach:
            case PitWallVideoRoutes.Detach:
            case PitWallVideoRoutes.Anchor:
                RespondPitWallVideos(context, path);
                break;
            case "/api/stop":
                Respond(context, 200, "application/json", "{}");
                Log.Info("stop requested from the settings page");
                _requestStop();
                break;
            case "/api/trackmap/redraw":
                RedrawMap(context);
                break;
            case "/api/tracks/scan":
                bool started = _maps.ScanInBackground();
                _ = _refresh(); // one already running reads the same recordings
                Respond(context, 202, "application/json", started ? "{\"started\":true}" : "{\"started\":false}");
                break;
            case "/api/question/bind":
                BindQuestionKey(context);
                break;
            case "/api/question/mic":
                PickQuestionMic(context);
                break;
            case "/api/asks":
                SaveAsks(context);
                break;
            case "/api/asks/check":
                CheckAsk(context);
                break;
            case "/api/refresh":
                Respond(context, 202, "application/json", _refresh() ? "{\"started\":true}" : "{\"started\":false}");
                break;
            case "/api/preview":
                using (JsonDocument doc = JsonDocument.Parse(ReadBody(context)))
                {
                    double speed = doc.RootElement.TryGetProperty("speed", out JsonElement sp) && sp.TryGetDouble(out double s) ? s : 1.0;
                    _preview(doc.RootElement.GetProperty("voice").GetString() ?? throw new ArgumentException("no voice"), speed);
                }
                Respond(context, 200, "application/json", "{}");
                break;
            default:
                Respond(context, 404, "text/plain", "not found");
                break;
        }
    }

    /// <summary>races.db's tracks; none when it can't be read (the traced maps still list).</summary>
    /// <summary>"Redraw from my best lap" (01-01, his): the track's map from his fastest clean laps in races.db, in the background.</summary>
    private void RedrawMap(HttpListenerContext context)
    {
        int trackId = int.TryParse(context.Request.QueryString["id"], System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int id) && id > 0 ? id : 0;
        if (trackId == 0)
        {
            Respond(context, 400, "application/json", "{\"started\":false}");
            return;
        }
        List<MapLap> laps;
        try
        {
            laps = _debrief.MapLaps(trackId, TrackMaps.MaxRedrawLaps);
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException)
        {
            Log.Error("track map: races.db laps not read for a redraw", e);
            laps = [];
        }
        bool started = _maps.RedrawInBackground(trackId, laps);
        Respond(context, 202, "application/json", started ? "{\"started\":true}" : "{\"started\":false}");
    }

    private List<(int Id, string Name)> RecordedTracks()
    {
        try
        {
            return _debrief.Tracks();
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException)
        {
            Log.Error("settings page: races.db tracks not read", e);
            return [];
        }
    }

    /// <summary>A window is closing (Chris, 12-08: the X closes Soma). A reload sends this too, and it may be one of two (12-25): stop
    /// only if no page is open <see cref="OpenPages.CloseGraceMs"/> later.</summary>
    private void StopIfNoPageIsLeft(string? page)
    {
        _pages.Closed(page);
        _ = Task.Delay(OpenPages.CloseGraceMs).ContinueWith(_ =>
        {
            if (!_pages.Any(Environment.TickCount64) && !ClosedByWindow)
            {
                Log.Info("settings window closed");
                ClosedByWindow = true;
                _requestStop();
            }
        }, TaskScheduler.Default);
    }

    /// <summary>Every setting at its default: the panel compares against these.</summary>
    private static readonly SomaSettings Defaults = new();

    private string State() => JsonSerializer.Serialize(new
    {
        settings = _settings.Current,
        defaults = Defaults, // the panel marks every value that isn't these (12-14, his: "if I can't see it, it doesn't exist")
        voices = VoiceBank.EnglishVoices(),
        facts = Catalog,
        status = _status(),
        scanningTracks = _maps.Scanning,
        trackRedraw = _maps.LastRedraw, // what the last "Redraw from my best lap" did (01-01)
        redrawingTrack = _maps.Redrawing,
        questionKeyWaiting = Wheel?.Capturing ?? false,
        mics = QuestionMic.Names(),
        ask = AskCatalog, // the Ask tab's subjects and pieces, from the one list (12-28)
        noteWordChecks = AskChecks.OfNoteWord(_settings.Current.NoteWord, _settings.Current.Asks).Select(c => c.Text), // the note word's hint (12-30)
    }, SettingsStore.Json);

    /// <summary>What the Ask tab offers: each subject with its group, each piece with its group and label.</summary>
    private static readonly object AskCatalog = new
    {
        subjects = AskPieces.Subjects.Select(s => new { key = s.Subject, label = s.Label, group = AskPieces.GroupOf(s.Subject) }).ToArray(),
        pieces = AskPieces.All.Select(e => new { key = e.Piece, group = e.Group, label = e.Label, example = e.Example }).ToArray(),
        starting = AskRequests.Starting,
    };

    /// <summary>The question mic picked from Windows' list ("" = Windows' default); Soma moves to it within 5 s.</summary>
    private void PickQuestionMic(HttpListenerContext context)
    {
        using JsonDocument doc = JsonDocument.Parse(ReadBody(context));
        string name = doc.RootElement.TryGetProperty("name", out JsonElement n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
        if (name.Length > 0 && !QuestionMic.Names().Contains(name) && name != _settings.Current.QuestionMicName)
        {
            Respond(context, 400, "application/json", "{\"error\":\"no such mic\"}");
            return;
        }
        _settings.Update(_settings.Current with { QuestionMicName = name });
        Respond(context, 200, "application/json", State());
    }

    /// <summary>The chat's mic button: a clip runs while it's held, as with the wheel's key (a lost let-go ends at 20 s).</summary>
    /// <summary>The Ask tab's requests, saved whole (12-28, his); cleaned by <see cref="SomaSettings.Checked"/>. A phrase another
    /// request has is refused here too, not only on the page.</summary>
    private void SaveAsks(HttpListenerContext context)
    {
        AsksBody body = JsonSerializer.Deserialize<AsksBody>(ReadBody(context), SettingsStore.Json) ?? throw new ArgumentException("no requests");
        AskRequest[] asks = AskRequests.Checked(body.Asks ?? []);
        string[] phrases = [.. asks.SelectMany(a => a.Phrases)];
        if (phrases.Length != phrases.Distinct().Count())
        {
            Respond(context, 400, "application/json", "{\"error\":\"a phrase is on two requests\"}");
            return;
        }
        _settings.Update(_settings.Current with { Asks = asks });
        Respond(context, 200, "application/json", State());
    }

    private sealed record AsksBody(AskRequest?[]? Asks);

    /// <summary>A phrase being typed for request <c>index</c>, against the saved requests and this session's drivers.</summary>
    private void CheckAsk(HttpListenerContext context)
    {
        AskDraft draft = JsonSerializer.Deserialize<AskDraft>(ReadBody(context), SettingsStore.Json) ?? throw new ArgumentException("no phrase");
        List<AskCheck> checks = AskChecks.Of(draft.Text, draft.Index, _settings.Current.Asks, Drivers?.Invoke() ?? [], _settings.Current.NoteWord);
        Respond(context, 200, "application/json", JsonSerializer.Serialize(new { checks, refused = AskChecks.Refuses(checks) }, SettingsStore.Json));
    }

    private sealed record AskDraft(string? Text, int Index);

    /// <summary>The question key (12-27): the next buttons held and let go on the wheel become it (Program saves it); the
    /// page shows the wait from <c>questionKeyWaiting</c>.</summary>
    private void BindQuestionKey(HttpListenerContext context)
    {
        if (Wheel is not { } wheel)
        {
            Respond(context, 409, "application/json", "{\"error\":\"no wheel reader in a replay\"}");
            return;
        }
        wheel.BeginCapture(QuestionKeyWaitMs);
        Respond(context, 202, "application/json", State());
    }

    private static string ReadBody(HttpListenerContext context)
    {
        if (context.Request.ContentLength64 > MaxBodyBytes)
        {
            throw new ArgumentException($"request over {MaxBodyBytes} bytes");
        }
        using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void Respond(HttpListenerContext context, int code, string type, string body) =>
        Respond(context, code, type, Encoding.UTF8.GetBytes(body));

    private static bool IsJson(HttpListenerRequest request) =>
        request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true;

    private static void RespondFile(HttpListenerContext context, string type, string name) =>
        Respond(context, 200, type, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "ui", name)));

    private static void Respond(HttpListenerContext context, int code, string type, byte[] bytes)
    {
        context.Response.StatusCode = code;
        context.Response.ContentType = type;
        context.Response.Headers["Cache-Control"] = "no-store";
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes);
        context.Response.Close();
    }

    internal sealed record FactInfo(string Key, string Label, string Example, bool Built, Moment[] Moments);
}
