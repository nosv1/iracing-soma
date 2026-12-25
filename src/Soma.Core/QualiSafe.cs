namespace Soma;

/// <summary>The saved plan's qualifying window: the clock at its end (seconds left, 0 = the flag), the laps of his run
/// (the out lap counts, as in the leave-by), and whether a last lap started before the end still counts (league).</summary>
/// <paramref name="LapS"/>: the lap the plan was worked at, until he has one of his own this event.
internal sealed record QualiSafePlan(double WindowEndS, int Run, bool LastLapFinishes, double? LapS = null);

/// <summary>"Safe by 35 seconds" (his, the Ricard debrief C1, 12-23): in timed qualifying, the time he can give away (to
/// build a gap) and still start his last planned lap before his window ends; no buffer (the leave-by keeps its buffer).
/// Below zero: "One lap short: push, or drop a lap".</summary>
internal sealed record QualiSafeFact(int Seconds, int LapsShort = 0) : EventFact
{
    public override string ToSpeech()
    {
        if (LapsShort > 0)
        {
            return LapsShort == 1 ? "One lap short: push, or drop a lap" : $"{LapsShort} laps short: drop {LapsShort} laps";
        }
        int s = Math.Max(0, Seconds);
        return s >= 120 ? $"Safe by {s / 60} minutes" : $"Safe by {s} seconds";
    }
}

/// <summary>
/// His design (12-23): timed qualifying with a saved plan; since 12-25 a session that sets the laps too (<see cref="PlanNow"/>). Safe by = the clock left − the window's end − (the time to the
/// next line + the laps still to run before the last one starts × his lap); with "last lap finishes" off, the last lap
/// too. Worked (his OK): lap 1:42.6, window end 10:00, crossing to start timed lap 3 of 5 (run lap 4 of 6) at 14:00: two
/// laps before the last, 14:00 − 3:25.2 − 10:00 = 34.8, "Safe by 34 seconds" (rounded down: never promise time).
/// Said leaving the pits, at spot 2 of the out lap, and at a line when it moved more than <see cref="MovedS"/> since last
/// said. Silent once the last lap has started.
/// </summary>
internal sealed class QualiSafeWatch
{
    /// <summary>Claude's pick, his OK (12-23); set on the page.</summary>
    public const double DefaultMovedS = 5;

    /// <summary>Sessions back to look for his lap (Rule 2's bound).</summary>
    private const int MaxSessionsBack = 4;

    public double MovedS { get; set; } = DefaultMovedS;

    /// <summary>The saved plan's window; null = no plan with a run, nothing said.</summary>
    public QualiSafePlan? Plan { get; set; }

    /// <summary>The run's lap he's on: 1 = the out lap, 0 = not on a run.</summary>
    private int _runLap;

    private bool _wasOnPitRoad = true, _spot2Said;
    private double? _prevLapDist, _saidS;

    /// <summary>iRacing's session length when there's no clock is a week; its lap count without a limit is 32767.</summary>
    private const double NoClockS = 24 * 3600;
    private const int NoLapLimit = 32767;

    /// <summary>The session's laps still to run as he left the pits.</summary>
    private int _lapsAtExit;

    /// <summary>His typical lap here in this car, from races.db, for a session that sets the laps; null = not known.</summary>
    public double? PriorLapS { get; set; }

