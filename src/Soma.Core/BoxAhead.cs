namespace Soma;

/// <summary>A stop at this track in this car, from races.db: drive-through + box in + launch + the fill's fixed part,
/// and the fill rate (12-11: his own stops in the car only).</summary>
internal sealed record StopPrior(double FixedS, double LitresPerS);

/// <summary>Box ahead of the class leader (Chris, 12-13, from his old endurance sheet: "the biggest gap to P1 to be able
/// to pit and come out before the leader", so the stop doesn't put him in the leader's traffic). The leader is
/// behind him on the road by the time it takes them to reach him; a stop costs the drive-through, the box, the fill and
/// the tyres. The decision is pit entry (his, 12-13: "that call is relative to the pit entry line"): just past it, staying
/// out, with a stop due, the pit entries left before that cushion, less the stop and <see cref="MarginS"/>, is gone at the
/// leader's gain on typical pace. Within <see cref="WithinLaps"/>: "Box within N laps", every lap, at once (his: "if it's
/// an emergency for strategy's sake, the engineer can step in at any time"). None left: "Too late", right there; then,
/// at the pit entry before the lap the leader catches him, "The leader will catch you this lap. Box this lap" (his: go as
/// long as possible, and be in the pits as they come by); by sooner than the pace said: "Leader's by. Box this lap". Pit entry is learned from the
/// cars that use it; until 3 have, the line stands in. Silent without the stop's numbers (no stops here), a burn, or a
/// stop due; fuel short before the window closes is the fuel call's. Silent too when boxing now would add a stop (his,
/// 12-20: "we only pit ahead of someone if the number of stops does not increase"; <see cref="Now"/>).</summary>
internal sealed class BoxAheadWatch
{
    /// <summary>His defaults (12-13); set on the page.</summary>
    public const int DefaultWithinLaps = 3;
    public const double DefaultMarginS = 3;

    /// <summary>A tyre change at the Glen in the Merc (12-13, one stop: 33.7 s stopped for 30.1 L), sequential service.</summary>
    public const double DefaultTyresS = 21;

    public int WithinLaps { get; set; } = DefaultWithinLaps;
    public double MarginS { get; set; } = DefaultMarginS;

    /// <summary>Tyres take this long (sequential service); 0 = never tyres.</summary>
    public double TyresS { get; set; } = DefaultTyresS;

    /// <summary>Four tyres with fuel and tyres together (IMSA rules): 11.7 s at the Glen 12-20 in the Merc, both stops that took
    /// them (his OK as the default, 12-23; one car, so not yet known for others).</summary>
    public const double DefaultTogetherTyresS = 11.7;

    /// <summary>Tyres take this long when they go on with the fuel (<see cref="PitRule.Together"/>); 0 = never tyres.</summary>
    public double TogetherTyresS { get; set; } = DefaultTogetherTyresS;

    /// <summary>The tyre change's time under a rule.</summary>
    public double TyresFor(PitRule rule) => rule == PitRule.Together ? TogetherTyresS : TyresS;

    /// <summary>Tyres cost nothing (his, 12-20 at the Glen and 12-23: "change tires when they're free"): they go on with the
    /// fuel, and the fill takes at least as long.</summary>
    public static bool Free(PitRule rule, double fillS, double tyresS) => rule == PitRule.Together && tyresS > 0 && fillS >= tyresS;

    /// <summary>His rule (12-14, replacing 12-13's "over half a tank"): a set lasts this share of the car's tank as built
    /// (not the capped one), percent: 1.5 tanks, the Merc's 159 L. Counted in green running only (his, 12-28: "160% should be
    /// based on green flag running only"): no formation, cautions, reserve or fuel left at the flag.</summary>
    public const double DefaultTyreLifePercent = 150;

    public double TyreLifePercent { get; set; } = DefaultTyreLifePercent;

    /// <summary>His saved plan is a costed one (12-29): each road stop's tyres priced again from the race as it stands, at this
    /// falloff (seconds a lap per lap on the set), <see cref="CostedTyres"/>. Null: the set's life decides.</summary>
    public double? CostedTyreSPerLap { get; set; }

