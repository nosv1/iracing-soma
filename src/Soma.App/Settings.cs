using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Soma.App;

internal sealed record SomaSettings
{
    /// <summary>Settings this build doesn't know, kept as they were and saved back (12-20: the race build, older than Soma
    /// Dev, would have saved settings.json without his sections; any setting newer than the build saving was lost so).</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }

    public string SpotterVoice { get; init; } = "bf_emma";
    public string EngineerVoice { get; init; } = "bf_emma";
    /// <summary>Voice pace, times Kokoro's normal (12-09).</summary>
    public double SpotterSpeed { get; init; } = 1.0;
    public double EngineerSpeed { get; init; } = 1.0;

    /// <summary>Kokoro's threads (A3, 12-23), on the last cores; read when Soma starts.</summary>
    public int VoiceThreads { get; init; } = VoiceBank.DefaultThreads;
    /// <summary>Whisper's threads (his, 01-01: 4, at low priority), on the last cores; read when Soma starts.</summary>
    public int QuestionThreads { get; init; } = Transcriber.DefaultThreads;
    public double ClearHoldS { get; init; } = Spotter.DefaultClearHoldS;
    public double StillThereS { get; init; } = Spotter.DefaultStillThereIntervalS;
    public double CountDropHoldS { get; init; } = Spotter.DefaultCountDropHoldS;
    /// <summary>0 = clean voice, 1 = full team radio (band-limited, drive, squelch).</summary>
    public double RadioEffect { get; init; } = 0.5;
    /// <summary>Squelch static at the start and end of each call: 0 none, 1 loud.</summary>
    public double Squelch { get; init; } = 0.5;
    /// <summary>Overall volume of both voices: 0 silent, 1 normal, 2 louder (soft-limited).</summary>
    public double Volume { get; init; } = 1;
    /// <summary>The question key on the wheel (his, 12-27): one button or several held together; set on the page by holding
    /// them. None: no clips.</summary>
    public WheelButton[] QuestionButtons { get; init; } = [];
    /// <summary>The mic for questions, as Windows names it (his, 12-27: the Quest's in VR); empty for Windows' default.</summary>
    public string QuestionMicName { get; init; } = "";
    /// <summary>His requests, built on the Ask tab (his, 12-28): phrases, what each is about, the pieces said. The starting
    /// ones until he changes them.</summary>
    public AskRequest[] Asks { get; init; } = [.. AskRequests.Starting];
    /// <summary>A clip that starts with this word is a note (his, 12-30: "I can prefix a note with a prefix word, note (or some
    /// other more unique sounding word)"): kept and shown, never answered.</summary>
    public string NoteWord { get; init; } = Hearing.DefaultNoteWord;
    public Dictionary<FactKind, Moment[]> Facts { get; init; } = DefaultFacts();
    /// <summary>Race milestones (Chris, 12-09: his to set): laps left, and percent of the race left.</summary>
    public int[] MilestoneLaps { get; init; } = [10, 5, 3, 1];
    public int[] MilestonePercents { get; init; } = [50, 25];

    /// <summary>After a pass (Chris, 12-09): said once this far clear of the car passed; cars ahead
    /// within the group gap of each other are named as a group (0 = never).</summary>
    public double PassClearS { get; init; } = PassWatch.DefaultClearOfPassedS;
    /// <summary>After a pass, a gap up to this he can see, so it isn't said (his, 12-10).</summary>
    public double PassVisibleS { get; init; } = PassWatch.DefaultVisibleS;
    /// <summary>A car's typical lap (his, 12-10): its last this-many green laps, this many dropped at each end.</summary>
    public int PaceLaps { get; init; } = PaceWindow.DefaultLaps;
    /// <summary>"At this pace, the leader will lap you" only this many laps out (12-10).</summary>
    public int LappedWithinLaps { get; init; } = PaceWatch.DefaultLappedWithinLaps;
    /// <summary>Box ahead of the leader (12-13, his): said this many laps before the window closes, with this much clear.</summary>
    public int BoxAheadWithinLaps { get; init; } = BoxAheadWatch.DefaultWithinLaps;
    public double BoxAheadMarginS { get; init; } = BoxAheadWatch.DefaultMarginS;
    /// <summary>Tyres in the stop it counts (sequential service); 0 = fuel only.</summary>
    public double BoxAheadTyresS { get; init; } = BoxAheadWatch.DefaultTyresS;
    /// <summary>Tyres when they go on with the fuel (IMSA rules, 12-23); 0 = fuel only.</summary>
    public double TogetherTyresS { get; init; } = BoxAheadWatch.DefaultTogetherTyresS;
    /// <summary>Tyres when the fill is over this share of the tank, percent (12-13, his: 50).</summary>
    /// <summary>A set lasts this share of the car's tank as built (his, 12-14: 150 %, the Merc's 159 L).</summary>
    public double TyreLifePercent { get; init; } = BoxAheadWatch.DefaultTyreLifePercent;
    /// <summary>"Box, box": the call window this many before pit entry (12-13, his: 1 or 2).</summary>
    public int BoxReminderWindows { get; init; } = BoxReminder.DefaultWindowsBefore;
    /// <summary>"Box, box" on an oval (01-01, his): 0 at spot 2, 1 at the call window as on a road course.</summary>
    public int BoxReminderOvalAt { get; init; }
    /// <summary>His race strategy (12-13, the briefing's choice); Full, then even by default (his, 12-27).</summary>
    public Strategy Strategy { get; init; } = Strategy.FullThenEvenSpare;
    /// <summary>His pick is the strategy's costed twin (12-29, his: listed below the plain ones): its tyres chosen by price.</summary>
    public bool StrategyCosted { get; init; }
    /// <summary>Full, then even: minutes of fuel over the even split at a stop that isn't the last (his, 12-27).</summary>
    public double StrategySpareMinutes { get; init; } = BoxAheadWatch.DefaultSpareMinutes;
    /// <summary>He confirmed the strategy for a track and car (12-13): Soma then sets the stop's fuel and tyres when it
    /// calls it. Null: not confirmed.</summary>
    public StrategyConfirmation? StrategyConfirmed { get; init; }
    /// <summary>His saved race plans (12-14, "a save race plan button"): the briefing's inputs per track, car and race
    /// length (12-19, a picker), newest last, at most <see cref="SavedRacePlan.Max"/>.</summary>
    public SavedRacePlan[] RacePlans { get; init; } = [];
    /// <summary>His turns per track (12-18: Soma picks them, he clicks to remove or add); a track not here uses Soma's.</summary>
    public TrackTurnsSaved[] TrackTurns { get; init; } = [];

    /// <summary>His sections per track (12-20); a track without is Soma's picks.</summary>
    public TrackSectionsSaved[] TrackSections { get; init; } = [];
    /// <summary>His sheet's buffer on the leave-by time, and the countdown marks (seconds before it).</summary>
    public double QualiExitBufferS { get; init; } = DefaultQualiExitBufferS;
    public int[] QualiExitMarksS { get; init; } = [.. QualiExitWatch.DefaultMarksS];
    /// <summary>His sheet's stint buffer (12-14).</summary>
    public const double DefaultQualiExitBufferS = 10;
    public int PaceTrim { get; init; } = PaceWindow.DefaultTrim;
    /// <summary>Car ahead went off (his, 12-10): cars this far ahead are watched; back up to speed at this pace.</summary>
    public double WentOffWindowS { get; init; } = OffWatch.DefaultWindowS;
    public double WentOffUpToSpeed { get; init; } = OffWatch.DefaultUpToSpeed;
    /// <summary>Passing cars that went off: one "Up to Pn" once this long passes with no more (his, 12-10).</summary>
    public double WentOffSettleS { get; init; } = OffWatch.DefaultSettleS;
    /// <summary>Call windows (his, 12-10): a held call goes stale after this share of his lap; none is said
    /// while a car is this close ahead or behind.</summary>
    public double CallMaxAgePercent { get; init; } = WindowQueue.DefaultMaxAgePercent;
    public double RacingRangeS { get; init; } = WindowQueue.DefaultRacingRangeS;

