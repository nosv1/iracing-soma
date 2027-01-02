namespace Soma;

internal abstract record RaceDistanceMilestone;

internal sealed record LapsRemainingMilestone(int LapsRemaining) : RaceDistanceMilestone;

internal sealed record PercentRemainingMilestone(double PercentRemaining) : RaceDistanceMilestone;

internal sealed record PlayerConstants(IReadOnlyList<RaceDistanceMilestone> RaceMilestones);

/// <summary>Per-player constants and which race milestones are still to come this session.</summary>
internal sealed class Player
{
    private readonly List<RaceDistanceMilestone> _raceMilestones = [];

    public Player(PlayerConstants constants)
    {
        Passes.Window = PaceWindow;
        Pace.Window = PaceWindow;
        ArgumentNullException.ThrowIfNull(constants);
        Constants = constants;
        _next = constants;
        HandleSessionChange();
    }

    public PlayerConstants Constants { get; private set; }

    /// <summary>Milestones to arm at the next session change (Chris, 12-09: set on the page).
    /// Not mid-session: re-arming would say passed milestones again.</summary>
    private PlayerConstants _next;

    public void UseConstants(PlayerConstants constants)
    {
        ArgumentNullException.ThrowIfNull(constants);
        _next = constants;
    }

    /// <summary>A new player for another event: only the milestones to arm carry over (12-20: Nashville's laps and burn
    /// carried into Lime Rock).</summary>
    public Player ForNextEvent() => new(_next);
    public IReadOnlyList<RaceDistanceMilestone> RaceMilestones => _raceMilestones;
    public List<ReachedRaceDistanceMilestone> Events { get; } = [];
    public IncidentWatch Incidents { get; } = new();
    /// <summary>Cold tyres after new ones or the garage (12-21).</summary>
    public ColdTyresWatch ColdTyres { get; } = new();
    public ColdTyresFact? NewColdTyres { get; private set; }
    /// <summary>How pace is read for every comparison (12-10, his: settings).</summary>
    public PaceWindow PaceWindow { get; } = new();
    public PassWatch Passes { get; } = new();
    /// <summary>When his class starts (12-13, BWRL's split start).</summary>
    public ClassStartWatch ClassStart { get; } = new();
    public OffWatch Offs { get; } = new();
    public TyreWatch Tyres { get; } = new();
    /// <summary>Rain starting, stopping and changing (12-20).</summary>
    public RainWatch Rain { get; } = new();
    public RainFact? NewRain { get; private set; }
    public PitStopWatch PitStop { get; } = new();
    public PitBoxWatch PitBox { get; } = new();
    public FuelWatch Fuel { get; } = new();
    /// <summary>The fuel window and how many laps early he can box (12-20).</summary>
    public FuelWindowWatch FuelWindow { get; } = new();
    /// <summary>The window opening or the spare changing, at the line; null most frames.</summary>
    public EventFact? NewFuelWindow { get; private set; }

    /// <summary>"Safe by" in timed qualifying (C1, 12-23); updated by the pipeline, which has the track's spots.</summary>
    public QualiSafeWatch QualiSafe { get; } = new();

    /// <summary>The fuel window's silent service (B1, 12-23).</summary>
    public WindowServiceWatch WindowService { get; } = new();

    /// <summary>A service to set this frame, silently: a line in the fuel window with no box call setting one; else null.</summary>
    public PitPlan? NewWindowService { get; private set; }

    /// <summary>The service the pit wall shows (his, 01-01: "pit wall and soma need to use same numbers"; it had worked the fill
    /// out again every second, 82 / 85 into the pits at Motegi while Soma had set 82): the last one Soma set this stint (the box
    /// call's, or the fuel window's at a line), else what the box call would set, worked out at his last line; null before his
    /// stint's first line.</summary>
    public PitPlan? ServiceShown { get; private set; }

    private bool _serviceSet, _serviceInStall;
    public PitLeaveWatch PitLeave { get; } = new();
    /// <summary>Box ahead of the class leader (12-13).</summary>
    public BoxAheadWatch BoxAhead { get; } = new();

    /// <summary>Turn numbers on the first out lap of practice (12-19); fed by the app with the track's turns.</summary>
    public TurnIntro Turns { get; } = new();