    /// <summary>Tyres at a stop: the set, having run <paramref name="ageL"/> of fuel under green, would pass its life in the
    /// next stint's green laps (<paramref name="nextL"/>, laps × burn); and tyres take time at all. Taken at the last stop
    /// before the set runs out. The briefing, the grid plan and the box call all count it so (12-28).</summary>
    public static bool Tyres(double ageL, double nextL, double tankL, double lifePercent, double tyresS) =>
        tyresS > 0 && tankL > 0 && ageL + nextL > tankL * lifePercent / 100;

    /// <summary>Tyres at the stop before the last instead of on a short last stint (his, 12-28: "if the final stop is going to be a
    /// splash and dash or a shorter stint, that tyre switch should go to the stop before it"; his old sheet's flex stint, "the
    /// final pit will only be a refuel stop and no tire change"; an even one too, his 12-28: "yes"): the last stint is no longer
    /// in whole laps, the set he's on, having run <paramref name="ageL"/>, won't reach the flag <paramref name="toFlagL"/> away
    /// (the green laps to it × burn, as <see cref="Tyres"/> counts), and a new set here will. Asked only at the stop before the last.</summary>
    public static bool TyresBeforeShortLast(double ageL, double toFlagL, bool lastNotLonger, double tankL, double lifePercent, double tyresS) =>
        lastNotLonger && Tyres(ageL, toFlagL, tankL, lifePercent, tyresS) && !Tyres(0, toFlagL, tankL, lifePercent, tyresS);

    /// <summary>An oval's tyres, the caution call's even share of the green laps as it stands (his, 12-28: "we can have that
    /// call for a green flag pit stop too ... it'll be on me for now to manage the risk"); null without a set limit. Set by the
    /// player each frame. Road courses keep their own rule.</summary>
    public TyreStintFact? OvalTyres { get; set; }

    /// <summary>Fuel burnt on the set he's on under green (12-14; green only since 12-28, his): reset when iRacing counts a new
    /// set (the start counts as one).</summary>
    public double SetAgeL { get; private set; }

    private readonly TyreSetWatch _sets = new();
    private bool _setsSeen;
    private double _lastFuelL = -1;

    /// <summary>Adds this frame's burn to the set's age; a new set or session starts it again. A rise (a fill) adds
    /// nothing; a drop over 1 L a frame (a reset, a new car) isn't a burn. A new set is iRacing's count going up, or the
    /// last ticked tyre clearing in the box (12-15, the Glen: the count stayed at 1 through a 4-tyre stop, each tyre's
    /// tick cleared as it was done, and 17 L later Soma asked for 4 more).</summary>
    private void TrackSetAge(Session session)
    {
        bool newSet = _sets.Update(session);
        if (newSet || !_setsSeen || session.Events.OfType<SessionChanged>().Any())
        {
            SetAgeL = 0;
            _setsSeen = true;
            _lastFuelL = session.FuelLevelL; // a new set starts at nothing, this frame included
            return;
        }
        double burn = _lastFuelL - session.FuelLevelL;
        if (_lastFuelL >= 0 && burn is > 0 and < 1 && session.State == SessionState.Racing && !session.CautionOut) // green only
        {
            SetAgeL += burn;
        }
        _lastFuelL = session.FuelLevelL;
    }

    /// <summary>His strategy (the briefing's): aggressive splits what's left evenly over the stops left. Full, then even is
    /// the default (his, 12-27).</summary>
    public Strategy Strategy { get; set; } = Strategy.FullThenEvenSpare;

    /// <summary>Full, then even: minutes of fuel over the even split at a stop that isn't the last (his, 12-27: "10 min of
    /// spare fuel is prob a nice round number to start out with while covering weather concerns"); set on the page.</summary>
    public const double DefaultSpareMinutes = 10;

    public double SpareMinutes { get; set; } = DefaultSpareMinutes;

    /// <summary>The stop here from races.db; null = not known, silent.</summary>
    public StopPrior? Prior { get; set; }

    /// <summary>Past pit entry by this much before deciding he stayed out (pit road can flip a frame late).</summary>
    public const double PastEntryM = 30;

    private bool _missed;
    private bool _done;
    private double _lastDist = -1;