    /// <summary>The lap calls are short with a car alongside and this long after (12-25); 0: only while it's there.</summary>
    public double TrafficS { get; init; } = DefaultTrafficS;

    public const double DefaultTrafficS = 4;
    public double PassGroupS { get; init; } = PassWatch.DefaultGroupGapS;
    /// <summary>After a pass: seconds with no further pass before it's said (Chris, 12-09).</summary>
    public double PassSettleS { get; init; } = PassWatch.DefaultSettleS;
    public double QualifyingDropSettleS { get; init; } = QualifyingWatch.DefaultDropSettleS;
    /// <summary>Laps without catching anyone (or anyone catching him) before those calls fall silent.</summary>
    public int QuietAfterLaps { get; init; } = PaceWatch.DefaultQuietAfterLaps;
    /// <summary>Fastest car behind: only cars within this many seconds count.</summary>
    public double BehindRangeS { get; init; } = PaceWatch.DefaultBehindRangeS;
    /// <summary>Caught / fastest behind: "within this many seconds with N to go" (0 = catch).</summary>
    public double CatchWithinS { get; init; } = PaceWatch.DefaultCatchWithinS;
    /// <summary>Cars this close he can see: no caught, gap or fastest-behind call about them.</summary>
    public double SeeS { get; init; } = PaceWatch.DefaultSeeS;
    /// <summary>Ovals run closer (his, 12-10: about half the road numbers; 0.7 so it is said as set): "close enough to see" and "within" there.</summary>
    public double SeeOvalS { get; init; } = DefaultOvalS;
    public double CatchWithinOvalS { get; init; } = DefaultOvalS;
    public const double DefaultOvalS = 0.7;
    /// <summary>Slowest ahead: only when that car was quicker by at most this percent of his lap.</summary>
    public double SlowestAheadPercent { get; init; } = PaceWatch.DefaultSlowestAheadPercent;
    /// <summary>Pit box countdown (Chris, 12-09): seconds to the box at the pit speed limit.</summary>
    public int[] PitBoxMarksS { get; init; } = [.. PitBoxWatch.DefaultMarksS];
    /// <summary>Fuel to the end: said again at the line this often (laps).</summary>
    public int FuelEveryLaps { get; init; } = FuelWatch.DefaultEveryLaps;
    /// <summary>Fuel over the laps left at a stop, always (12-25). A new name for the reserve: a file with the old one, 1.1 or 1.3 with the
    /// extra lap in it, starts from 0.3.</summary>
    public double FuelSpareLaps { get; init; } = FuelWatch.DefaultSpareLaps;
    /// <summary>The laps after a stop are fuelled at the measured litres a lap and this much over (his, 12-25).</summary>
    public double FuelBurnOverPercent { get; init; } = FuelWatch.DefaultBurnOverPercent;
    /// <summary>Fuel within this many laps of running out or not is cutting it close (his, 12-18).</summary>
    public double FuelCloseLaps { get; init; } = FuelWatch.DefaultCloseLaps;

    /// <summary>The tyre call's levels (his, 12-20): slicks wrong from this wetness, wets at the other or drier.</summary>
    public int TyreSlicksWetFrom { get; init; } = TyreWatch.DefaultSlicksWetFrom;

    /// <inheritdoc cref="TyreSlicksWetFrom"/>
    public int TyreWetsDryUpTo { get; init; } = TyreWatch.DefaultWetsDryUpTo;
    /// <summary>The leader needing at most this much quicker a lap for one more lap: said with the fuel (his, 12-18).</summary>
    public double FuelBorderS { get; init; } = FuelWatch.DefaultBorderS;
    /// <summary>Ovals: box for fuel with this many laps more than reaching the box (his, 12-18: pits closed the first caution lap).</summary>
    public double FuelOvalMarginLaps { get; init; } = BoxAheadWatch.DefaultOvalMarginLaps;
    /// <summary>Box for fuel on road courses: reach the pit box with this many litres left (12-19).</summary>
    public double FuelRoadMarginL { get; init; } = BoxAheadWatch.DefaultRoadMarginL;
    /// <summary>Turn numbers on the first out lap of practice: said this long before each turn (12-19).</summary>
    public double TurnLeadS { get; init; } = TurnIntro.DefaultLeadS;

    /// <summary>Minimum speeds in practice (12-28): said when a turn's is this far from his best lap's, and no further (a spin isn't one).</summary>
    public double MinSpeedFromKph { get; init; } = MinSpeedWatch.DefaultFromKph;
    public double MinSpeedUpToKph { get; init; } = MinSpeedWatch.DefaultUpToKph;

    /// <summary>Where the pace car is, ovals (12-25): seconds between two of them; and when he's in the pack, so they stop: every car from
    /// him up to the pace car this close to the next (m, 12-28), at no more than this times the pace car's speed.</summary>
    public double PaceCarApartS { get; init; } = PaceCarWatch.DefaultApartS;
    public double PaceCarPackGapM { get; init; } = PaceCarWatch.DefaultPackGapM;
    public double PaceCarPackSpeed { get; init; } = PaceCarWatch.DefaultPackSpeed;
    /// <summary>Car lapping you: after a start or caution, cars first seen inside this window aren't counted in until they drop
    /// out; and lappers each this close to the next are one call (12-28).</summary>
    public double LappingWindowS { get; init; } = BlueFlagWatch.DefaultWindowS;
    public double LappingGroupS { get; init; } = BlueFlagWatch.DefaultGroupGapS;
    /// <summary>Faster cars approaching (12-20): marks, seconds behind, and how close each is to the next to be one call.</summary>
    public int[] ApproachMarksS { get; init; } = [.. ApproachWatch.DefaultMarksS];
    public double ApproachGroupS { get; init; } = ApproachWatch.DefaultGroupGapS;
    /// <summary>Lapped car ahead: said this many seconds ahead on the road (12-12).</summary>
    public int LappedAheadMarkS { get; init; } = LappedAheadWatch.DefaultMarkS;
    /// <summary>A slower class's start (12-13): its leader this far over the pace speed...</summary>
    public double ClassStartMarginKph { get; init; } = ClassStartWatch.DefaultMarginKph;
    /// <summary>...for this long.</summary>
    public double ClassStartHoldS { get; init; } = ClassStartWatch.DefaultHoldS;
    /// <summary>Grid alarm (12-12): a lap race's gridding length (assumed), the countdown's clock. The alarm has no start
    /// setting since 01-01 (his): it sounds from gridding's first second out of the car.</summary>
    public double GridLengthS { get; init; } = GridWatch.DefaultLengthS;
    /// <summary>Hot lap behind on his out lap (12-12): marks, seconds behind.</summary>
    public int[] HotLapMarksS { get; init; } = [.. HotLapWatch.DefaultMarksS];
    /// <summary>Wait / safe to rejoin (12-13): the safe gap, how often "Wait" repeats, and the pace below which he's off the race.</summary>
    public double RejoinSafeGapS { get; init; } = RejoinWatch.DefaultSafeGapS;
    public double RejoinClearGapS { get; init; } = RejoinWatch.DefaultClearGapS;
    public double RejoinWaitEveryS { get; init; } = RejoinWatch.DefaultWaitEveryS;
    public double RejoinSlowPace { get; init; } = RejoinWatch.DefaultSlowPace;
    /// <summary>The rejoin call starts only this soon after his own off or incident (12-23).</summary>
    public double RejoinTroubleS { get; init; } = RejoinWatch.DefaultTroubleS;
    public double RejoinSpinYawRadS { get; init; } = RejoinWatch.DefaultSpinYawRadS;
    public double RejoinMaxSpeedKph { get; init; } = RejoinWatch.DefaultMaxSpeedKph;