    /// <summary>Each turn's slowest speed against his best lap's, practice (12-28); fed by the app with the track's turns.</summary>
    public MinSpeedWatch MinSpeeds { get; } = new();

    /// <summary>His burn each lap, after the line (12-29).</summary>
    public FuelRateWatch FuelRates { get; } = new();
    public PaceCarWatch PaceCar { get; } = new();
    public GetReadyWatch GetReady { get; } = new();
    /// <summary>"Box, box" before pit entry on the lap he's coming in (12-13).</summary>
    public BoxReminder BoxReminder { get; } = new();
    public TyreStintWatch TyreStints { get; } = new();

    /// <summary>The lap he just finished had no caution in it (12-09: no caught calls from a
    /// bunched-up field). True until a caution is seen.</summary>
    public bool LastLapGreen { get; private set; } = true;
    private bool _lapGreen = true;
    public PitServiceWatch PitService { get; } = new();

    /// <summary>His black flag, and his pit service under it (12-24).</summary>
    public PenaltyWatch Penalty { get; } = new();
    public PenaltyServiceWatch PenaltyService { get; } = new();
    public PenaltyFact? NewPenalty { get; private set; }

    /// <summary>Pit service to tick this frame for the black flag, or null.</summary>
    public PitTicks? NewTicks { get; private set; }
    public BlueFlagWatch BlueFlags { get; } = new();
    /// <summary>Faster cars approaching: other classes in a race, anyone in practice (12-20).</summary>
    public ApproachWatch Approach { get; } = new();
    public LappedAheadWatch LappedAhead { get; } = new();
    public GridWatch Grid { get; } = new();

    /// <summary>Leave the box in qualifying (12-14).</summary>
    public QualiExitWatch QualiExit { get; } = new();
    public HotLapWatch HotLap { get; } = new();
    public RejoinWatch Rejoin { get; } = new();
    /// <summary>A car leaving the pits as he gets there (12-24).</summary>
    public PitExitWatch PitExits { get; } = new();
    public PitOutWatch PitOut { get; } = new();

    /// <summary>A car he's racing pits and comes out around him (12-24).</summary>
    public CarPitsWatch CarPits { get; } = new();
    public CarPitsFact? NewCarPits { get; private set; }

    /// <summary>The car a place either side of him serves a black flag (12-25).</summary>
    public CarPenaltyWatch CarPenalty { get; } = new();
    public CarPenaltyFact? NewCarPenalty { get; private set; }

    /// <summary>Cars further than this from him aren't in the call after he leaves the pits.</summary>
    public double AroundRangeS { get; set; } = AroundFact.DefaultRangeS;
    public BestLapWatch BestLaps { get; } = new();

    /// <summary>"Debris" once per section (01-01, his).</summary>
    public DebrisWatch Debris { get; } = new();
    public QualifyingWatch Qualifying { get; } = new();

    /// <summary>Whether iRacing kept his last lap.</summary>
    public LapVerdictWatch LapVerdict { get; } = new();
    /// <summary>Catching or managing, across laps (lap calls).</summary>
    public PaceWatch Pace { get; } = new();
    /// <summary>A qualifying wrap-up or drop to say this frame; null most frames.</summary>
    public QualifyingFact? NewQualifying { get; private set; }
    /// <summary>A lapping car's countdown call this frame; null most frames.</summary>
    public BlueFact? NewBlue { get; private set; }
    /// <summary>A faster car or a string of them, counted in, this frame; null most frames.</summary>
    public ApproachFact? NewApproach { get; private set; }
    /// <summary>Catching a car he's lapping, this frame; null most frames.</summary>
    public LappedAheadFact? NewLappedAhead { get; private set; }
    public BoxAheadFact? NewBoxAhead { get; private set; }
    public BoxReminderFact? NewBoxReminder { get; private set; }

    /// <summary>A "box this lap" arms the reminder; "too late" takes it back.</summary>
    private void ArmBoxReminder(BoxAheadFact? boxAhead)
    {
        if (boxAhead is { IsBoxThisLap: true })
        {
            BoxReminder.Arm();
        }
        else if (boxAhead is { Call: BoxAheadCall.Missed })
        {
            BoxReminder.Disarm();
        }
    }
    /// <summary>A lap race's gridding countdown mark, and the grid alarm, this frame; null most frames.</summary>
    public TimeLeftFact? NewGridMark { get; private set; }
    public GridAlarmFact? NewGridAlarm { get; private set; }

