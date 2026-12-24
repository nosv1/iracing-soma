namespace Soma;

/// <summary>The event's incident lines (YAML WeekendOptions): null = unlimited. A penalty at
/// <see cref="FirstPenalty"/>, then every <see cref="PenaltyEvery"/>; disqualified at <see cref="Dq"/>.</summary>
internal sealed record IncidentLimits(int? Dq = null, int? FirstPenalty = null, int? PenaltyEvery = null)
{
    public static readonly IncidentLimits None = new();

    /// <summary>The first line he can cross: what the budget spreads over the race.</summary>
    public int? FirstLine => Min(Dq, FirstPenalty);

    /// <summary>The next line above <paramref name="count"/>, and whether it's the DQ. Null when unlimited.</summary>
    public (int At, bool IsDq)? NextLine(int count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "an incident count");
        }
        int? penalty = NextPenalty(count);
        if (Dq is { } dq && dq > count && (penalty is null || dq <= penalty))
        {
            return (dq, true);
        }
        return penalty is { } at ? (at, false) : null;
    }

    private int? NextPenalty(int count)
    {
        if (FirstPenalty is not { } first || first <= 0)
        {
            return null;
        }
        if (count < first)
        {
            return first;
        }
        if (PenaltyEvery is not { } every || every <= 0)
        {
            return null;
        }
        return first + (((count - first) / every) + 1) * every;
    }

    private static int? Min(int? a, int? b) => a is null ? b : b is null ? a : Math.Min(a.Value, b.Value);
}

/// <summary>Incidents (Chris, 12-09, 12-18): each one with his count; whether his rate is over the one he wants, and how
/// many clean laps get it back; and how close a hard line is. One per settled change: the count can
/// climb in steps (4, 6, 8 within 19 s at 21:32, 12-08), so it waits <see cref="SettleS"/> after the last step.</summary>
internal sealed class IncidentWatch
{
    /// <summary>Seconds the count must hold before it's said.</summary>
    public const double SettleS = 2.0;

    /// <summary>The safety rating he wants (his, 12-23, a setting; default 3.00, his: 4.00 left short races 0x): the
    /// allowance's rate.</summary>
    public const double DefaultDesiredSr = 3.0;

    public double DesiredSr { get; set; } = DefaultDesiredSr;

    /// <summary>This race's incident allowance, official races, once worked out (<see cref="UpdateAllowance"/>); null before.</summary>
    public int? Allowance { get; private set; }

    private int _said = -1;
    private int _seen = -1;
    private int _atLapStart = -1;
    private double _changedAt;

    /// <summary>Whether the player's lap just finished was clean; null when not known (set on
    /// the crossing frame only).</summary>
    public bool? LastLapClean { get; private set; }

    /// <summary>Back inside his rate this frame (D3, 12-21); null most frames.</summary>
    public IncidentRateBackFact? Back { get; private set; }

    /// <summary>He was told he's over his rate and hasn't heard he's back.</summary>
    private bool _over;

    /// <summary>The line as it'd be said if the count holds, on the frame the count moves; null most frames. Rendered during
    /// the settle, so it's ready when said (Ricard debrief A2, 12-22: "Off track" came 3.3 s after the count, 2.0 s of
    /// settle and 1.4 s of render).</summary>
    public IncidentFact? Pending { get; private set; }