    /// <summary>"Safe by" is said again at a line when it moved more than this (C1, 12-23).</summary>
    public double QualiSafeMovedS { get; init; } = QualiSafeWatch.DefaultMovedS;

    /// <summary>The safety rating he wants: official races' incident allowance (12-23).</summary>
    public double DesiredSafetyRating { get; init; } = IncidentWatch.DefaultDesiredSr;

    /// <summary>The fuel window's service is his once the pit fuel moves more than this (B1, 12-23).</summary>
    public double WindowFuelMovedL { get; init; } = WindowServiceWatch.DefaultMovedL;
    public double RejoinGoingPace { get; init; } = RejoinWatch.DefaultGoingPace;

    /// <summary>A car leaving the pits (12-24): how close behind it he'd be at the first turn, and how early it's said.</summary>
    public double PitExitWithinS { get; init; } = PitExitWatch.DefaultWithinS;
    public double PitExitLeadS { get; init; } = PitExitWatch.DefaultLeadS;
    public double PitOutWithinS { get; init; } = PitOutWatch.DefaultWithinS;
    public double PitOutLeadS { get; init; } = PitOutWatch.DefaultLeadS;
    public double AroundRangeS { get; init; } = AroundFact.DefaultRangeS;

    /// <summary>A car this many places from him serving a black flag is said (12-25).</summary>
    public int CarPenaltyPlaces { get; init; } = CarPenaltyWatch.DefaultPlaces;

    /// <summary>A black flag this soon after pit road is from the pits (12-24).</summary>
    public double PenaltyFromPitsS { get; init; } = PenaltyWatch.DefaultFromPitsS;

    /// <summary>A car pitting around him (12-24): how close at pit exit, and how long past its fuel it sits before
    /// it's taking tyres, and four of them.</summary>
    public double CarPitsWithinS { get; init; } = CarPitsWatch.DefaultWithinS;
    public double CarPitsOverdueS { get; init; } = CarPitsWatch.DefaultOverdueS;
    public double CarPitsFourTyresS { get; init; } = CarPitsWatch.DefaultFourTyresAfterS;
    /// <summary>Leave the pits: marks (seconds left) and the launch allowance.</summary>
    public int[] PitLeaveMarksS { get; init; } = [.. PitLeaveWatch.DefaultMarksS];
    public double PitLaunchS { get; init; } = PitLeaveWatch.DefaultLaunchS;
    /// <summary>Leave the pits (12-20): Soma's error on a car's arrival at pit exit, and his out lap's loss.</summary>
    public double PitLeaveCushionS { get; init; } = PitLeaveWatch.DefaultCushionS;
    /// <summary>The same against the pace car, his reaction in it (12-23).</summary>
    public double PitLeaveCautionCushionS { get; init; } = PitLeaveWatch.DefaultCautionCushionS;
    public double PitLeaveOutLapPercent { get; init; } = PitLeaveWatch.DefaultOutLapPercent;
    /// <summary>Cold tyres (12-21): said this many seconds before the pit exit line.</summary>
    public double ColdTyresBeforeExitS { get; init; } = ColdTyresWatch.DefaultBeforeExitS;
    /// <summary>Lap time a kg of fuel costs, seconds a lap (0.01 since 12-27, the Merc's measured; was his placeholder 0.035): takes fuel out
    /// of the debrief's tyre wear cost.</summary>
    public double FuelCostSPerKg { get; init; } = Debrief.DefaultFuelCostSPerKg;
    /// <summary>The debrief drops a lap this much slower than its run's median as a mistake (12-18).</summary>
    public double DebriefSlowPercent { get; init; } = Debrief.DefaultSlowPercent;
    /// <summary>A lap burning more than this share under his usual litres a minute was a saving lap: left out of the briefing's
    /// pace and burn (his, 12-29).</summary>
    public double SavingLapPercent { get; init; } = BriefingSource.DefaultSavingPercent;
    /// <summary>Multiclass: the fastest class's race lap is its latest best lap in the session this much slower (his, 01-01: 2 %).</summary>
    public double FastestClassRacePercent { get; init; } = FastestClassLap.DefaultRacePercent;
    /// <summary>Fuel plan (12-19): used laps a run needs (the Debrief's used laps).</summary>
    public int RunMinLaps { get; init; } = 2;
    /// <summary>Fuel plan: kg between the light run and each heavy run.</summary>
    public double FuelPlanGapKg { get; init; } = 30;
    /// <summary>Tyre plan: counted laps a run needs.</summary>
    public int TyrePlanMinLaps { get; init; } = 8;
    /// <summary>Run plans: measurements for Known.</summary>
    public int RunPlanKnown { get; init; } = 2;
    /// <summary>Tyre sets to use in a race with a set limit, the start included; 0 = all.</summary>
    public int TyreSetsToUse { get; init; }
    /// <summary>His line crossings under a caution, for the race's first (12-28; Pocono: 3); later ones go by the race's last.</summary>
    public int CautionLaps { get; init; } = TyreStintWatch.DefaultCautionLaps;

    /// <summary>Rule 3: milestones of each kind.</summary>
    public const int MaxMilestones = 16;

    /// <summary>Lap calls, most important first: one call per spot (Chris, 12-09).</summary>
    public FactKind[] LapPriority { get; init; } = [.. CallScheduler.DefaultLapPriority];
    /// <summary>Each track's two spots, by iRacing TrackID (Chris, 12-08). A track not listed
    /// uses the defaults: spot 1 at the line, spot 2 halfway.</summary>
    public Dictionary<int, TrackSpots> TrackSpots { get; init; } = [];
    /// <summary>Call windows: flat out and turning slower than this (°/s) is calm (his rule A, 12-10).</summary>
    public double StraightFlatDegS { get; init; } = StraightWindows.DefaultFlatDegS;

    /// <summary>Rule 3: tracks remembered (iRacing has a few hundred configurations).</summary>
    public const int MaxTracks = 1000;