    public QualiExitFact? NewQualiExit { get; private set; }

    /// <summary>His saved race plan for this track, car and race length (12-14, 12-19), set by the app; said once as he
    /// gets in the car on the grid. None saved: <see cref="GridPlan"/> from the fuel in the car (12-19).</summary>
    public RacePlanFact? RacePlan { get; set; }

    /// <summary>The length of his saved plan for this track and car when none has this race's length (his, 12-20), set by
    /// the app: the grid plan is then from the fuel in the car and says so. Null: it fits, or none is saved.</summary>
    public RaceLength? SavedPlanFor { get; set; }

    /// <summary>The plan has been said this session.</summary>
    private bool _planSaid;

    public RacePlanFact? NewRacePlan { get; private set; }
    /// <summary>A hot lap closing on his out lap, this frame; null most frames.</summary>
    public HotLapFact? NewHotLap { get; private set; }
    /// <summary>Wait or safe to rejoin while he's stopped or slow, this frame; null most frames.</summary>
    public RejoinFact? NewRejoin { get; private set; }
    /// <summary>A car leaving the pits as he gets there, this frame; null most frames.</summary>
    public PitExitFact? NewPitExit { get; private set; }
    public EventFact? NewPitOut { get; private set; }
    public AroundFact? NewAround { get; private set; }
    /// <summary>A session or personal best this frame; null most frames.</summary>
    public BestLapFact? NewBestLap { get; private set; }
    /// <summary>Box or stay out, fuel and tyres, when a caution starts (said at its first line); null most frames.</summary>
    public StrategyFact? NewStrategy { get; private set; }
    /// <summary>Leave the pits or lose a lap, counting down in the stall; null most frames.</summary>
    public EventFact? NewLeave { get; private set; }
    /// <summary>Fuel to the end, at the line or a caution; null most frames.</summary>
    public FuelFact? NewFuel { get; private set; }
    /// <summary>What the stop is for, on entering pit road; null most frames.</summary>
    public PitServiceFact? NewPitService { get; private set; }
    /// <summary>A count into his pit box this frame; null most frames.</summary>
    public PitBoxFact? NewPitBox { get; private set; }
    /// <summary>A repair call to say this frame; null most frames.</summary>
    public PitFact? NewPit { get; private set; }
    /// <summary>A tyre / track mismatch to say this frame; null most frames.</summary>
    public TyreFact? NewTyres { get; private set; }
    /// <summary>The car ahead after a pass that held; null most frames.</summary>
    public PassFact? NewPass { get; private set; }
    /// <summary>A car ahead that went off: back up to speed, towed, or his gain from passing it; null most frames.</summary>
    public EventFact? NewWentOff { get; private set; }
    /// <summary>Incidents to say this frame, once settled; null most frames.</summary>
    public IncidentFact? NewIncidents { get; private set; }

    /// <summary>The race's incident allowance, said once (official races, 12-23); null most frames.</summary>
    public IncidentAllowanceFact? NewIncidentAllowance { get; private set; }

    /// <summary>Re-arms every milestone from the constants (the constants never change).</summary>
    public void HandleSessionChange()
    {
        Constants = _next;
        _raceMilestones.Clear();
        _raceMilestones.AddRange(Constants.RaceMilestones);
    }

    public void HandleReachedRaceMilestone(double? timeRemaining, double? lapsRemaining)
    {
        if (_raceMilestones.Count == 0)
        {
            throw new InvalidOperationException("no milestone left to reach");
        }
        Events.Add(new ReachedRaceDistanceMilestone(_raceMilestones[0], timeRemaining, lapsRemaining));
        _raceMilestones.RemoveAt(0);
    }

    /// <summary>The plan, once a race session, the first frame he's in the car before the start (his, 12-19: "the moment I
    /// hit the grid button"): the saved one, else Full tanks from the fuel in the car; nothing while the burn or the laps
    /// left aren't known yet (tried again each frame on the grid; still none at the start, see
    /// <see cref="PlanOnceBurnKnown"/>).</summary>
    private RacePlanFact? PlanOnTheGrid(Session session)
    {
        bool onGrid = session.IsRace && session.PlayerInCar && session.State is SessionState.GetInCar or SessionState.Warmup or SessionState.ParadeLaps;
        if (!onGrid || _planSaid)
        {
            return null;
        }
        RacePlanFact? plan = RacePlan ?? FromTheFuel(session);
        _planSaid = plan is not null;
        return plan;
    }

