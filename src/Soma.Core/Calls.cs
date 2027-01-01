namespace Soma;

/// <summary>What Soma says, grouped for the settings page. One kind per fact type.</summary>
internal enum FactKind
{
    CaughtCall,
    SlowestAhead,
    GapAhead,
    RaceMilestone,
    Flags,
    SessionChanged,
    PaceCar,
    PaceCarAt,
    GetReady,
    SessionTiming,
    Incidents,
    PositionGained,
    Tyres,
    PitStop,
    PitBox,
    PitService,
    Fuel,
    CautionStrategy,
    PitLeave,
    LappedComing,
    FasterApproaching,
    LappedAhead,
    GridAlarm,
    HotLapBehind,
    PitExit,
    PitOut,
    AroundHim,
    CarPits,
    CarPenalty,
    Penalty,
    SessionBest,
    PersonalBest,
    QualifyingResult,
    SpotIntro,
    TurnIntro,
    MinSpeed,
    FastestBehind,
    FamiliarDrivers,
    PracticeProgress,
    StrengthOfField,
    IRatingLine,
    SomaReady,
    Connected,
    WentOff,
    Rejoin,
    BoxAhead,
    BoxReminder,
    Rain,
    FuelWindow,
    ColdTyres,
    QualiExit,
    QualiSafe,
    RacePlan,
    FuelRate,
    /// <summary>The answer to a request he asked on the key (12-30).</summary>
    Answer,
    /// <summary>"Say again": his words asked for no request (12-30).</summary>
    SayAgain,
}

/// <summary>When a fact is said (Chris, 12-08). Spot1/Spot2: points on the lap, set per track
/// (0 = the line); lap facts wait there. OnChange: as soon as it happens. WhenAsked: an answer, as soon as Soma has heard
/// him (12-30).</summary>
internal enum Moment
{
    Spot1,
    Spot2,
    OnChange,
    Joining,
    RaceStart,
    /// <summary>An answer to his question, said as soon as it's heard (his, 12-30: "immediate responses as soon as it gets
    /// it"); its other place is the next call window (<see cref="Straight"/>).</summary>
    WhenAsked,
    /// <summary>His first crossing under a caution (12-09).</summary>
    CautionFirstLine,
    /// <summary>His first crossing after a lap with the pits open, in a caution (12-09).</summary>
    CautionAfterPits,
    /// <summary>The next call window that fits, when he isn't racing anyone (12-10, <see cref="WindowQueue"/>).</summary>
    Straight,
}

/// <summary>A track's two spots, as fractions of the lap (0 = the line, 0.5 = halfway).</summary>
internal sealed record TrackSpots(double Spot1 = 0.0, double Spot2 = 0.5)
{
    public TrackSpots Checked() => new(Clamp(Spot1), Clamp(Spot2));

    private static double Clamp(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 0.999) : 0;
}

/// <summary>
/// Holds facts until their moment. Change facts (flags, session) go out at once if OnChange is
/// ticked. Lap facts (worked out at the player's line crossing) wait for their spot and go out when
/// the player passes it; a new lap's facts replace any still waiting. Spot 1 at the line (the
/// default) says them on the crossing frame, as before the scheduler.
/// One call per spot, by priority (Chris, 12-09): spot 1 takes the highest fact ticked for it;
/// spot 2 the highest left, a fact bumped from spot 1 or one ticked for spot 2; the rest are
/// dropped for the lap. A fact is said once a lap.
/// </summary>
internal sealed class CallScheduler
{
    /// <summary>Rule 3: facts waiting per spot. One call per spot (Chris, 12-09).</summary>
    public const int MaxPendingPerSpot = 1;

    /// <summary>The car-ahead calls (Chris, 12-09): one a lap, the first that applies and is
    /// ticked, in this order. They share one place in the priority, under CaughtCall.</summary>
    public static readonly IReadOnlyList<FactKind> CarAheadGroup = [FactKind.CaughtCall, FactKind.SlowestAhead, FactKind.GapAhead];

    /// <summary>Lap call slots, most important first. Race milestones aren't lap calls: always said at
    /// the line, whatever the spots (Chris, 12-09).</summary>
    public static readonly IReadOnlyList<FactKind> DefaultLapPriority = [FactKind.CaughtCall, FactKind.FastestBehind];

    public static bool IsLapKind(FactKind kind) => kind is FactKind.FastestBehind || CarAheadGroup.Contains(kind);

    /// <summary>The priority slot a lap kind sits in: the car-ahead calls share CaughtCall's.</summary>
    public static FactKind SlotOf(FactKind kind) => CarAheadGroup.Contains(kind) ? FactKind.CaughtCall : kind;