    public static Dictionary<FactKind, Moment[]> DefaultFacts() => new()
    {
        [FactKind.CaughtCall] = [Moment.Spot1],
        [FactKind.SlowestAhead] = [Moment.Spot1],
        [FactKind.GapAhead] = [Moment.Spot1],
        [FactKind.RaceMilestone] = [Moment.OnChange],
        [FactKind.Flags] = [Moment.OnChange],
        [FactKind.Rain] = [Moment.OnChange],
        [FactKind.FuelWindow] = [Moment.OnChange],
        [FactKind.ColdTyres] = [Moment.OnChange], // its own place: before pit exit, the reminder at the next spot (12-21)
        [FactKind.SessionChanged] = [Moment.OnChange],
        [FactKind.PaceCar] = [Moment.OnChange],
        [FactKind.PaceCarAt] = [Moment.OnChange],
        [FactKind.GetReady] = [Moment.OnChange],
        [FactKind.SessionTiming] = [Moment.OnChange],
        [FactKind.Incidents] = [Moment.OnChange],
        [FactKind.PositionGained] = [Moment.OnChange],
        [FactKind.Tyres] = [Moment.OnChange],
        [FactKind.PitStop] = [Moment.OnChange],
        [FactKind.PitBox] = [Moment.OnChange],
        [FactKind.PitService] = [Moment.OnChange],
        [FactKind.Fuel] = [Moment.OnChange],
        [FactKind.CautionStrategy] = [Moment.CautionFirstLine],
        [FactKind.PitLeave] = [Moment.OnChange],
        [FactKind.LappedComing] = [Moment.OnChange],
        [FactKind.FasterApproaching] = [Moment.OnChange],
        [FactKind.LappedAhead] = [Moment.OnChange],
        [FactKind.GridAlarm] = [Moment.OnChange],
        [FactKind.QualiExit] = [Moment.OnChange],
        [FactKind.QualiSafe] = [Moment.OnChange],
        [FactKind.RacePlan] = [Moment.OnChange],
        [FactKind.HotLapBehind] = [Moment.OnChange],
        [FactKind.Rejoin] = [Moment.OnChange],
        [FactKind.PitExit] = [Moment.OnChange],
        [FactKind.PitOut] = [Moment.OnChange],
        [FactKind.AroundHim] = [Moment.Straight], // "after that's all handled" (his, 12-24)
        [FactKind.CarPits] = [Moment.Straight],
        [FactKind.CarPenalty] = [Moment.Straight],
        [FactKind.Penalty] = [Moment.OnChange],
        [FactKind.SessionBest] = [Moment.Straight], // a call window, not a spot (his, 12-12)
        [FactKind.PersonalBest] = [Moment.Straight],
        [FactKind.QualifyingResult] = [Moment.OnChange],
        [FactKind.SpotIntro] = [Moment.OnChange],
        [FactKind.TurnIntro] = [Moment.OnChange],
        [FactKind.MinSpeed] = [Moment.OnChange], // on the way out of the turn (12-28)
        [FactKind.FuelRate] = [Moment.OnChange], // after the line (his, 12-29)
        [FactKind.FastestBehind] = [Moment.Spot2],
        [FactKind.BoxReminder] = [Moment.OnChange], // its own place: a call window before pit entry
        [FactKind.BoxAhead] = [Moment.OnChange], // at the line, a lap before pit entry: strategy can cut in (12-13, his)
        [FactKind.FamiliarDrivers] = [Moment.Joining],
        [FactKind.PracticeProgress] = [Moment.OnChange],
        [FactKind.StrengthOfField] = [Moment.Joining, Moment.RaceStart],
        [FactKind.IRatingLine] = [Moment.Joining, Moment.RaceStart],
        [FactKind.SomaReady] = [Moment.OnChange],
        [FactKind.Connected] = [Moment.OnChange],
        [FactKind.WentOff] = [Moment.Straight],
        [FactKind.Answer] = [Moment.WhenAsked], // his, 12-30: "immediate responses as soon as it gets it"; a call window later maybe
        [FactKind.SayAgain] = [Moment.WhenAsked],
    };

    /// <summary>A fact added after the settings file was saved starts at its default, not off.</summary>
    private static Dictionary<FactKind, Moment[]> WithNewKinds(Dictionary<FactKind, Moment[]> facts)
    {
        var merged = new Dictionary<FactKind, Moment[]>(facts);
        foreach ((FactKind kind, Moment[] moments) in DefaultFacts())
        {
            merged.TryAdd(kind, moments);
        }
        return merged;
    }

    /// <summary>Milestones are said at the line (12-09); a file from before, with them ticked for a
    /// spot, keeps them on rather than silencing them.</summary>
    private static Dictionary<FactKind, Moment[]> MilestonesAtTheLine(Dictionary<FactKind, Moment[]> facts)
    {
        if (facts.TryGetValue(FactKind.RaceMilestone, out Moment[]? moments) && moments.Any(m => m is Moment.Spot1 or Moment.Spot2))
        {
            facts[FactKind.RaceMilestone] = [Moment.OnChange];
        }
        return facts;
    }

    /// <summary>Rule 5: only lap slots (a car-ahead kind counts as its group's), each once, in the
    /// saved order; any missing go last in the default order.</summary>
    private static FactKind[] CheckedPriority(FactKind[]? saved)
    {
        IEnumerable<FactKind> kept = (saved ?? []).Take(64).Where(CallScheduler.IsLapKind).Select(CallScheduler.SlotOf).Distinct();
        return [.. kept.Concat(CallScheduler.DefaultLapPriority).Distinct()];
    }

    /// <summary>Rule 5: in range, each once, largest first, at most <see cref="MaxMilestones"/>.</summary>
    private static int[] CheckedMarks(int[]? marks, int min, int max) =>
        [.. (marks ?? []).Take(64).Where(m => m >= min && m <= max).Distinct().OrderDescending().Take(MaxMilestones)];

    /// <summary>The player's milestones from these settings: shares first, then laps.</summary>
    public PlayerConstants Milestones() => new(
    [
        .. MilestonePercents.Select(p => (RaceDistanceMilestone)new PercentRemainingMilestone(p / 100.0)),
        .. MilestoneLaps.Select(l => (RaceDistanceMilestone)new LapsRemainingMilestone(l)),
    ]);

    public IReadOnlyCollection<Moment> MomentsOf(FactKind kind) =>
        Facts.TryGetValue(kind, out Moment[]? moments) ? moments : [];

    public TrackSpots SpotsFor(int trackId) =>
        TrackSpots.TryGetValue(trackId, out TrackSpots? spots) ? spots : new TrackSpots();