    public BoxAheadFact? Update(Session session, FuelWatch fuel, PaceWindow window)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(fuel);
        ArgumentNullException.ThrowIfNull(window);
        TrackSetAge(session);
        if (!(session.IsRace || session.SessionType.IsPractice()) || session.PlayerOnPitRoad || session.Events.OfType<SessionChanged>().Any())
        {
            _missed = _done = false; // a stop (or a new session) starts it over
            _lastDist = -1;
            return null;
        }
        if (session.PlayerCar is not { IsPastLapOne: true } me || session.CautionOut || session.Flags.HasFlag(SessionFlags.Checkered)
            || session.LeaderFinished)
        {
            return null;
        }
        // He stayed out: on the track, his own pit-road flag off too, not on the pit-entry road (his, 12-13: "better check
        // I'm actually not in pit road" before "too late").
        bool decide = PassedDecision(session, me) && me is { OnPitRoad: false, TrackSurface: TrackSurface.OnTrack };
        if (_done || (!decide && !_missed))
        {
            return null;
        }
        if (!session.IsRace)
        {
            return decide ? ForPracticeFuel(session, me, fuel) : null;
        }
        // The leader first (an earlier stop to stay ahead); else, just past pit entry, the fuel (his, 12-14).
        BoxAheadFact? ahead = Due(session, me, fuel) is { } due && ClassLeader(session, me) is { } leader
            ? AheadOfLeader(session, me, fuel, window, (due.StopS, due.LapsOfFuel, due.Service, leader, decide))
            : null;
        return ahead ?? (decide ? ForFuel(session, me, fuel) : null);
    }

    /// <summary>Ovals: the fuel must also last a lap more (his, 12-18: "for ovals we need > 1 lap because the pits close on
    /// that first caution lap"); 1.1, the old reserve, is Claude's default; set on the page.</summary>
    public const double DefaultOvalMarginLaps = 1.1;

    public double OvalMarginLaps { get; set; } = DefaultOvalMarginLaps;

    /// <summary>Road courses: reach the pit box with this much left (his, 12-19, the Ricard pit test: he reached the box with
    /// 0.43 L, and the engine starts to stutter at about 0.3 to 0.4 L). 1 L is Claude's default; set on the page.</summary>
    public const double DefaultRoadMarginL = 1.0;

    public double RoadMarginL { get; set; } = DefaultRoadMarginL;

    /// <summary>The margin past the box after next, in laps: ovals a set number of laps, road courses litres at this burn.</summary>
    public static double MarginLaps(bool oval, double ovalLaps, double roadL, double litresPerLap)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(litresPerLap);
        return oval ? Math.Max(0, ovalLaps) : Math.Max(0, roadL) / litresPerLap;
    }

    /// <summary>Box this lap for fuel (his, 12-14, after the Glen AI race: nothing told him and he nearly ran dry), with
    /// the service; every lap until he stops. Needs no stop cost, and he can be leading.</summary>
    private BoxAheadFact? ForFuel(Session session, Car me, FuelWatch fuel)
    {
        if (fuel.Now(session) is not { } plan || fuel.LitresPerLap is not { } perLap || perLap <= 0)
        {
            return null;
        }
        double here = Math.Clamp(me.LapDist, 0, 1);
        double margin = MarginLaps(session.Info?.Weekend.IsOval == true, OvalMarginLaps, RoadMarginL, perLap);
        double boxAfterNext = BoxAfterNextLaps(here, session.PitEntryPct, session.Info?.PitStallPct ?? -1) + margin;
        return MustBoxForFuel(session.FuelLevelL / perLap, plan.LapsLeft - here, boxAfterNext) && ServiceFor(session, me, fuel) is { } service
            ? new BoxAheadFact(BoxAheadCall.Fuel) { Service = service }
            : null;
    }

    /// <summary>Practice and test drives (his, 01-02, after "No box this lap call?" in the Motegi test drive 12-28): the race's
    /// rule, the fuel short of the box the time after next, with the session's clock for the finish (a test drive's is a week,
    /// so in effect none); "Box this lap or you run out next lap" (his wording, 12-19), no service (his, 01-02: he sets the fill
    /// for the run he wants).</summary>
    private BoxAheadFact? ForPracticeFuel(Session session, Car me, FuelWatch fuel)
    {
        if (fuel.LitresPerLap is not { } perLap || perLap <= 0)
        {
            return null;
        }
        double here = Math.Clamp(me.LapDist, 0, 1);
        double? lapS = FuelWatch.LastLapS(session, me);
        double toEnd = session.SessionTimeRemain > 0 && lapS is > 0 ? (session.SessionTimeRemain / lapS.Value) + 1 - here : double.PositiveInfinity;
        double margin = MarginLaps(session.Info?.Weekend.IsOval == true, OvalMarginLaps, RoadMarginL, perLap);
        double boxAfterNext = BoxAfterNextLaps(here, session.PitEntryPct, session.Info?.PitStallPct ?? -1) + margin;
        return MustBoxForFuel(session.FuelLevelL / perLap, toEnd, boxAfterNext) ? new BoxAheadFact(BoxAheadCall.PracticeFuel) : null;
    }

    /// <summary>By distance (his, 12-18: "we need to know if we're going to make it to the pit box, or the finish line with
    /// the current fuel load and rate"): short of the finish, and the fuel won't reach his pit box the time after next
    /// (road: with <see cref="RoadMarginL"/> left, 12-19; ovals with their margin). All in laps of distance from where he is.</summary>
    public static bool MustBoxForFuel(double fuelLaps, double toFinishLaps, double toBoxAfterNextLaps) =>
        fuelLaps < toFinishLaps && fuelLaps < toBoxAfterNextLaps;

    /// <summary>Laps of distance from <paramref name="here"/> to his pit box the time after next: to the next pit entry
    /// (the line until it's known), on to the stall (the entry when the stall isn't known), and a lap more.</summary>
    public static double BoxAfterNextLaps(double here, double? entryPct, double stallPct)
    {
        double entry = entryPct ?? 0;
        double toEntry = (((entry - here) % 1) + 1) % 1;
        double entryToStall = stallPct >= 0 ? (((stallPct - entry) % 1) + 1) % 1 : 0;
        return toEntry + entryToStall + 1;
    }

    /// <summary>Boxing at the next pit entry against running this fuel out first (his, 12-20); null until the burn, the laps
    /// left and the tank are known.</summary>
    public BoxNow? Now(Session session, FuelWatch fuel)
    {
        ArgumentNullException.ThrowIfNull(fuel);
        return Counts(session, fuel.LitresPerLap) is { } c ? Compare(c.BoxLaps, c.FuelLaps, c.TankLaps, c.LapsLeft) : null;
    }

    /// <summary>The whole laps the box call and the fuel window (<see cref="FuelWindowWatch"/>) weigh, all from the start of
    /// the lap he's on: to the next stop he can make, the fuel in the car and a full tank each reaching the box with the
    /// margin at <paramref name="litresPerLap"/>, and his laps left with <paramref name="extraLaps"/> more (the window's
    /// worst case: the leader's extra lap). Null until the burn, the laps left and the tank are known.</summary>
    public StintCounts? Counts(Session session, double? litresPerLap, int extraLaps = 0)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegative(extraLaps);
        if (litresPerLap is not { } perLap || perLap <= 0 || session.HisLapsLeft is not { } hisLapsLeft
            || session.PlayerCar is not { } me || session.FuelLevelL < 0 || session.Info is not { FuelMaxL: > 0 } info)
        {
            return null;
        }
        // Before the start (the plan on the grid) he hasn't begun a lap: counted from the line, as the plan is.
        bool beforeStart = session.State is SessionState.GetInCar or SessionState.Warmup or SessionState.ParadeLaps;
        double here = beforeStart ? 0 : Math.Clamp(me.LapDist, 0, 1);
        double marginL = MarginLaps(info.Weekend.IsOval, OvalMarginLaps, RoadMarginL, perLap) * perLap;
        int tankLaps = GridPlan.StintLaps(info.FuelMaxL, perLap, marginL);
        int fuelLaps = GridPlan.StintLaps(session.FuelLevelL + (here * perLap), perLap, marginL);
        int boxLaps = session.PitEntryPct is { } entry && entry > 0.5 && here > entry ? 2 : 1; // past this lap's entry: the next lap's
        return new StintCounts(boxLaps, fuelLaps, tankLaps, hisLapsLeft + extraLaps);
    }

    /// <summary>The stops from a first one after <paramref name="boxLaps"/> laps against a first one when the fuel runs out
    /// (<paramref name="fuelLaps"/>), each then a full tank, over the laps left. All from the start of the lap he's on.</summary>
    public static BoxNow Compare(int boxLaps, int fuelLaps, int tankLaps, int lapsLeft)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tankLaps);
        int Stops(int first) => first >= lapsLeft ? 0 : (lapsLeft - first + tankLaps - 1) / tankLaps;
        return new BoxNow(Stops(Math.Min(boxLaps, fuelLaps)) > Stops(fuelLaps), fuelLaps >= lapsLeft ? null : fuelLaps);
    }

    /// <summary>Laps from where he is in the lap, from laps counted from its start.</summary>
    private static double FromHere(double laps, Car me) => laps - Math.Clamp(me.LapDist, 0, 1);

    /// <summary>The stop due (its cost, his laps of fuel, its service), his class leader, and whether he's just past the
    /// decision point.</summary>
    private BoxAheadFact? AheadOfLeader(Session session, Car me, FuelWatch fuel, PaceWindow window,
        (double StopS, double LapsOfFuel, PitPlan Service, Car Leader, bool Decide) at)
    {
        (double stopS, double lapsOfFuel, PitPlan service, Car leader, bool decide) = at;
        if (Now(session, fuel) is { AddsAStop: true })
        {
            _missed = _done = false; // not a window he'd use: nothing to be too late for
            return null;
        }
        var due = (StopS: stopS, LapsOfFuel: lapsOfFuel, Service: service);
        bool by = leader.RaceDistance - me.RaceDistance >= 1;
        if (by || !decide)
        {
            return by ? WithService(Step(true, null, due.LapsOfFuel), due.Service) : null; // the leader by: at once, wherever he is
        }
        if (BehindOnRoadS(session, me, leader) is not { } behind)
        {
            return null;
        }
        double? gain = window.TypicalVersus(me, leader, session.SessionNum);
        return WithService(Step(false, BoxesLeft(behind, due.StopS, MarginS, gain), due.LapsOfFuel, CatchesThisLap(behind, gain)), due.Service);
    }

    /// <summary>A "box this lap" says the service to set (his, 12-13: "4 tyres, and the fuel to add").</summary>
    private static BoxAheadFact? WithService(BoxAheadFact? fact, PitPlan service) =>
        fact is { IsBoxThisLap: true } ? fact with { Service = service } : fact;

    /// <summary>Just past pit entry: the leader reaches him before the next one at this rate.</summary>
    public static bool CatchesThisLap(double behindOnRoadS, double? leaderGainS) =>
        leaderGainS is > 0 and { } gain && behindOnRoadS <= gain;

    /// <summary>He just went past the decision point, on track: pit entry (learned) and <see cref="PastEntryM"/>, else the line.</summary>
    private bool PassedDecision(Session session, Car me)
    {
        double last = _lastDist, now = me.LapDist;
        _lastDist = now;
        if (session.PitEntryPct is not { } entry || session.TrackLengthM <= 0)
        {
            return me.NewLapDetected;
        }
        return BoxReminder.Crossed(last, now, (entry + (PastEntryM / session.TrackLengthM)) % 1);
    }

    /// <summary>With a stop due: the leader by (a lap up on him), else, just past pit entry, the pit entries he has left
    /// to come out ahead of the leader (0 = none, null = not closing), the laps his fuel lasts, and whether the leader
    /// catches him before the next pit entry.</summary>
    public BoxAheadFact? Step(bool leaderBy, int? laps, double lapsOfFuel, bool catchesThisLap = false)
    {
        if (leaderBy)
        {
            bool say = _missed; // by sooner than the pace said: once, after a "too late"; then quiet until he's stopped
            _done = say;
            _missed = false;
            return say ? new BoxAheadFact(BoxAheadCall.LeaderBy) : null;
        }
        if (laps is 0 && catchesThisLap)
        {
            _done = true; // box as the leader comes by (his, 12-13), not after: in the pits, not in their way
            _missed = false;
            return new BoxAheadFact(BoxAheadCall.Catching);
        }
        if (laps is 0)
        {
            bool first = !_missed;
            _missed = true;
            return first ? new BoxAheadFact(BoxAheadCall.Missed) : null;
        }
        _missed = false;
        // Fuel that runs out first brings him in anyway: the fuel call's.
        return laps is { } n && n <= WithinLaps && n <= lapsOfFuel ? new BoxAheadFact(BoxAheadCall.Within, n) : null;
    }

    /// <summary>The stop he'll make (seconds) and the laps his fuel lasts; null when no stop is due or it isn't known.</summary>
    /// <summary>The service: the litres to the end with the reserve (the fuel and laps both from the start of this lap,
    /// 12-18), up to the tank's space at pit entry (this lap's
    /// burn to it off the fuel now), whole litres up; tyres when the set would pass 1.5 tanks before the next stop (his,
    /// 12-14): its age at pit entry + the next stint, all the fuel in the car after the stop.</summary>
    private (double StopS, double LapsOfFuel, PitPlan Service)? Due(Session session, Car me, FuelWatch fuel)
    {
        if (Prior is not { LitresPerS: > 0 } prior || fuel.Now(session) is not { } plan || plan.LapsOfFuel >= plan.LapsLeft
            || ServiceFor(session, me, fuel) is not { } service)
        {
            return null;
        }
        PitRule rule = session.Info?.Weekend.PitRule ?? PitRule.FuelThenTyres;
        return (StopSeconds(prior, service.Litres, service.Tyres ? TyresFor(rule) : 0, rule), FromHere(plan.LapsOfFuel, me), service);
    }

    /// <summary>The stop's service, without its cost (12-14: the fuel call needs no stop measured). Null with no stop due.</summary>
    public PitPlan? ServiceFor(Session session, Car me, FuelWatch fuel)
    {
        if (fuel.LitresPerLap is not { } perLap || fuel.Now(session) is not { } plan || plan.LapsOfFuel >= plan.LapsLeft)
        {
            return null;
        }
        double toEntry = session.PitEntryPct is { } entry ? (((entry - me.LapDist) % 1) + 1) % 1 : 1 - Math.Max(0, me.LapDist);
        double atEntryL = Math.Max(0, session.FuelLevelL - (toEntry * perLap));
        // The laps after the stop: only the part every stop costs comes off (not the fill or the tyres), the safe side (12-20).
        int lapsLeft = Prior is { FixedS: > 0 } prior ? session.HisLapsLeftAfterStop(prior.FixedS) ?? plan.LapsLeft : plan.LapsLeft;
        double needed = FuelWatch.FillLitres(plan with { LapsLeft = lapsLeft }, perLap, fuel.ReserveLaps(session, lapsLeft, Prior?.FixedS ?? 0));
        double spareL = Strategy == Strategy.FullThenEvenSpare ? fuel.LitresFor(SpareMinutes) : 0;
        double litres = StopLitres(needed, atEntryL, session.Info?.FuelMaxL ?? 0, Strategy, spareL);
        double ageAtEntryL = SetAgeL + (session.FuelLevelL - atEntryL);
        PitRule rule = session.Info?.Weekend.PitRule ?? PitRule.FuelThenTyres;
        double fillS = Prior is { LitresPerS: > 0 } rate ? litres / rate.LitresPerS : 0;
        // Ovals: tyres by green running (his, 12-13), the caution call's even share (12-28); without a set limit, fuel only.
        var road = (atEntryL + litres, Math.Max(0, lapsLeft - Math.Max(0, me.LapDist) - toEntry), perLap);
        bool tyres = session.Info?.Weekend.IsOval == true
            ? OvalTyres is { Take: true }
            : PricedTyres(session, ageAtEntryL, road, litres) ?? (Free(rule, fillS, TyresFor(rule)) || RoadTyres(session, ageAtEntryL, road, TyresFor(rule)));
        return new PitPlan(tyres, litres);
    }

    /// <summary>A costed plan's tyres at this stop (12-29, his: "rework the optimal strat"): the cheapest combination from here, as
    /// the briefing's costed lines choose (<see cref="CostedTyres"/>). The next stint the whole laps this stop's tank covers to the
    /// box with the margin, the rest in even stints of a tank at most; each stop's tyres what they add to it under the race's
    /// rule; the set's life a hard limit. Null: not a costed plan, or past <see cref="CostedTyres.MaxStops"/>.</summary>
    private bool? PricedTyres(Session session, double ageL, (double TankAfterL, double LapsToFlag, double PerLap) fuel, double litres)
    {
        if (CostedTyreSPerLap is not { } falloff || fuel.PerLap <= 0)
        {
            return null;
        }
        int toFlag = (int)Math.Round(fuel.LapsToFlag);
        int next = Math.Min(GridPlan.StintLaps(fuel.TankAfterL, fuel.PerLap, RoadMarginL), toFlag);
        List<int> later = EvenStints(toFlag - next, GridPlan.StintLaps(session.Info?.FuelMaxL ?? 0, fuel.PerLap, RoadMarginL));
        if (later.Count >= CostedTyres.MaxStops)
        {
            return null;
        }
        PitRule rule = session.Info?.Weekend.PitRule ?? PitRule.FuelThenTyres;
        List<TyreStop> stops = [new TyreStop(TyresAdd(litres, rule), next), .. later.Select(n => new TyreStop(TyresAdd(n * fuel.PerLap, rule), n))];
        var choice = new TyreChoice((int)Math.Round(ageL / fuel.PerLap), ageL, stops, falloff)
        {
            PerLap = fuel.PerLap,
            LifeL = (session.Info?.FullTankL ?? 0) * TyreLifePercent / 100,
        };
        return CostedTyres.Cheapest(choice) is [var here, ..] ? here : null;
    }

    /// <summary><paramref name="laps"/> in the fewest stints of <paramref name="tankLaps"/> at most, as even as whole laps go.</summary>
    private static List<int> EvenStints(int laps, int tankLaps)
    {
        if (laps <= 0 || tankLaps <= 0)
        {
            return [];
        }
        int count = Math.Min(CostedTyres.MaxStops, (laps + tankLaps - 1) / tankLaps);
        return [.. Enumerable.Range(0, count).Select(i => (laps / count) + (i < laps % count ? 1 : 0))];
    }

    /// <summary>What tyres add to a stop of <paramref name="litres"/>: all of their time one after the other, under
    /// <see cref="PitRule.Together"/> only what outlasts the fill.</summary>
    private double TyresAdd(double litres, PitRule rule)
    {
        StopPrior prior = Prior ?? new StopPrior(0, 0);
        double tyresS = TyresFor(rule);
        return prior.LitresPerS > 0
            ? StopSeconds(prior, litres, tyresS, rule) - StopSeconds(prior, litres, 0, rule)
            : tyresS;
    }

    /// <summary>A road course's tyres by the set's life: this stop's tank against the set's age, or, at the stop before the last
    /// (the rest fits in one more tank), the tyres a last stint no longer than this one would have (12-28, <see cref="TyresBeforeShortLast"/>).
    /// <paramref name="fuel"/>: the tank after this stop, the green laps from pit entry to the flag, and his burn. The next stint
    /// is the whole laps the tank covers to the box with the margin, as the briefing's; all in green laps × burn (12-28).</summary>
    private bool RoadTyres(Session session, double ageL, (double TankAfterL, double LapsToFlag, double PerLap) fuel, double tyresS)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (fuel.PerLap <= 0)
        {
            return false;
        }
        double tankL = session.Info?.FullTankL ?? 0;
        int next = Math.Min(GridPlan.StintLaps(fuel.TankAfterL, fuel.PerLap, RoadMarginL), (int)Math.Round(fuel.LapsToFlag));
        int last = (int)Math.Round(fuel.LapsToFlag) - next;
        if (Tyres(ageL, next * fuel.PerLap, tankL, TyreLifePercent, tyresS))
        {
            return true;
        }
        bool beforeLast = last > 0 && GridPlan.StintLaps(session.Info?.FuelMaxL ?? 0, fuel.PerLap, RoadMarginL) >= last; // one stop more does it
        return beforeLast && TyresBeforeShortLast(ageL, fuel.LapsToFlag * fuel.PerLap, last <= next, tankL, TyreLifePercent, tyresS);
    }

    /// <summary>What the box call sets at a stop: <paramref name="neededL"/> (the litres to the flag with the reserve, less what he
    /// arrives with) split by the strategy (<see cref="Fill"/>), up to the space in the tank, in whole litres. The briefing's
    /// strategies and the grid plan fill so too (12-29, his: "the briefing's fill should match what is actually performed in race
    /// if all goes to plan"). Unknown tank: what's needed.</summary>
    public static double StopLitres(double neededL, double arriveL, double tankL, Strategy strategy, double spareL)
    {
        if (!(neededL > 0))
        {
            return 0;
        }
        double fill = Fill(neededL, arriveL, tankL, strategy, spareL);
        return Math.Ceiling(tankL > 0 ? Math.Min(fill, Math.Max(0, tankL - arriveL)) : fill);
    }

    /// <summary>This stop's fill: what's needed to the end, or under the aggressive strategies an equal share of it over
    /// the stops still needed (each at most a tank). Aggressive two only starts full, so its stops are aggressive's, plus
    /// <paramref name="spareL"/> (up to a tank) when another stop is still to come (his, 12-27). The stops are counted on what the
    /// tank must hold, the <paramref name="arriveL"/> he arrives with too (12-29, Motegi: 84.3 L needed on 1.9 L fits a tank but not
    /// the 82.9 L of space, so it counted one stop, filled to the brim and left a splash of a lap).</summary>
    public static double Fill(double neededL, double arriveL, double tankL, Strategy strategy, double spareL = 0)
    {
        if (strategy is not (Strategy.Aggressive or Strategy.AggressiveTwo or Strategy.FullThenEvenSpare) || tankL <= 0 || neededL <= 0)
        {
            return neededL;
        }
        double stops = Math.Ceiling((neededL + Math.Max(0, arriveL)) / tankL), even = neededL / stops;
        return strategy == Strategy.FullThenEvenSpare && stops > 1 && spareL > 0 ? Math.Min(tankL, even + spareL) : even;
    }

    /// <summary>A stop's cost: the fixed part, then the fill and the tyres, one after the other or, under <see cref="PitRule.Together"/>,
    /// the longer of the two (12-15, his: "at the same time = the longer of the two, not the sum").</summary>
    public static double StopSeconds(StopPrior prior, double litres, double tyresS, PitRule rule = PitRule.FuelThenTyres)
    {
        ArgumentNullException.ThrowIfNull(prior);
        if (prior.LitresPerS <= 0)
        {
            return double.NaN;
        }
        double fillS = Math.Max(0, litres) / prior.LitresPerS, tyres = Math.Max(0, tyresS);
        return prior.FixedS + (rule == PitRule.Together ? Math.Max(fillS, tyres) : fillS + tyres);
    }

    /// <summary>His class leader (places are in class, 12-13), on track; null when he leads.</summary>
    private static Car? ClassLeader(Session session, Car me) =>
        session.Positions.TryGetValue(1, out int idx) && idx != me.Idx && session.Cars.TryGetValue(idx, out Car? leader)
            && !leader.OnPitRoad && leader.LapDist >= 0
            ? leader
            : null;

    /// <summary>The leader's time to reach him on the road (iRacing's estimated clock, as the lapping call); null unknown.</summary>
    private static double? BehindOnRoadS(Session session, Car me, Car leader)
    {
        double estLap = session.Info?.EstLapTimeS ?? 0;
        return me.EstTimeS is { } mine && leader.EstTimeS is { } theirs && estLap > 0
            ? (((mine - theirs) % estLap) + estLap) % estLap
            : null;
    }

    /// <summary>Pit entries left, just past one, before a stop puts him behind the leader on the road: the next is k laps
    /// on, with the cushion down by k × the leader's gain; it counts while some cushion is left. Null = not closing.</summary>
    public static int? BoxesLeft(double behindOnRoadS, double stopS, double marginS, double? leaderGainS)
    {
        if (!double.IsFinite(stopS) || !double.IsFinite(behindOnRoadS))
        {
            return null;
        }
        double cushion = behindOnRoadS - stopS - marginS;
        if (cushion <= 0)
        {
            return 0;
        }
        return leaderGainS is > 0 and { } gain ? (int)Math.Ceiling(cushion / gain) - 1 : null;
    }
}