    /// <summary>Rule 3: facts held for a caution moment.</summary>
    public const int MaxHeldPerCautionMoment = 4;

    private readonly List<EventFact> _cautionFirst = [];
    private readonly List<EventFact> _cautionAfter = [];
    private readonly List<EventFact> _spot1 = [];
    private readonly List<EventFact> _spot2 = [];
    /// <summary>Capped by <see cref="MaxHeldPerCautionMoment"/>, as the caution holds.</summary>
    private readonly List<EventFact> _nextSpot = [];
    private double? _prevLapDist;

    /// <summary>The calls waiting for a spot or a caution moment, to render ahead.</summary>
    public IEnumerable<EventFact> Waiting => [.. _spot1, .. _spot2, .. _nextSpot, .. _cautionFirst, .. _cautionAfter];

    public static FactKind KindOf(EventFact fact) => fact switch
    {
        CaughtFact => FactKind.CaughtCall,
        SlowestAheadFact => FactKind.SlowestAhead,
        MilestoneFact => FactKind.RaceMilestone,
        GapFact => FactKind.GapAhead,
        FlagsChangedFact or YellowClearedFact => FactKind.Flags,
        SessionChangedFact => FactKind.SessionChanged,
        PaceCarFact => FactKind.PaceCar,
        PaceCarAtFact => FactKind.PaceCarAt,
        GetReadyFact => FactKind.GetReady,
        GridUpFact or GriddingClosedFact or TimeLeftFact => FactKind.SessionTiming,
        IncidentFact or IncidentRateBackFact or IncidentAllowanceFact => FactKind.Incidents,
        ColdTyresFact => FactKind.ColdTyres,
        PassFact => FactKind.PositionGained,
        TyreFact => FactKind.Tyres,
        PitFact => FactKind.PitStop,
        PitBoxFact => FactKind.PitBox,
        PitServiceFact => FactKind.PitService,
        PenaltyFact => FactKind.Penalty,
        StrategyFact => FactKind.CautionStrategy,
        FuelFact { Caution: true } => FactKind.CautionStrategy,
        TyreStintFact => FactKind.CautionStrategy,
        FuelFact => FactKind.Fuel,
        LeaveFact or LetByFact => FactKind.PitLeave,
        QualiExitFact => FactKind.QualiExit,
        QualiSafeFact => FactKind.QualiSafe,
        RacePlanFact => FactKind.RacePlan,
        BlueFact or LappedFact => FactKind.LappedComing,
        ApproachFact => FactKind.FasterApproaching,
        LappedAheadFact => FactKind.LappedAhead,
        GridAlarmFact => FactKind.GridAlarm,
        HotLapFact => FactKind.HotLapBehind,
        BestLapFact { SessionBest: true } => FactKind.SessionBest,
        BestLapFact => FactKind.PersonalBest,
        QualifyingFact => FactKind.QualifyingResult,
        SpotFact => FactKind.SpotIntro,
        TurnFact => FactKind.TurnIntro,
        MinSpeedFact => FactKind.MinSpeed,
        FuelRateFact => FactKind.FuelRate,
        BehindFact or PullingAwayFact => FactKind.FastestBehind,
        FamiliarDriversFact => FactKind.FamiliarDrivers,
        PracticeProgressFact => FactKind.PracticeProgress,
        StrengthOfFieldFact => FactKind.StrengthOfField,
        IRatingLineFact => FactKind.IRatingLine,
        WentOffFact or OffGainFact or TowedFact => FactKind.WentOff,
        RejoinFact => FactKind.Rejoin,
        PitExitFact => FactKind.PitExit,
        PitOutFact or PitClearFact => FactKind.PitOut,
        AroundFact => FactKind.AroundHim,
        CarPitsFact => FactKind.CarPits,
        CarPenaltyFact => FactKind.CarPenalty,
        BoxAheadFact => FactKind.BoxAhead,
        BoxReminderFact => FactKind.BoxReminder,
        RainFact => FactKind.Rain,
        FuelWindowFact or SpareFact => FactKind.FuelWindow,
        AnswerFact { Request: null } => FactKind.SayAgain,
        AnswerFact => FactKind.Answer,
        _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, "fact with no settings row"),
    };

    /// <summary>Said once per event, on joining.</summary>
    public static bool IsJoinFact(EventFact fact) => fact is FamiliarDriversFact or StrengthOfFieldFact or IRatingLineFact;

    /// <summary>The moment that says a fact as soon as it comes: joining for the join facts, when asked for an answer, else on change.</summary>
    public static Moment SaidAt(EventFact fact) => fact switch
    {
        _ when IsJoinFact(fact) => Moment.Joining,
        AnswerFact => Moment.WhenAsked,
        _ => Moment.OnChange,
    };

    public static bool IsLapFact(EventFact fact) => fact is CaughtFact or SlowestAheadFact or GapFact or BehindFact or PullingAwayFact;

    /// <summary>A count of a car coming up behind him: a faster class, his class lapping him, a hot lap on his out lap. Time-critical
    /// like the spotter's: said before any engineer line waiting, and over one playing (A3, 12-30, his, Motegi 12-29: "Lapping cars
    /// got delayed until after the radio call").</summary>
    public static bool IsCarComing(EventFact fact) => fact is ApproachFact or BlueFact or HotLapFact;

    /// <summary>One frame: this frame's new facts in, the facts to say now out.
    /// <paramref name="playerLapDist"/> null = no player car (garage, replay gap): spots wait.</summary>
    public List<EventFact> Due(
        IReadOnlyList<EventFact> newFacts, double? playerLapDist,
        Func<FactKind, IReadOnlyCollection<Moment>> momentsOf, TrackSpots spots,
        IReadOnlyList<FactKind>? lapPriority = null)
    {
        ArgumentNullException.ThrowIfNull(newFacts);
        ArgumentNullException.ThrowIfNull(momentsOf);
        ArgumentNullException.ThrowIfNull(spots);
        // iRacing's "no distance" is -1; a hair below zero at the line (12-08) is the line.
        double? lapDist = playerLapDist is { } raw && raw > -0.5 ? Math.Max(raw, 0) : null;
        var due = new List<EventFact>();
        // Order matters at the line: facts waiting from the last lap go out first if this move
        // passed their spot (a spot just before the line); this lap's new facts only count the
        // part of the move after the line, so a spot at the line says them on this frame.
        Release(_spot1, spots.Spot1, lapDist, due);
        Release(_spot2, spots.Spot2, lapDist, due);
        if (newFacts.Any(IsLapFact))
        {
            _spot1.Clear(); // not said by the next crossing (a tow, a reset): stale
            _spot2.Clear();
        }
        ReleaseAtNextSpot(spots, lapDist, due);
        foreach (EventFact fact in newFacts.Where(fact => !IsLapFact(fact)))
        {
            IReadOnlyCollection<Moment> moments = momentsOf(KindOf(fact));
            if (fact.AtNextSpot)
            {
                if (moments.Count > 0)
                {
                    _nextSpot.Remove(fact); // once a spot, not once a pit exit since the last (12-20, the Glen: three times in a row)
                    Hold(_nextSpot, fact);
                }
            }
            else if (moments.Contains(SaidAt(fact)))
            {
                due.Add(fact);
            }
            else if (moments.Contains(Moment.CautionFirstLine))
            {
                Hold(_cautionFirst, fact);
            }
            else if (moments.Contains(Moment.CautionAfterPits))
            {
                Hold(_cautionAfter, fact);
            }
        }
        AssignSpots(newFacts.Where(IsLapFact).ToList(), momentsOf, lapPriority ?? DefaultLapPriority);
        ReleaseSinceLine(_spot1, spots.Spot1, lapDist, due);
        ReleaseSinceLine(_spot2, spots.Spot2, lapDist, due);
        if (lapDist is not null)
        {
            _prevLapDist = lapDist;
        }
        return due;
    }

    /// <summary>Facts held for a caution moment, said when it comes (12-09); dropped when the
    /// caution ends first. <paramref name="cautionOut"/>: a caution is out this frame.</summary>
    public List<EventFact> AtCaution(CautionMoment? moment, bool cautionOut)
    {
        var due = new List<EventFact>();
        if (!cautionOut)
        {
            _cautionFirst.Clear();
            _cautionAfter.Clear();
            return due;
        }
        List<EventFact>? held = moment switch
        {
            CautionMoment.FirstLine => _cautionFirst,
            CautionMoment.AfterPits => _cautionAfter,
            _ => null,
        };
        if (held is not null)
        {
            due.AddRange(held);
            held.Clear();
        }
        return due;
    }

    /// <summary>Facts held for the next spot (<see cref="EventFact.AtNextSpot"/>) go out as he passes either spot; they
    /// take no lap call's slot. Held on the frame they arrive, so the spot is one still to come.</summary>
    private void ReleaseAtNextSpot(TrackSpots spots, double? lapDist, List<EventFact> due)
    {
        if (_nextSpot.Count == 0 || lapDist is not { } now || _prevLapDist is not { } prev)
        {
            return;
        }
        if (Passed(prev, now, spots.Spot1) || Passed(prev, now, spots.Spot2))
        {
            due.AddRange(_nextSpot);
            _nextSpot.Clear();
        }
    }

    private static void Hold(List<EventFact> held, EventFact fact)
    {
        if (held.Count >= MaxHeldPerCautionMoment)
        {
            held.RemoveAt(0);
        }
        held.Add(fact);
    }

    /// <summary>A lap call the spotter cut off (Chris, 12-09): moved to the next spot still ahead
    /// this lap, replacing that spot's call; none left before the line: dropped (the next lap's
    /// calls replace it anyway). Not a lap call: ignored (those are said again at once).</summary>
    public void CutOff(EventFact fact, double? playerLapDist, TrackSpots spots)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentNullException.ThrowIfNull(spots);
        if (!IsLapFact(fact) || fact.Moved || playerLapDist is not { } now || now < 0)
        {
            return;
        }
        List<EventFact>? next = (spots.Spot1 > now, spots.Spot2 > now) switch
        {
            (true, true) => spots.Spot1 <= spots.Spot2 ? _spot1 : _spot2,
            (true, false) => _spot1,
            (false, true) => _spot2,
            _ => null,
        };
        if (next is null)
        {
            return;
        }
        next.Clear();
        next.Add(fact with { Moved = true }); // once: at Michigan one call went round eight times (12-25)
    }

    /// <summary>New lap facts arrive on the crossing frame: due now if the spot is between the
    /// line and where the car is.</summary>
    private static void ReleaseSinceLine(List<EventFact> pending, double spot, double? lapDist, List<EventFact> due)
    {
        if (pending.Count > 0 && lapDist is { } now && spot <= now)
        {
            due.AddRange(pending);
            pending.Clear();
        }
    }

    /// <summary>One lap's facts into the two spots, one each, by priority (see the class).</summary>
    private void AssignSpots(
        List<EventFact> lapFacts, Func<FactKind, IReadOnlyCollection<Moment>> momentsOf, IReadOnlyList<FactKind> priority)
    {
        if (lapFacts.Count == 0)
        {
            return;
        }
        int Rank(EventFact fact)
        {
            FactKind kind = SlotOf(KindOf(fact));
            for (int i = 0; i < priority.Count; i++)
            {
                if (priority[i] == kind)
                {
                    return i;
                }
            }
            return int.MaxValue; // a kind missing from the list goes last
        }
        List<(EventFact Fact, IReadOnlyCollection<Moment> Moments)> sayable = lapFacts
            .Select(fact => (fact, momentsOf(KindOf(fact))))
            .Where(f => f.Item2.Contains(Moment.Spot1) || f.Item2.Contains(Moment.Spot2))
            .OrderBy(f => Rank(f.fact)) // stable: same kind keeps the handler's order
            .ThenBy(f => GroupOrder(f.fact))
            .ToList();
        // One car-ahead call a lap: the first that applies and is ticked.
        EventFact? keptAhead = sayable.Select(f => f.Fact).FirstOrDefault(f => CarAheadGroup.Contains(KindOf(f)));
        sayable.RemoveAll(f => CarAheadGroup.Contains(KindOf(f.Fact)) && !ReferenceEquals(f.Fact, keptAhead));
        int first = sayable.FindIndex(f => f.Moments.Contains(Moment.Spot1));
        if (first >= 0)
        {
            _spot1.Add(sayable[first].Fact);
            sayable.RemoveAt(first);
        }
        if (sayable.Count > 0)
        {
            _spot2.Add(sayable[0].Fact);
        }
    }

    private static int GroupOrder(EventFact fact)
    {
        FactKind kind = KindOf(fact);
        for (int i = 0; i < CarAheadGroup.Count; i++)
        {
            if (CarAheadGroup[i] == kind)
            {
                return i;
            }
        }
        return 0;
    }

    private void Release(List<EventFact> pending, double spot, double? lapDist, List<EventFact> due)
    {
        if (pending.Count == 0 || lapDist is not { } now || _prevLapDist is not { } prev)
        {
            return;
        }
        if (Passed(prev, now, spot))
        {
            due.AddRange(pending);
            pending.Clear();
        }
    }

    /// <summary>From <paramref name="prev"/> to <paramref name="now"/> the car passed
    /// <paramref name="spot"/>. A drop of over half a lap is the line (wrap); a smaller step back
    /// (a reset, a tow, reversing) passes nothing.</summary>
    public static bool Passed(double prev, double now, double spot)
    {
        if (now >= prev)
        {
            return prev < spot && spot <= now;
        }
        return prev - now > 0.5 && (spot > prev || spot <= now);
    }
}