    /// <summary>Rule 5: values from the page or a hand-edited file are clamped, never trusted.</summary>
    public SomaSettings Checked() => this with
    {
        ClearHoldS = Math.Clamp(double.IsFinite(ClearHoldS) ? ClearHoldS : Spotter.DefaultClearHoldS, 0, 1),
        StillThereS = Math.Clamp(double.IsFinite(StillThereS) ? StillThereS : Spotter.DefaultStillThereIntervalS, 0, 10),
        CountDropHoldS = Math.Clamp(double.IsFinite(CountDropHoldS) ? CountDropHoldS : Spotter.DefaultCountDropHoldS, 0, 1),
        RadioEffect = Math.Clamp(double.IsFinite(RadioEffect) ? RadioEffect : 0.5, 0, 1),
        StraightFlatDegS = Math.Clamp(double.IsFinite(StraightFlatDegS) ? StraightFlatDegS : StraightWindows.DefaultFlatDegS,
            StraightBins.FlatLimitsDegS[0], StraightBins.FlatLimitsDegS[^1]),
        Squelch = Math.Clamp(double.IsFinite(Squelch) ? Squelch : 0.5, 0, 1),
        SpotterSpeed = Math.Clamp(double.IsFinite(SpotterSpeed) ? SpotterSpeed : 1.0, VoiceBank.MinSpeed, VoiceBank.MaxSpeed),
        EngineerSpeed = Math.Clamp(double.IsFinite(EngineerSpeed) ? EngineerSpeed : 1.0, VoiceBank.MinSpeed, VoiceBank.MaxSpeed),
        VoiceThreads = Math.Clamp(VoiceThreads, 1, VoiceBank.MaxThreads),
        QuestionThreads = Math.Clamp(QuestionThreads, 1, VoiceBank.MaxThreads),
        Volume = Math.Clamp(double.IsFinite(Volume) ? Volume : 1, 0, 2),
        QuestionButtons = Chord.Checked(QuestionButtons),
        QuestionMicName = (QuestionMicName ?? "").Trim() is { Length: <= 64 } mic ? mic : "",
        Asks = AskRequests.Checked(Asks),
        NoteWord = Hearing.NoteWordOf(NoteWord),
        Facts = MilestonesAtTheLine(Facts.Count > 64 ? DefaultFacts() : WithNewKinds(Facts)),
        LapPriority = CheckedPriority(LapPriority),
        MilestoneLaps = CheckedMarks(MilestoneLaps, 1, 999),
        PaceLaps = Math.Clamp(PaceLaps, PaceWindow.MinLaps, PaceWindow.MaxLaps),
        LappedWithinLaps = Math.Clamp(LappedWithinLaps, 1, 100),
        BoxAheadWithinLaps = Math.Clamp(BoxAheadWithinLaps, 1, 20),
        BoxReminderWindows = Math.Clamp(BoxReminderWindows, 1, 5),
        BoxReminderOvalAt = Math.Clamp(BoxReminderOvalAt, 0, 1),
        Strategy = Enum.IsDefined(Strategy) ? Strategy : Strategy.FullThenEvenSpare,
        StrategySpareMinutes = Math.Clamp(double.IsFinite(StrategySpareMinutes) ? StrategySpareMinutes : BoxAheadWatch.DefaultSpareMinutes, 0, 60),
        TyreLifePercent = Math.Clamp(double.IsFinite(TyreLifePercent) ? TyreLifePercent : BoxAheadWatch.DefaultTyreLifePercent, 10, 500),
        BoxAheadMarginS = Math.Clamp(double.IsFinite(BoxAheadMarginS) ? BoxAheadMarginS : BoxAheadWatch.DefaultMarginS, 0, 30),
        BoxAheadTyresS = Math.Clamp(double.IsFinite(BoxAheadTyresS) ? BoxAheadTyresS : BoxAheadWatch.DefaultTyresS, 0, 120),
        TogetherTyresS = Math.Clamp(double.IsFinite(TogetherTyresS) ? TogetherTyresS : BoxAheadWatch.DefaultTogetherTyresS, 0, 120),
        PaceTrim = Math.Clamp(PaceTrim, 0, (Math.Clamp(PaceLaps, PaceWindow.MinLaps, PaceWindow.MaxLaps) - 1) / 2),
        PassVisibleS = Math.Clamp(double.IsFinite(PassVisibleS) ? PassVisibleS : PassWatch.DefaultVisibleS, 0, 20),
        PassClearS = Math.Clamp(double.IsFinite(PassClearS) ? PassClearS : PassWatch.DefaultClearOfPassedS, 0.1, 5),
        WentOffWindowS = Math.Clamp(double.IsFinite(WentOffWindowS) ? WentOffWindowS : OffWatch.DefaultWindowS, 1, 60),
        WentOffUpToSpeed = Math.Clamp(double.IsFinite(WentOffUpToSpeed) ? WentOffUpToSpeed : OffWatch.DefaultUpToSpeed, 0.5, 1),
        WentOffSettleS = Math.Clamp(double.IsFinite(WentOffSettleS) ? WentOffSettleS : OffWatch.DefaultSettleS, 0, 30),
        CallMaxAgePercent = Math.Clamp(double.IsFinite(CallMaxAgePercent) ? CallMaxAgePercent : WindowQueue.DefaultMaxAgePercent, 5, 100),
        TrafficS = Math.Clamp(double.IsFinite(TrafficS) ? TrafficS : DefaultTrafficS, 0, 60),
        RacingRangeS = Math.Clamp(double.IsFinite(RacingRangeS) ? RacingRangeS : WindowQueue.DefaultRacingRangeS, 0, 3),
        QuietAfterLaps = Math.Clamp(QuietAfterLaps, 1, 99),
        SlowestAheadPercent = Math.Clamp(double.IsFinite(SlowestAheadPercent) ? SlowestAheadPercent : PaceWatch.DefaultSlowestAheadPercent, 0.1, 10),
        SeeS = Math.Clamp(double.IsFinite(SeeS) ? SeeS : PaceWatch.DefaultSeeS, 0, 5),
        SeeOvalS = Math.Clamp(double.IsFinite(SeeOvalS) ? SeeOvalS : DefaultOvalS, 0, 5),
        CatchWithinOvalS = Math.Clamp(double.IsFinite(CatchWithinOvalS) ? CatchWithinOvalS : DefaultOvalS, 0, 10),
        CatchWithinS = Math.Clamp(double.IsFinite(CatchWithinS) ? CatchWithinS : PaceWatch.DefaultCatchWithinS, 0, 10),
        BehindRangeS = Math.Clamp(double.IsFinite(BehindRangeS) ? BehindRangeS : PaceWatch.DefaultBehindRangeS, 1, 60),
        PassSettleS = Math.Clamp(double.IsFinite(PassSettleS) ? PassSettleS : PassWatch.DefaultSettleS, 0, 60),
        QualifyingDropSettleS = Math.Clamp(double.IsFinite(QualifyingDropSettleS) ? QualifyingDropSettleS : QualifyingWatch.DefaultDropSettleS, 0, 60),
        PassGroupS = Math.Clamp(double.IsFinite(PassGroupS) ? PassGroupS : PassWatch.DefaultGroupGapS, 0, 5),
        MilestonePercents = CheckedMarks(MilestonePercents, 1, 99),
        PitBoxMarksS = CheckedMarks(PitBoxMarksS, 1, 30),
        FuelEveryLaps = Math.Clamp(FuelEveryLaps, 1, 99),
        FuelSpareLaps = Math.Clamp(double.IsFinite(FuelSpareLaps) ? FuelSpareLaps : FuelWatch.DefaultSpareLaps, 0, 5),
        FuelBurnOverPercent = Math.Clamp(double.IsFinite(FuelBurnOverPercent) ? FuelBurnOverPercent : FuelWatch.DefaultBurnOverPercent, 0, 20),
        FuelCloseLaps = Math.Clamp(double.IsFinite(FuelCloseLaps) ? FuelCloseLaps : FuelWatch.DefaultCloseLaps, 0, 3),
        TyreSlicksWetFrom = Math.Clamp(TyreSlicksWetFrom, 2, 7),
        TyreWetsDryUpTo = Math.Clamp(TyreWetsDryUpTo, 1, Math.Clamp(TyreSlicksWetFrom, 2, 7) - 1),
        FuelBorderS = Math.Clamp(double.IsFinite(FuelBorderS) ? FuelBorderS : FuelWatch.DefaultBorderS, 0, 5),
        FuelOvalMarginLaps = Math.Clamp(double.IsFinite(FuelOvalMarginLaps) ? FuelOvalMarginLaps : BoxAheadWatch.DefaultOvalMarginLaps, 0, 5),
        TurnLeadS = Math.Clamp(double.IsFinite(TurnLeadS) ? TurnLeadS : TurnIntro.DefaultLeadS, 0, 10),
        MinSpeedFromKph = Math.Clamp(double.IsFinite(MinSpeedFromKph) ? MinSpeedFromKph : MinSpeedWatch.DefaultFromKph, 1, 20),
        MinSpeedUpToKph = Math.Clamp(double.IsFinite(MinSpeedUpToKph) ? MinSpeedUpToKph : MinSpeedWatch.DefaultUpToKph, 5, 60),
        PaceCarApartS = Math.Clamp(double.IsFinite(PaceCarApartS) ? PaceCarApartS : PaceCarWatch.DefaultApartS, 0, 60),
        PaceCarPackGapM = Math.Clamp(double.IsFinite(PaceCarPackGapM) ? PaceCarPackGapM : PaceCarWatch.DefaultPackGapM, 20, 1000),
        PaceCarPackSpeed = Math.Clamp(double.IsFinite(PaceCarPackSpeed) ? PaceCarPackSpeed : PaceCarWatch.DefaultPackSpeed, 1.05, 3),
        FuelRoadMarginL = Math.Clamp(double.IsFinite(FuelRoadMarginL) ? FuelRoadMarginL : BoxAheadWatch.DefaultRoadMarginL, 0, 10),
        PitLeaveMarksS = CheckedMarks(PitLeaveMarksS, 1, 120),
        QualiExitMarksS = CheckedMarks(QualiExitMarksS, 1, 300),
        QualiExitBufferS = Math.Clamp(double.IsFinite(QualiExitBufferS) ? QualiExitBufferS : DefaultQualiExitBufferS, 0, 120),
        RacePlans = [.. (RacePlans ?? []).Where(p => p is { TrackId: > 0, CarId: > 0 }).TakeLast(SavedRacePlan.Max)
            .Select(p => p with { StopLaps = [.. (p.StopLaps ?? []).Take(Briefing.MaxStints)], StopTyres = [.. (p.StopTyres ?? []).Take(Briefing.MaxStints)],
                QualiLeaveByS = p.QualiLeaveByS is >= 0 and < SavedRacePlan.MaxClockS ? p.QualiLeaveByS : null,
                QualiRunLaps = p.QualiRunLaps is > 0 and <= SavedRacePlan.MaxQualiRun ? p.QualiRunLaps : null,
                QualiLapS = p.QualiLapS is > 0 and < SavedRacePlan.MaxClockS ? p.QualiLapS : null })],
        TyreSetsToUse = Math.Clamp(TyreSetsToUse, 0, 20),
        CautionLaps = Math.Clamp(CautionLaps, 1, 20),
        TrackTurns = [.. (TrackTurns ?? []).Where(t => t is { TrackId: > 0 }).TakeLast(TrackTurnsSaved.MaxTracks)
            .Select(t => t with { Pcts = TrackTurnsSaved.Clean(t.Pcts) })],
        TrackSections = [.. (TrackSections ?? []).Where(t => t is { TrackId: > 0 }).TakeLast(TrackSectionsSaved.MaxTracks)
            .Select(t => t with { Pcts = TrackSectionsSaved.Clean(t.Pcts) })],
        PitLaunchS = Math.Clamp(double.IsFinite(PitLaunchS) ? PitLaunchS : PitLeaveWatch.DefaultLaunchS, 0, 10),
        ColdTyresBeforeExitS = Math.Clamp(double.IsFinite(ColdTyresBeforeExitS) ? ColdTyresBeforeExitS : ColdTyresWatch.DefaultBeforeExitS, 0, 15),
        PitLeaveCautionCushionS = Math.Clamp(double.IsFinite(PitLeaveCautionCushionS) ? PitLeaveCautionCushionS : PitLeaveWatch.DefaultCautionCushionS, 0, 10),
        PitLeaveCushionS = Math.Clamp(double.IsFinite(PitLeaveCushionS) ? PitLeaveCushionS : PitLeaveWatch.DefaultCushionS, 0, 10),
        PitLeaveOutLapPercent = Math.Clamp(double.IsFinite(PitLeaveOutLapPercent) ? PitLeaveOutLapPercent : PitLeaveWatch.DefaultOutLapPercent, 0, 20),
        RunMinLaps = Math.Clamp(RunMinLaps, 1, 20),
        FuelPlanGapKg = Math.Clamp(double.IsFinite(FuelPlanGapKg) ? FuelPlanGapKg : 30, 5, 100),
        TyrePlanMinLaps = Math.Clamp(TyrePlanMinLaps, 3, 100),
        RunPlanKnown = Math.Clamp(RunPlanKnown, 1, 10),
        DebriefSlowPercent = Math.Clamp(double.IsFinite(DebriefSlowPercent) ? DebriefSlowPercent : Debrief.DefaultSlowPercent, 0.5, 20),
        SavingLapPercent = Math.Clamp(double.IsFinite(SavingLapPercent) ? SavingLapPercent : BriefingSource.DefaultSavingPercent, 0.5, 20),
        FastestClassRacePercent = Math.Clamp(double.IsFinite(FastestClassRacePercent) ? FastestClassRacePercent : FastestClassLap.DefaultRacePercent, 0, 10),
        FuelCostSPerKg = Math.Clamp(double.IsFinite(FuelCostSPerKg) ? FuelCostSPerKg : Debrief.DefaultFuelCostSPerKg, 0, 0.2),
        LappingWindowS = Math.Clamp(double.IsFinite(LappingWindowS) ? LappingWindowS : BlueFlagWatch.DefaultWindowS, 6, 30),
        LappingGroupS = Math.Clamp(double.IsFinite(LappingGroupS) ? LappingGroupS : BlueFlagWatch.DefaultGroupGapS, 0, 5),
        LappedAheadMarkS = Math.Clamp(LappedAheadMarkS, 1, 10),
        ClassStartMarginKph = Math.Clamp(ClassStartMarginKph, 1, 60),
        ClassStartHoldS = Math.Clamp(ClassStartHoldS, 0.1, 3),
        GridLengthS = Math.Clamp(double.IsFinite(GridLengthS) ? GridLengthS : GridWatch.DefaultLengthS, 10, 600),
        HotLapMarksS = CheckedMarks(HotLapMarksS, 1, 30),
        ApproachMarksS = CheckedMarks(ApproachMarksS, 1, 30),
        ApproachGroupS = Math.Clamp(double.IsFinite(ApproachGroupS) ? ApproachGroupS : ApproachWatch.DefaultGroupGapS, 0, 5),
        RejoinSafeGapS = Math.Clamp(double.IsFinite(RejoinSafeGapS) ? RejoinSafeGapS : RejoinWatch.DefaultSafeGapS, 1, 15),
        RejoinClearGapS = Math.Clamp(double.IsFinite(RejoinClearGapS) ? RejoinClearGapS : RejoinWatch.DefaultClearGapS, 1, 15),
        RejoinWaitEveryS = Math.Clamp(double.IsFinite(RejoinWaitEveryS) ? RejoinWaitEveryS : RejoinWatch.DefaultWaitEveryS, 1, 10),
        RejoinSlowPace = Math.Clamp(double.IsFinite(RejoinSlowPace) ? RejoinSlowPace : RejoinWatch.DefaultSlowPace, 0.1, 0.8),
        RejoinTroubleS = Math.Clamp(double.IsFinite(RejoinTroubleS) ? RejoinTroubleS : RejoinWatch.DefaultTroubleS, 1, 30),
        RejoinSpinYawRadS = Math.Clamp(double.IsFinite(RejoinSpinYawRadS) ? RejoinSpinYawRadS : RejoinWatch.DefaultSpinYawRadS, 0.3, 5),
        RejoinMaxSpeedKph = Math.Clamp(double.IsFinite(RejoinMaxSpeedKph) ? RejoinMaxSpeedKph : RejoinWatch.DefaultMaxSpeedKph, 10, 200),
        QualiSafeMovedS = Math.Clamp(double.IsFinite(QualiSafeMovedS) ? QualiSafeMovedS : QualiSafeWatch.DefaultMovedS, 1, 60),
        DesiredSafetyRating = Math.Clamp(double.IsFinite(DesiredSafetyRating) ? DesiredSafetyRating : IncidentWatch.DefaultDesiredSr, 1, 4.99),
        WindowFuelMovedL = Math.Clamp(double.IsFinite(WindowFuelMovedL) ? WindowFuelMovedL : WindowServiceWatch.DefaultMovedL, 0.5, 10),
        PitExitWithinS = Math.Clamp(double.IsFinite(PitExitWithinS) ? PitExitWithinS : PitExitWatch.DefaultWithinS, 0, 5),
        PitExitLeadS = Math.Clamp(double.IsFinite(PitExitLeadS) ? PitExitLeadS : PitExitWatch.DefaultLeadS, 1, 10),
        PitOutWithinS = Math.Clamp(double.IsFinite(PitOutWithinS) ? PitOutWithinS : PitOutWatch.DefaultWithinS, 0, 5),
        PitOutLeadS = Math.Clamp(double.IsFinite(PitOutLeadS) ? PitOutLeadS : PitOutWatch.DefaultLeadS, 0, 10),
        CarPenaltyPlaces = Math.Clamp(CarPenaltyPlaces, 1, CarPenaltyWatch.MaxPlaces),
        AroundRangeS = Math.Clamp(double.IsFinite(AroundRangeS) ? AroundRangeS : AroundFact.DefaultRangeS, 1, 30),
        PenaltyFromPitsS = Math.Clamp(double.IsFinite(PenaltyFromPitsS) ? PenaltyFromPitsS : PenaltyWatch.DefaultFromPitsS, 5, 60),
        CarPitsWithinS = Math.Clamp(double.IsFinite(CarPitsWithinS) ? CarPitsWithinS : CarPitsWatch.DefaultWithinS, 1, 15),
        CarPitsOverdueS = Math.Clamp(double.IsFinite(CarPitsOverdueS) ? CarPitsOverdueS : CarPitsWatch.DefaultOverdueS, 2, 10),
        CarPitsFourTyresS = Math.Clamp(double.IsFinite(CarPitsFourTyresS) ? CarPitsFourTyresS : CarPitsWatch.DefaultFourTyresAfterS, 5, 20),
        RejoinGoingPace = Math.Clamp(double.IsFinite(RejoinGoingPace) ? RejoinGoingPace : RejoinWatch.DefaultGoingPace, 0.01, 0.5),
        TrackSpots = TrackSpots.Count > MaxTracks
            ? []
            : TrackSpots.ToDictionary(pair => pair.Key, pair => pair.Value.Checked()),
    };
}