    public IncidentFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        LastLapClean = null;
        Back = null;
        Pending = null;
        int count = session.PlayerIncidents;
        if (count < 0)
        {
            return null; // not in this recording
        }
        if (_said < 0 || count < _said || session.Events.OfType<SessionChanged>().Any())
        {
            _said = _seen = _atLapStart = count; // joined, or a new session: start from here
            _over = false;
            Allowance = null;
            return null;
        }
        TrackLap(session, count);
        if (_over && LastLapClean is not null && LapsToGetBack(session, count, DesiredSr) is null)
        {
            _over = false;
            Back = new IncidentRateBackFact();
        }
        if (count != _seen)
        {
            _seen = count;
            _changedAt = session.SessionTime;
            Pending = _seen == _said ? null : Fact(session);
        }
        if (_seen == _said || session.SessionTime - _changedAt < SettleS)
        {
            return null;
        }
        IncidentFact fact = Fact(session);
        _said = _seen;
        _over = fact.Over; // a call that didn't say over leaves nothing to come back from
        return fact;
    }

    /// <summary>The count seen since the last one said; official races with an allowance say what's left of it in place of
    /// the clean laps to get the rate back (his, 12-23).</summary>
    private IncidentFact Fact(Session session)
    {
        int? left = Allowance is { } allowance ? allowance - _seen : null;
        return new(_seen - _said, _seen, session.IsRace ? session.IncidentLimits.NextLine(_seen) : null,
            left is null ? LapsToGetBack(session, _seen, DesiredSr) : null, left);
    }

    /// <summary>The race's allowance, official races (his, 12-23: "on the grid then we can have that incident allowance
    /// spoken, based on number of turns expected and desired rate"): worked out once, in the car on the grid, from the laps
    /// he expects to drive (his pace carried from practice and qualifying); when they aren't known there, at the first line
    /// they are, his laps so far counted in. Kept all race. Said once.</summary>
    public IncidentAllowanceFact? UpdateAllowance(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (Allowance is not null || !session.IsRace || session.Info is not { Weekend.IsOfficial: true } info
            || session.PlayerCar is not { } me)
        {
            return null;
        }
        bool onGrid = session.PlayerInCar && session.State is SessionState.GetInCar or SessionState.Warmup or SessionState.ParadeLaps;
        bool atLine = session.State == SessionState.Racing && me.NewLapDetected;
        if ((!onGrid && !atLine) || ExpectedLaps(session, me) is not { } laps || For(info, laps, DesiredSr) is not { } allowance)
        {
            return null;
        }
        Allowance = allowance;
        return new IncidentAllowanceFact(allowance);
    }

    /// <summary>Sessions back to look for his pace (Rule 2: a bound; an event is practice, qualifying, warm-up, race).</summary>
    private const int MaxSessionsBack = 4;

    /// <summary>The laps he'll drive in the race: his laps left with those done (the leader's pace, once there's a P1); on
    /// the grid, where there's no P1 yet, a timed race's length over his own lap this event (practice, qualifying), + 1 for
    /// the finish rule. Null when neither is known.</summary>
    private static int? ExpectedLaps(Session session, Car me)
    {
        if (session.HisLapsLeft is { } left && left > 0)
        {
            return left + Math.Max(0, me.EventLapsCompleted);
        }
        double clockS = session.RaceClockS; // before the green, the race's length (not the gridding countdown)
        if (session.DurationType != DurationType.Timed || clockS <= 0)
        {
            return null;
        }
        for (int n = session.SessionNum; n >= 0 && n >= session.SessionNum - MaxSessionsBack; n--)
        {
            if ((session.PaceWindow.TypicalS(me, n) ?? me.BestLap(n)?.LapTimeS) is { } lapS and > 0)
            {
                return (int)(clockS / lapS) + 1;
            }
        }
        return null;
    }

    /// <summary>Laps × turns ÷ the corners per incident that bring or hold his desired rating (<see cref="SafetyRating.CpiToward"/>), rounded down (never promise more); null
    /// without the turns or his licence.</summary>
    public static int? For(SessionInfo info, int laps, double desiredSr)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentOutOfRangeException.ThrowIfNegative(laps);
        return info.Weekend.Turns > 0 && info.Me is { } me && SafetyRating.CpiToward(me.LicString, desiredSr) is { } cpi and > 0
            ? (int)Math.Floor(laps * info.Weekend.Turns / cpi)
            : null;
    }

    /// <summary>The count at each lap's start. The end of the out lap starts the first timed lap too (12-13: an off on
    /// the 10-20 qualifying out lap marked his first timed lap, which iRacing kept, as not clean).</summary>
    private void TrackLap(Session session, int count)
    {
        if (session.PlayerCar is { NewLapDetected: true })
        {
            LastLapClean = count == _atLapStart;
            _atLapStart = count;
        }
        else if (session.PlayerCar is { } me && me.Events.Contains(CarEvent.FirstLapStarted))
        {
            _atLapStart = count;
        }
    }

    /// <summary>Clean laps that bring his rate back to the one he wants (Chris, 12-18); null when he's within it or
    /// there's no rate to hold. Official races: the corners per incident that bring or hold the safety rating he wants
    /// (<see cref="SafetyRating.CpiToward"/>, as the allowance) over iRacing's corners per lap. Hosted: the first penalty spread over the race.</summary>
    public static int? LapsToGetBack(Session session, int count, double desiredSr = DefaultDesiredSr)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (!session.IsRace || session.PlayerCar is not { } car)
        {
            return null;
        }
        (double Over, double PerLap)? rate = session.Info?.Weekend.IsOfficial == true
            ? OfficialRate(session.Info, car, count, desiredSr)
            : HostedRate(session, car, count);
        return rate is { Over: > 0, PerLap: > 0 } r ? (int)Math.Ceiling(r.Over / r.PerLap) : null;
    }

    /// <summary>Incidents over what his laps so far allow, and what a lap allows: corners per lap over the CPI.</summary>
    private static (double Over, double PerLap)? OfficialRate(SessionInfo info, Car car, int count, double desiredSr)
    {
        if (info.Weekend.Turns <= 0 || info.Me is not { } me || SafetyRating.CpiToward(me.LicString, desiredSr) is not { } cpi)
        {
            return null;
        }
        double perLap = info.Weekend.Turns / cpi;
        return (count - (perLap * car.RaceDistance), perLap);
    }

    /// <summary>The budget (<see cref="Budget"/>), and the first line's share a lap: per lap of a lap race, or his
    /// typical lap's share of a timed one's clock.</summary>
    private static (double Over, double PerLap)? HostedRate(Session session, Car car, int count)
    {
        if (Budget(session, count) is not { } over || session.IncidentLimits.FirstLine is not { } line)
        {
            return null;
        }
        double? perLap = session.DurationType switch
        {
            DurationType.Laps when session.SessionLapsTotal > 0 => (double)line / session.SessionLapsTotal,
            DurationType.Timed when session.SessionTimeTotal > 0 && LapS(session, car) is { } lapS => line * lapS / session.SessionTimeTotal,
            _ => null,
        };
        return perLap is { } p ? (over, p) : null;
    }

    /// <summary>His typical lap (Chris, 12-11; his best was optimistic), his best before he has one; null with no timed lap.</summary>
    public static double? LapS(Session session, Car car)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(car);
        return session.PaceWindow.TypicalS(car, session.SessionNum) ?? car.BestLap(session.SessionNum)?.LapTimeS;
    }

    /// <summary>Incidents over (+) or under (-) an even spread of the first line across the race,
    /// as of now: per lap in a lap race, per minute in a timed one. Null outside a race or unlimited.</summary>
    public static double? Budget(Session session, int count)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.IncidentLimits.FirstLine is not { } line || session.PlayerCar is not { } car)
        {
            return null;
        }
        double? done = session.DurationType switch
        {
            DurationType.Laps when session.SessionLapsTotal > 0 => car.RaceDistance / session.SessionLapsTotal,
            DurationType.Timed when session.LeaderFinished => 1, // the clock after the leader's checkered isn't race time
            DurationType.Timed when session.SessionTimeTotal > 0 && session.SessionTimeRemain >= 0 =>
                (session.SessionTimeTotal - session.SessionTimeRemain) / session.SessionTimeTotal,
            _ => null,
        };
        return done is { } share ? count - (line * Math.Clamp(share, 0, 1)) : null;
    }
}