    /// <summary>No plan said on the grid for want of a burn (his, 12-20: "once it notices the burn ... lmk a new strat is
    /// avail if pitting is going to be needed"): at the line, once his own burn is measured (<see cref="FuelWatch.MinLaps"/>
    /// clean green laps), the plan from the fuel in the car, its stops as race laps; said once, and nothing when the fuel
    /// reaches the end.</summary>
    private RacePlanFact? PlanOnceBurnKnown(Session session)
    {
        if (_planSaid || RacePlan is not null || !session.IsRace || session.State != SessionState.Racing
            || session.PlayerCar is not { NewLapDetected: true } me || Fuel.LitresPerMinute is null)
        {
            return null;
        }
        if (FromTheFuel(session) is not { } plan)
        {
            return null; // the laps left aren't known yet: tried again next lap
        }
        _planSaid = true;
        int done = Math.Max(0, me.EventLapsCompleted);
        return plan.StopLaps.Count == 0 ? null : plan with { StopLaps = [.. plan.StopLaps.Select(lap => lap + done)] };
    }

    /// <summary>The plan with how many laps early he can box (his, 12-20), when its stops are the fewest the fuel needs; the
    /// window's changes are counted from it.</summary>
    private RacePlanFact WithSpare(Session session, RacePlanFact plan)
    {
        if (WindowCounts(session).Worst is not { } counts || FuelWindowWatch.Pot(counts) is not { } pot
            || pot.Stops != plan.StopLaps.Count)
        {
            return plan;
        }
        FuelWindow.Said(pot.Spare, pot.Stops);
        return plan with { SpareLaps = pot.Spare };
    }

    /// <summary>The fuel window's two ends (his, 12-20, error bars on the burn): at his highest burn of his last five laps
    /// (until he has five, the burn), a timed race's leader's extra lap counted when it's within the fuel call's border;
    /// and at his lowest burn, null until he has five. The pit wall reads them too (12-30).</summary>
    internal (StintCounts? Worst, StintCounts? Best) WindowCounts(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool extraLap = session.DurationType == DurationType.Timed && session.ExtraLapGainS() is { } gain && gain <= Fuel.BorderS;
        (double Lowest, double Highest)? range = Fuel.BurnRange;
        return (BoxAhead.Counts(session, range?.Highest ?? Fuel.LitresPerLap, extraLap ? 1 : 0),
            range is { } r ? BoxAhead.Counts(session, r.Lowest) : null);
    }

    /// <summary>Full tanks from the fuel in the car now over his laps left (<see cref="GridPlan"/>), its laps counted from
    /// now; null while the burn, the laps left or the session info aren't known.</summary>
    private RacePlanFact? FromTheFuel(Session session)
    {
        if (Fuel.LitresPerLap is not { } perLap || session.HisLapsLeft is not { } lapsLeft || session.Info is not { } info)
        {
            return null;
        }
        bool oval = info.Weekend.IsOval;
        double marginL = oval ? BoxAhead.OvalMarginLaps * perLap : BoxAhead.RoadMarginL;
        double spareL = Fuel.LitresFor(BoxAhead.SpareMinutes);
        RacePlanFact? plan = GridPlan.FromFuel(session.FuelLevelL, info.FuelMaxL, perLap, lapsLeft, marginL,
            new TyreRule(oval, info.FullTankL, BoxAhead.TyreLifePercent, BoxAhead.TyresFor(info.Weekend.PitRule), info.Weekend.PitRule,
                BoxAhead.Prior?.LitresPerS ?? 0), BoxAhead.Strategy, spareL,
            new StopReserve(Fuel.ReserveLaps(session, 1), Fuel.BurnOverPercent)); // the box call's reserve: its spare (and extra lap), and the over-burn
        return plan is null ? null : plan with { SavedFor = SavedPlanFor };
    }