/// <summary>settings.json at the repo root (gitignored): loaded at startup, saved on every change
/// from the page. The current settings are one immutable record, swapped whole.</summary>
internal sealed class SettingsStore
{
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Null: a fixed copy (<see cref="Fixed"/>), never saved.</summary>
    private readonly string? _path;
    private SomaSettings _current;

    public SettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _current = Load(path);
    }

    private SettingsStore(SomaSettings settings) => _current = settings;

    /// <summary>Settings as they are now, for a replay that must not see a change made meanwhile or save one (the pit wall's
    /// timeline, 12-30).</summary>
    public static SettingsStore Fixed(SomaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new SettingsStore(settings);
    }

    public SomaSettings Current => Volatile.Read(ref _current);

    public event Action<SomaSettings, SomaSettings>? Changed;

    public void Update(SomaSettings next)
    {
        ArgumentNullException.ThrowIfNull(next);
        if (_path is null)
        {
            throw new InvalidOperationException("fixed settings can't be changed");
        }
        SomaSettings checkedNext = next.Checked();
        SomaSettings previous = Interlocked.Exchange(ref _current, checkedNext);
        WholeFile.Write(_path, JsonSerializer.Serialize(checkedNext, Json));
        Changed?.Invoke(previous, checkedNext);
    }

    private static SomaSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new SomaSettings();
        }
        try
        {
            string text = KnownFactsOnly(File.ReadAllText(path));
            return (JsonSerializer.Deserialize<SomaSettings>(text, Json) ?? new SomaSettings()).Checked();
        }
        catch (JsonException e)
        {
            // Kept before anything saves over it (12-08: a save after this fallback wiped his spots).
            File.Copy(path, path + ".bad", overwrite: true);
            Log.Error($"settings file unreadable, using defaults (kept as {path}.bad)", e);
            return new SomaSettings();
        }
    }

    /// <summary>A file from a newer Soma can name fact rows or moments this one doesn't know
    /// (12-08): those are dropped, the rest kept. "myCrossing" (before 12-08) is spot 1. Same for
    /// the lap call order (12-09).</summary>
    private static string KnownFactsOnly(string text)
    {
        if (JsonNode.Parse(text) is not JsonObject root)
        {
            return text;
        }
        HashSet<string> kinds = [.. Enum.GetNames<FactKind>().Select(JsonNamingPolicy.CamelCase.ConvertName)];
        if (root["facts"] is JsonObject facts)
        {
            root["facts"] = KnownMoments(facts, kinds);
        }
        if (root["lapPriority"] is JsonArray order)
        {
            root["lapPriority"] = new JsonArray([.. Strings(order).Where(kinds.Contains).Select(k => JsonValue.Create(k))]);
        }
        return root.ToJsonString();
    }

    private static JsonObject KnownMoments(JsonObject facts, HashSet<string> kinds)
    {
        HashSet<string> moments = [.. Enum.GetNames<Moment>().Select(JsonNamingPolicy.CamelCase.ConvertName)];
        var known = new JsonObject();
        foreach ((string kind, JsonNode? value) in facts)
        {
            if (kinds.Contains(kind) && value is JsonArray list)
            {
                IEnumerable<string> said = Strings(list).Select(m => m == "myCrossing" ? "spot1" : m).Where(moments.Contains);
                known[kind] = new JsonArray([.. said.Select(m => JsonValue.Create(m))]);
            }
        }
        return known;
    }

    /// <summary>The array's strings; anything else (a number, null) is skipped.</summary>
    private static IEnumerable<string> Strings(JsonArray array) =>
        array.Select(node => node is JsonValue v && v.TryGetValue(out string? text) ? text : null).OfType<string>();
}