    public QualiSafeFact? Update(Session session, TrackSpots spots)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(spots);
        Car? me = session.PlayerCar;
        if (PlanNow(session) is not { Run: > 0 } plan
            || session.State != SessionState.Racing || me is not { LapDist: >= 0 } || !session.PlayerInCar)
        {
            (_runLap, _wasOnPitRoad, _prevLapDist, _saidS) = (0, true, null, null);
            return null;
        }
        bool leftPits = _wasOnPitRoad && !me.OnPitRoad;
        _wasOnPitRoad = me.OnPitRoad;
        double? before = _prevLapDist;
        _prevLapDist = me.LapDist;
        if (me.OnPitRoad)
        {
            (_runLap, _saidS) = (0, null);
            _lapsAtExit = session.SessionLapsRemain;
            return null;
        }
        if (leftPits)
        {
            (_runLap, _spot2Said) = (1, false);
            return Say(session, me, plan, always: true);
        }
        if (_runLap == 0)
        {
            return null; // on track without leaving the pits this session (joined mid-run): no run to count
        }
        // The out lap's end is iRacing's lap count -1 to 0: a lap start, not a new lap (12-13, the invalid-lap fix; 12-23 the
        // Glen qualifying counted a lap short without it).
        if (me.NewLapDetected || me.Events.Contains(CarEvent.FirstLapStarted))
        {
            _runLap++;
            return Say(session, me, plan, always: false);
        }
        if (!_spot2Said && _runLap == 1 && before is { } was && CallScheduler.Passed(was, me.LapDist, spots.Spot2))
        {
            _spot2Said = true;
            return Say(session, me, plan, always: true);
        }
        return null;
    }

    /// <summary>What he qualifies by. A session that sets the laps (his, 12-25: "you have 2 qualifying laps, but there's still a
    /// time limit ... the flag ends it. So the session would need to overwrite it"): its laps still to run and the out lap, all
    /// done before its clock is at 0; 62 of his 66 qualifying sessions, 2 laps in 8 minutes. A timed one: the plan he saved.</summary>
    private QualiSafePlan? PlanNow(Session session)
    {
        if (session.DurationType == DurationType.Laps && session.SessionType is SessionType.LoneQualify or SessionType.OpenQualify)
        {
            bool clock = session.SessionTimeTotal is > 0 and < NoClockS;
            return clock && _lapsAtExit is > 0 and < NoLapLimit ? new QualiSafePlan(0, _lapsAtExit + 1, LastLapFinishes: false, PriorLapS ?? Plan?.LapS)
                : clock ? new QualiSafePlan(0, 1, LastLapFinishes: false) : null;
        }
        return session.SessionType == SessionType.OpenQualify && session.DurationType == DurationType.Timed ? Plan : null;
    }

    private QualiSafeFact? Say(Session session, Car me, QualiSafePlan plan, bool always)
    {
        if (session.SessionTimeRemain < 0)
        {
            return null; // iRacing's "no time" for a frame or two
        }
        if (SafeS(session, me, plan) is not { } safe || (LapS(session, me) ?? plan.LapS) is not { } lapS)
        {
            return null;
        }
        if (!always && _saidS is { } said && Math.Abs(safe - said) <= MovedS)
        {
            return null;
        }
        _saidS = safe;
        return safe >= 0 ? new QualiSafeFact((int)Math.Floor(safe)) : new QualiSafeFact(0, (int)Math.Ceiling(-safe / lapS));
    }

    /// <summary>Seconds to spare; null once the last lap has started, or without his lap.</summary>
    private double? SafeS(Session session, Car me, QualiSafePlan plan) =>
        (LapS(session, me) ?? plan.LapS) is { } lapS and > 0 ? SafeS(session.SessionTimeRemain, plan, _runLap, me.LapDist, lapS) : null;

    /// <summary>The sum: <paramref name="clockS"/> left − the window's end − the rest of this lap − the laps still to run
    /// before the last one starts (the last one too when it must finish), at <paramref name="lapS"/>. Null once the last
    /// lap (<paramref name="runLap"/> = the run's length) has started.</summary>
    public static double? SafeS(double clockS, QualiSafePlan plan, int runLap, double lapDist, double lapS)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lapS);
        if (runLap < 1 || runLap >= plan.Run)
        {
            return null; // not on a run, or the last lap has started: nothing left to give away
        }
        int lapsBeforeLast = plan.Run - (runLap + 1) + (plan.LastLapFinishes ? 0 : 1);
        double toLineS = (1 - Math.Clamp(lapDist, 0, 1)) * lapS;
        return clockS - plan.WindowEndS - toLineS - (lapsBeforeLast * lapS);
    }

    /// <summary>His typical lap this session, else his best without an incident (a lap with an off in it isn't his pace); else this
    /// event's earlier sessions (practice).</summary>
    private static double? LapS(Session session, Car me)
    {
        for (int n = session.SessionNum; n >= 0 && n >= session.SessionNum - MaxSessionsBack; n--)
        {
            double? best = me.Laps.TryGetValue(n, out Dictionary<int, Lap>? laps)
                ? laps.Values.Where(l => l.Clean != false && l.LapTimeS is > 0).Min(l => l.LapTimeS) : null;
            if ((session.PaceWindow.TypicalS(me, n) ?? best) is { } lapS and > 0)
            {
                return lapS;
            }
        }
        return null;
    }
}