    public void HandleFrame(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.PaceWindow = PaceWindow;
        session.LeaderStopS = CarPits.LeaderStopS(session, Fuel.LitresPerLap, BoxAhead.Prior); // the stops seen up to the last frame
        session.LeaderMaySkipStop = CarPits.LeaderMaySkipStop;
        Events.Clear();
        if (session.Events.OfType<SessionChanged>().Any())
        {
            HandleSessionChange();
            _planSaid = false;
            Fuel.PlanSaidStops = null;
        }
        session.ClassStarted = ClassStart.Update(session);
        CheckForLapMilestones(session);
        if (session.CautionOut)
        {
            _lapGreen = false;
        }
        if (session.PlayerCar is { NewLapDetected: true })
        {
            LastLapGreen = _lapGreen;
            _lapGreen = !session.CautionOut;
        }
        TyreStints.Update(session, LastLapGreen);
        NewIncidents = Incidents.Update(session);
        NewIncidentAllowance = Incidents.UpdateAllowance(session);
        MarkLapClean(session); // before the watches that read it (qualifying, 12-13)
        LapVerdict.Update(session);
        Qualifying.LapOpen = LapVerdict.Waiting;
        NewWentOff = Offs.Update(session);
        NewPass = Passes.Update(session, Offs);
        NewTyres = Tyres.Update(session);
        NewRain = Rain.Update(session);
        NewColdTyres = ColdTyres.Update(session);
        NewFuel = Fuel.Update(session);
        NewStrategy = null;
        if (NewFuel is { Caution: true } cautionFuel)
        {
            // Ovals only (his, 12-13: "we cannot use oval caution code for road courses"); a road course's caution is
            // his to design, once a recording shows how a league's safety car runs.
            NewStrategy = session.Info?.Weekend.IsOval == true ? new StrategyFact(cautionFuel, TyreStints.Advice(session), Fuel.LitresPerLap, Fuel.ReserveLaps(session, cautionFuel.LapsLeft)) : null;
            NewFuel = null;
        }
        (StintCounts? worst, StintCounts? best) = WindowCounts(session);
        NewFuelWindow = FuelWindow.Update(session, worst, best);
        if (FuelWindow.LeftWithSpare is { } spare && NewFuel is { Stint: { Leaving: true } stint } leaving)
        {
            NewFuel = leaving with { Stint = stint with { SpareLaps = spare } };
        }
        BoxAhead.OvalTyres = TyreStints.Advice(session); // an oval's green stop goes by the caution call's share (12-28)
        NewBoxAhead = BoxAhead.Update(session, Fuel, PaceWindow);
        bool boxCallSets = NewBoxAhead is { Service: not null };
        NewWindowService = WindowService.Update(session,
            FuelWindow.OpenAtLine && !boxCallSets && session.PlayerCar is { } car ? BoxAhead.ServiceFor(session, car, Fuel) : null);
        ArmBoxReminder(NewBoxAhead);
        NewBoxReminder = BoxReminder.Update(session);
        NewLeave = PitLeave.Update(session);
        NewPitService = PitService.Update(session);
        UpdatePenalty(session);
        ShowService(session);
        NewPitBox = PitBox.Update(session);
        NewPit = PitStop.Update(session);
        NewRejoin = Rejoin.Update(session); // before the counts behind him, which wait while it runs (12-28)
        NewBlue = BlueFlags.Update(session, Rejoin.Waiting);
        NewApproach = Approach.Update(session, Rejoin.Waiting);
        NewLappedAhead = LappedAhead.Update(session);
        (NewGridMark, NewGridAlarm) = Grid.Update(session);
        NewQualiExit = QualiExit.Update(session);
        NewRacePlan = PlanOnTheGrid(session) ?? PlanOnceBurnKnown(session);
        if (NewRacePlan is { } said)
        {
            NewRacePlan = WithSpare(session, said);
            Fuel.PlanSaidStops = said.StopLaps;
            NewFuel = NewFuel is { Caution: false } ? null : NewFuel; // the plan just said is the fuel's line
        }
        NewHotLap = HotLap.Update(session);
        NewPitExit = PitExits.Update(session);
        NewPitOut = PitOut.Update(session, PitExits.Here);
        NewAround = PitOut.JustOut && session.IsRace && !session.CautionOut ? AroundFact.Now(session, AroundRangeS) : null;
        NewCarPits = CarPits.Update(session, Fuel.LitresPerLap);
        NewCarPenalty = CarPenalty.Update(session);
        NewBestLap = BestLaps.Update(session);
        NewQualifying = Qualifying.Update(session);
    }