/// <summary>A track's turns as he edited them (12-18): each one's place on the lap, 0–1 from the line, in lap order.</summary>
internal sealed record TrackTurnsSaved(int TrackId, double[] Pcts)
{
    /// <summary>Rule 3: tracks kept, the oldest edited dropped first.</summary>
    public const int MaxTracks = 200;

    /// <summary>In range, finite, in lap order, at most <see cref="Corners.Max"/>.</summary>
    public static double[] Clean(double[]? pcts) => TrackPcts.Clean(pcts, Corners.Max);

    /// <summary>The turns of a track, for every call and page (12-20): his edited ones (an empty list is his too), else Soma's
    /// picks (<see cref="TrackMaps.TurnPicks"/>); none without either.</summary>
    public static double[] For(IReadOnlyList<TrackTurnsSaved> saved, int trackId, Func<int, double[]>? picks)
    {
        ArgumentNullException.ThrowIfNull(saved);
        return saved.LastOrDefault(t => t.TrackId == trackId)?.Pcts ?? picks?.Invoke(trackId) ?? [];
    }
}

/// <summary>A track's sections as he edited them (his, 12-20: "similar to turn numbers, these sections can be edited as
/// well, so that there can be a standard per track"): where each starts, 0–1 from the line, in lap order. Per track, not
/// per car (his call, 12-20); a car can be added later without reading the recordings again.</summary>
internal sealed record TrackSectionsSaved(int TrackId, double[] Pcts)
{
    /// <summary>Rule 3: tracks kept, the oldest edited dropped first.</summary>
    public const int MaxTracks = 200;

    /// <summary>In range, finite, in lap order, at most <see cref="SectionFinder.MaxSections"/>.</summary>
    public static double[] Clean(double[]? pcts) => TrackPcts.Clean(pcts, SectionFinder.MaxSections);
}

/// <summary>Places on a lap as he saves them (turns, sections).</summary>
internal static class TrackPcts
{
    /// <summary>In range, finite, in lap order, at most <paramref name="max"/>.</summary>
    public static double[] Clean(double[]? pcts, int max) =>
        [.. (pcts ?? []).Where(p => double.IsFinite(p) && p is >= 0 and < 1).Distinct().Order().Take(max)];
}

/// <summary>A saved race plan (12-14): the briefing's inputs for a track, car and race length (12-19), as the briefing
/// asks with them.</summary>
internal sealed record SavedRacePlan(int TrackId, int CarId, DateTime SavedUtc)
{
    /// <summary>Rule 3: plans kept, the oldest dropped first.</summary>
    public const int Max = 50;

    /// <summary>Rule 3: plans kept for one track and car (12-19), the oldest dropped first.</summary>
    public const int PerCombo = 10;

    public int? Laps { get; init; }
    public double? Minutes { get; init; }
    public int? QualiLaps { get; init; }
    public double? QualiMinutes { get; init; }
    public bool QualiLastLapFinishes { get; init; } = true;
    public int? QualiRun { get; init; }
    public double QualiWindowEndS { get; init; }
    public double? OverallLeaderLapS { get; init; }

    /// <summary>The pit rules the plan was made for (12-23); null: the session's, else fuel then tyres.</summary>
    public PitRule? PitRule { get; init; }
    public double? TankL { get; init; }

