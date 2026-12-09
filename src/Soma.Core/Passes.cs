namespace Soma;

/// <summary>After a pass (Chris, 12-09): once the gap to the car he passed grows past
/// <see cref="ClearOfPassedS"/>, the new car (or group) ahead: gap, and its last lap. A pass undone
/// before then is never said. Lost positions are not said here (that's "fast car coming through").</summary>
internal sealed class PassWatch
{
    /// <summary>Defaults (his numbers, 12-09); both set on the page.</summary>
    public const double DefaultClearOfPassedS = 0.5;
    public const double DefaultGroupGapS = 1.0;

    /// <summary>The pass holds once he's this far clear of the car he passed.</summary>
    public double ClearOfPassedS { get; set; } = DefaultClearOfPassedS;

    /// <summary>Cars ahead within this of each other are one group; 0 = never a group.</summary>
    public double GroupGapS { get; set; } = DefaultGroupGapS;

    /// <summary>Rule 3: cars named in one group.</summary>
    public const int MaxGroup = 8;

    private int _position;
    private int? _passedIdx;
    private int _passedAtPosition;

    public PassFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        if (!session.IsRace || me is null || me.LapDist < 0 || session.Flags.HasFlag(SessionFlags.Checkered)
            || session.Events.OfType<SessionChanged>().Any())
        {
            _passedIdx = null;
            _position = me?.Position ?? 0;
            return null;
        }
        if (_position > 0 && me.Position < _position && session.Positions.TryGetValue(me.Position + 1, out int behind))
        {
            _passedIdx = behind; // the latest pass is the one that counts
            _passedAtPosition = me.Position;
        }
        _position = me.Position;
        if (_passedIdx is not { } passed || !session.Cars.TryGetValue(passed, out Car? passedCar))
        {
            return null;
        }
        if (me.Position > _passedAtPosition)
        {
            _passedIdx = null; // re-passed (or lost it another way): never said
            return null;
        }
        if (LiveGapS(session, me, passedCar) is not { } clear || clear <= ClearOfPassedS)
        {
            return null;
        }
        _passedIdx = null;
        return AheadOf(session, me, GroupGapS);
    }

    /// <summary>The car or group ahead, the gap to its nearest car and that car's last lap. Null
    /// when he leads or no gap is known yet.</summary>
    public static PassFact? AheadOf(Session session, Car me, double groupGapS)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(me);
        if (!session.Positions.TryGetValue(me.Position - 1, out int aheadIdx)
            || LiveGapS(session, session.Cars[aheadIdx], me) is not { } gap)
        {
            return null;
        }
        Car nearest = session.Cars[aheadIdx];
        int front = nearest.Position;
        for (int i = 0; i < MaxGroup && session.Positions.TryGetValue(front - 1, out int nextIdx); i++)
        {
            if (LiveGapS(session, session.Cars[nextIdx], session.Cars[session.Positions[front]]) is not { } link || link > groupGapS)
            {
                break;
            }
            front--;
        }
        double? lastLap = LastLapS(nearest, session.SessionNum);
        return new PassFact(nearest.Position, front, gap, lastLap);
    }

    /// <summary>Seconds <paramref name="ahead"/> is in front of <paramref name="behind"/>: the
    /// distance between them at his last lap's pace (his best if none). Null before he has a lap.</summary>
    public static double? LiveGapS(Session session, Car ahead, Car behind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ahead);
        ArgumentNullException.ThrowIfNull(behind);
        Car? me = session.PlayerCar;
        double? pace = me is null ? null : LastLapS(me, session.SessionNum) ?? me.BestLap(session.SessionNum)?.LapTimeS;
        return pace is { } lapS && lapS > 0 ? (ahead.RaceDistance - behind.RaceDistance) * lapS : null;
    }

    private static double? LastLapS(Car car, int sessionNum) =>
        car.Laps.TryGetValue(sessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            ? laps[laps.Keys.Max()].LapTimeS
            : null;
}