    /// <summary>Keeps <see cref="ServiceShown"/>: what Soma set, else its sum at his line; through the stop, what was set.</summary>
    private void ShowService(Session session)
    {
        if (!session.IsRace || session.PlayerCar is not { } car)
        {
            (ServiceShown, _serviceSet, _serviceInStall) = (null, false, false);
            return;
        }
        if ((NewBoxAhead?.Service ?? NewWindowService) is { } set)
        {
            (ServiceShown, _serviceSet) = (set, true);
            return;
        }
        if (session.InPitStall || _serviceInStall)
        {
            // The stop shows what it was set to; leaving it, the next stint starts empty until its first line.
            (ServiceShown, _serviceSet, _serviceInStall) = session.InPitStall ? (ServiceShown, false, true) : (null, false, false);
            return;
        }
        if (!_serviceSet && car.NewLapDetected && !session.PlayerOnPitRoad)
        {
            ServiceShown = BoxAhead.ServiceFor(session, car, Fuel);
        }
    }

    /// <summary>Coming in under a black flag is for that, not for what's ticked; the window's service waits for it.</summary>
    private void UpdatePenalty(Session session)
    {
        NewPenalty = Penalty.Update(session, cameIn: NewPitService is not null);
        NewPitService = Penalty.On ? null : NewPitService;
        NewTicks = PenaltyService.Update(session, Penalty.On);
        if (!PenaltyService.Holding)
        {
            return;
        }
        if (NewWindowService is { } plan)
        {
            PenaltyService.Keep(plan);
            NewWindowService = null;
        }
        WindowService.Forget();
    }

    /// <summary>Stamps the lap the player just finished clean or not.</summary>
    private void MarkLapClean(Session session)
    {
        if (Incidents.LastLapClean is not { } clean || session.PlayerCar is not { } car
            || !car.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps)
            || !laps.TryGetValue(car.EventLapsCompleted, out Lap? lap))
        {
            return;
        }
        laps[lap.LapNumber] = lap with { Clean = clean };
    }

    /// <summary>At the player's crossing, every reached milestone is dropped and only the most
    /// current is said (Chris, 12-09: a passed one said late is wrong, "10 laps to go" after the
    /// white flag at Spa).</summary>
    private void CheckForLapMilestones(Session session)
    {
        if (_raceMilestones.Count == 0 || !session.IsRace || session.PlayerCar is not { NewLapDetected: true })
        {
            return;
        }
        int? lapsLeft = session.LapsRemaining;
        double? percentLeft = session.PercentRemaining;
        List<RaceDistanceMilestone> reached = _raceMilestones.Where(m => IsReached(m, lapsLeft, percentLeft)).ToList();
        if (reached.Count == 0)
        {
            return;
        }
        _raceMilestones.RemoveAll(reached.Contains);
        Events.Add(new ReachedRaceDistanceMilestone(MostCurrent(reached), session.SessionTimeRemain, lapsLeft));
    }

    private static bool IsReached(RaceDistanceMilestone milestone, int? lapsLeft, double? percentLeft) => milestone switch
    {
        LapsRemainingMilestone lap => lapsLeft is { } laps && laps <= lap.LapsRemaining,
        PercentRemainingMilestone pct => percentLeft is { } percent && percent <= pct.PercentRemaining,
        _ => throw new InvalidOperationException($"unknown milestone {milestone}"),
    };

    /// <summary>A lap count is closer to the end than a share of the race: the fewest laps, else
    /// the smallest share.</summary>
    private static RaceDistanceMilestone MostCurrent(List<RaceDistanceMilestone> reached)
    {
        if (reached.Count == 0)
        {
            throw new ArgumentException("no milestone reached", nameof(reached));
        }
        LapsRemainingMilestone? fewestLaps = reached.OfType<LapsRemainingMilestone>().MinBy(m => m.LapsRemaining);
        return fewestLaps ?? (RaceDistanceMilestone)reached.OfType<PercentRemainingMilestone>().MinBy(m => m.PercentRemaining)!;
    }
}