    /// <summary>Laps of fuel before the green, as he typed it (12-19); null: Soma's.</summary>
    public double? BeforeGreenLaps { get; init; }
    public bool Wet { get; init; }

    /// <summary>The strategy saved and its stops (12-14, for the plan on the grid): the laps it stops on and whether each
    /// takes tyres; empty when the briefing had no stop (or not enough to know).</summary>
    public Strategy Strategy { get; init; }

    /// <summary>The costed twin was saved (12-29): live, the box call prices each stop's tyres again at the falloff it was
    /// priced with (seconds a lap per lap on the set).</summary>
    public bool Costed { get; init; }

    public double TyreSPerLap { get; init; }

    /// <summary>The briefing's leave-by time for qualifying with this plan, session clock seconds left (12-14; on the plan
    /// since 12-19, so the plan picked for the race gives its countdown and it doesn't expire); null: none.</summary>
    public double? QualiLeaveByS { get; init; }

    /// <summary>The run's laps the leave-by counted (his Run, else as many as fit) and the lap it was worked at: "safe by"
    /// counts from them (C1, 12-23), the lap until he has one of his own this event. Null on plans saved before.</summary>
    public int? QualiRunLaps { get; init; }

    public double? QualiLapS { get; init; }

    /// <summary>Rule 3's bound on a run's laps.</summary>
    public const int MaxQualiRun = 100;

    /// <summary>A day on the session clock: longer is not a qualifying time.</summary>
    public const double MaxClockS = 86_400;

    public int[] StopLaps { get; init; } = [];
    public bool[] StopTyres { get; init; } = [];

    /// <summary>When he last picked this plan in the briefing (12-19); null: never, its save counts as the pick.</summary>
    public DateTime? PickedUtc { get; init; }

    /// <summary>Saved or picked, whichever is later: the newest is his pick for its track and car.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTime TouchedUtc => PickedUtc is { } picked && picked > SavedUtc ? picked : SavedUtc;

    public bool Is(int trackId, int carId) => TrackId == trackId && CarId == carId;

    /// <summary>The race length this plan was saved for.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public RaceLength Length => new(Laps, Minutes);

    /// <summary>The same race: the same laps, or the same minutes to the half minute; a plan with neither matches none.</summary>
    public bool SameLength(RaceLength race)
    {
        ArgumentNullException.ThrowIfNull(race);
        return Laps is { } laps ? race.Laps == laps
            : Minutes is { } minutes && race.Laps is null && race.Minutes is { } m && Math.Abs(m - minutes) < 0.5;
    }

    /// <summary>The plan for this race (his, 12-19, "a race plan picker"): the newest saved with the race's length, else
    /// his pick for the track and car (its qualifying countdown; the grid races only a plan of its length,
    /// <see cref="OnTheGrid"/>); null when none is saved. Plans don't expire (his, 12-19).</summary>
    public static SavedRacePlan? For(IEnumerable<SavedRacePlan> plans, int trackId, int carId, RaceLength race)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(race);
        List<SavedRacePlan> here = [.. plans.Where(p => p.Is(trackId, carId)).Take(Max)];
        return here.Where(p => p.SameLength(race)).MaxBy(p => p.SavedUtc) ?? here.MaxBy(p => p.TouchedUtc);
    }

    /// <summary>The plan the grid races (his, 12-20: "plan from the fuel in the car and say so"): the one found for this
    /// race when it has the race's length; else none, with the found one's length, so the grid plans from the fuel in the
    /// car and says so. No plan found: neither.</summary>
    public static (SavedRacePlan? Races, RaceLength? SavedFor) OnTheGrid(SavedRacePlan? found, RaceLength? race)
    {
        if (found is null)
        {
            return (null, null);
        }
        return race is not null && found.SameLength(race) ? (found, null) : (null, found.Length);
    }

    /// <summary>The plans after saving <paramref name="plan"/>: it replaces a plan of its track, car and length, and
    /// each track and car keeps its newest <see cref="PerCombo"/>.</summary>
    public static SavedRacePlan[] Saving(IReadOnlyList<SavedRacePlan> plans, SavedRacePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(plan);
        List<SavedRacePlan> kept = [.. plans.Where(p => !p.SavedAs(plan.TrackId, plan.CarId, plan.Laps, plan.Minutes))];
        List<SavedRacePlan> same = [.. kept.Where(p => p.Is(plan.TrackId, plan.CarId)).OrderBy(p => p.SavedUtc)];
        foreach (SavedRacePlan old in same.Take(Math.Max(0, same.Count - (PerCombo - 1))))
        {
            kept.Remove(old);
        }
        return [.. kept.TakeLast(Max - 1), plan];
    }

    /// <summary>Saved for this track, car and race length, as <see cref="Saving"/> replaces it.</summary>
    internal bool SavedAs(int trackId, int carId, int? laps, double? minutes) => Is(trackId, carId) && Laps == laps && Minutes == minutes;

    /// <summary>Race this, confirmed, on a strategy row (A1, 12-30): the plan saved for the briefing's track, car and race length
    /// races the strategy picked, with that strategy's own stops and tyres, and is his pick. The Motegi 90 min grid (12-29) said
    /// the 12-28 plan, "Full, then even with spare, one stop, lap 25, fuel only", with Save a stop (costed) picked after it was
    /// saved. No plan saved for that length: the plans as they were.</summary>
    public static SavedRacePlan[] Racing(IReadOnlyList<SavedRacePlan> plans, BriefingAsk ask, StrategyLine line, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(ask);
        ArgumentNullException.ThrowIfNull(line);
        (int[] laps, bool[] tyres) = StopsOf(line);
        return [.. plans.Take(Max).Select(p => p.SavedAs(ask.TrackId, ask.CarId, ask.Laps, ask.Minutes)
            ? p with { Strategy = line.Strategy, Costed = line.Costed, StopLaps = laps, StopTyres = tyres, TyreSPerLap = line.TyreSPerLap, PickedUtc = nowUtc }
            : p)];
    }

    /// <summary>The plan on the grid: null with no stops known.</summary>
    public RacePlanFact? GridCall() => StopLaps.Length > 0 ? new RacePlanFact(Strategy, StopLaps, StopTyres) : null;

    /// <summary>The stops of a strategy line: the lap each stint ends on, all but the last, and its tyres.</summary>
    public static (int[] Laps, bool[] Tyres) StopsOf(StrategyLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var laps = new List<int>(line.Stops.Count);
        int lap = 0;
        foreach (int n in line.StintLaps.Take(line.Stops.Count))
        {
            lap += n;
            laps.Add(lap);
        }
        return ([.. laps], [.. line.Stops.Select(s => s.Tyres)]);
    }

    public static SavedRacePlan From(BriefingAsk ask, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(ask);
        return new SavedRacePlan(ask.TrackId, ask.CarId, nowUtc)
        {
            Laps = ask.Laps,
            Minutes = ask.Minutes,
            QualiLaps = ask.Quali?.Laps,
            QualiMinutes = ask.Quali?.Minutes,
            QualiLastLapFinishes = ask.QualiLastLapFinishes,
            QualiRun = ask.QualiRun,
            QualiWindowEndS = ask.QualiWindowEndS,
            OverallLeaderLapS = ask.OverallLeaderLapS,
            PitRule = ask.PitRule,
            TankL = ask.TankL,
            BeforeGreenLaps = ask.BeforeGreenLaps,
            Wet = ask.Wet,
        };
    }
}

/// <summary>A strategy he confirmed in the briefing for one track and car (12-13); it stands until another is confirmed
/// (12-19: saved plans don't expire, so neither does this; it was a day).</summary>
internal sealed record StrategyConfirmation(int TrackId, int CarId, DateTime AtUtc)
{
    public bool Holds(int trackId, int carId) => TrackId == trackId && CarId == carId;
}
