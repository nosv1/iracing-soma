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

/// <summary>Incidents (Chris, 12-09): with the HUD off he needs each one, how close the next line
/// is, and whether he's over or under budget. One per settled change: the count can climb in
/// steps (4, 6, 8 within 19 s at 21:32, 12-08), so it waits <see cref="SettleS"/> after the last
/// step and says them together.</summary>
internal sealed class IncidentWatch
{
    /// <summary>Seconds the count must hold before it's said.</summary>
    public const double SettleS = 2.0;

    private int _said = -1;
    private int _seen = -1;
    private int _atLapStart = -1;
    private double _changedAt;

    /// <summary>Whether the player's lap just finished was clean; null when not known (set on
    /// the crossing frame only).</summary>
    public bool? LastLapClean { get; private set; }

    public IncidentFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        LastLapClean = null;
        int count = session.PlayerIncidents;
        if (count < 0)
        {
            return null; // not in this recording
        }
        if (_said < 0 || count < _said || session.Events.OfType<SessionChanged>().Any())
        {
            _said = _seen = _atLapStart = count; // joined, or a new session: start from here
            return null;
        }
        TrackLap(session, count);
        if (count != _seen)
        {
            _seen = count;
            _changedAt = session.SessionTime;
        }
        if (_seen == _said || session.SessionTime - _changedAt < SettleS)
        {
            return null;
        }
        var fact = new IncidentFact(
            _seen - _said, _seen, session.IsRace ? session.IncidentLimits.NextLine(_seen) : null, Budget(session, _seen),
            session.IsRace ? TimeLeftS(session) : null);
        _said = _seen;
        return fact;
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

    /// <summary>Time left in the race: the clock in a timed race; laps left at his typical lap in a
    /// lap race (Chris, 12-11; was his best lap, optimistic), his best before he has a typical lap.
    /// Null when unknown (no timed lap yet).</summary>
    public static double? TimeLeftS(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.DurationType == DurationType.Timed)
        {
            return session.SessionTimeRemain >= 0 ? session.SessionTimeRemain : null;
        }
        if (session.PlayerCar is not { } me || session.LapsRemaining is not { } laps)
        {
            return null;
        }
        return (session.PaceWindow.TypicalS(me, session.SessionNum) ?? me.BestLap(session.SessionNum)?.LapTimeS) is { } lapS
            ? laps * lapS
            : null;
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
            DurationType.Timed when session.SessionTimeTotal > 0 && session.SessionTimeRemain >= 0 =>
                (session.SessionTimeTotal - session.SessionTimeRemain) / session.SessionTimeTotal,
            _ => null,
        };
        return done is { } share ? count - (line * Math.Clamp(share, 0, 1)) : null;
    }
}
