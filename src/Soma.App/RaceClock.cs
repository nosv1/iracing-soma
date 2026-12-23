namespace Soma.App;

/// <summary>Where the session stood when a call was made (Chris, 12-09: "add the lap and the time
/// remaining" to What Soma said). Lap = the lap he's on; time left in a timed session, laps left in
/// a lap race; null when iRacing doesn't say.</summary>
internal sealed record RaceClock(int? Lap, double? TimeLeftS, int? LapsLeft)
{
    /// <summary>iRacing's "no limit" values are a week of seconds and 32767 laps; anything past a
    /// day isn't a real countdown.</summary>
    private const double MaxTimeLeftS = 24 * 3600;

    public static RaceClock Of(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        int? lap = session.PlayerCar is { EventLapsCompleted: >= 0 } me ? me.EventLapsCompleted + 1 : null;
        if (session.LeaderFinished && session.DurationType != DurationType.Laps)
        {
            return new RaceClock(lap, 0, null); // the clock after the leader's checkered isn't race time (12-22)
        }
        return session.DurationType == DurationType.Laps
            ? new RaceClock(lap, null, session.SessionLapsRemain is >= 0 and < 32767 ? session.SessionLapsRemain : null)
            : new RaceClock(lap, session.SessionTimeRemain is >= 0 and < MaxTimeLeftS ? session.SessionTimeRemain : null, null);
    }

    /// <summary>"Lap 5 · 12:34 left", "Lap 5 · 8 laps left", "12:34 left"; empty when nothing is known.</summary>
    public string Label()
    {
        string? left = TimeLeftS is { } s
            ? $"{(int)(s / 60)}:{(int)(s % 60):00} left"
            : LapsLeft is { } laps ? (laps == 1 ? "1 lap left" : $"{laps} laps left") : null;
        return string.Join(" · ", new[] { Lap is { } l ? $"Lap {l}" : null, left }.OfType<string>());
    }
}
