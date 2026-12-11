namespace Soma;

/// <summary>After a pass (Chris, 12-09): once the gap to the car he passed grows past
/// <see cref="ClearOfPassedS"/>, the new car (or group) ahead: gap, and its last lap. A pass undone
/// before then is never said. Every pass restarts a timer and nothing is said until it runs out
/// (Chris, 12-09 Daytona: seven calls for seven cars through a wreck on lap 1); then it's about the
/// last car passed. Lost positions are not said here (that's "fast car coming through").</summary>
internal sealed class PassWatch
{
    /// <summary>Defaults (his numbers, 12-09); both set on the page.</summary>
    public const double DefaultClearOfPassedS = 0.5;
    public const double DefaultGroupGapS = 1.0;
    /// <summary>Claude's default, 12-09; set on the page.</summary>
    public const double DefaultSettleS = 5.0;

    /// <summary>Seconds with no further pass before the call is made.</summary>
    public double SettleS { get; set; } = DefaultSettleS;

    /// <summary>The pass holds once he's this far clear of the car he passed.</summary>
    public double ClearOfPassedS { get; set; } = DefaultClearOfPassedS;

    /// <summary>Cars ahead within this of each other are one group; 0 = never a group.</summary>
    public double GroupGapS { get; set; } = DefaultGroupGapS;

    /// <summary>Rule 3: cars named in one group.</summary>
    public const int MaxGroup = 8;

    private int _position;
    private int? _passedIdx;
    private int _passedAtPosition;
    /// <summary>Session time of the latest pass.</summary>
    private double _passedAt;

    /// <summary><paramref name="offs"/>: a car he passes while it is recovering from an off is no overtake
    /// (Chris, 12-10: the went-off call says the gain).</summary>
    public PassFact? Update(Session session, OffWatch? offs = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        if (!session.IsRace || me is null || me.LapDist < 0 || session.Flags.HasFlag(SessionFlags.Checkered)
            || session.Events.OfType<SessionChanged>().Any() || session.CautionOut // positions reshuffle under yellow and on the pace laps (12-09)
            || session.State < SessionState.Racing) // and before the green: a rolling start's parade laps (12-10 Lanier: "Gap to P1" under the pace car)
        {
            _passedIdx = null;
            _position = me?.Position ?? 0;
            return null;
        }
        if (_position > 0 && me.Position < _position && session.Positions.TryGetValue(me.Position + 1, out int behind)
            && offs?.Recovering(behind, session.SessionTime) != true)
        {
            _passedIdx = behind; // the latest pass is the one that counts
            _passedAtPosition = me.Position;
            _passedAt = session.SessionTime; // restarts the timer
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
        if (session.SessionTime - _passedAt < SettleS
            || LiveGapS(session, me, passedCar) is not { } clear || clear <= ClearOfPassedS)
        {
            return null;
        }
        _passedIdx = null;
        // Still in a pack (12-09 Spa: "Gap to the P17 to P21 group is 0.0 seconds", four cars in 4 m; 12-10, his:
        // "I'm literally doing it"): nothing. A gap he can see isn't said (12-10 Lanier: "P1 to P2 group is 0.6
        // seconds" right behind them); the pace and the iRating still are (his call).
        return AheadOf(session, me, GroupGapS) is { } ahead && ahead.GapS >= InAPackS
            ? ahead with { GapS = ahead.GapS > VisibleS ? ahead.GapS : null, IRatingAvailable = IRatingAt(session, me.Position - 1) }
            : null;
    }

    /// <summary>The iRating estimate for finishing at <paramref name="position"/> in this field (his
    /// class); null without ratings, or a position outside the rated field.</summary>
    public static double? IRatingAt(Session session, int position)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Info is { } info && FieldRatings.From(info) is { } field && position >= 1 && position <= field.Ratings.Count
            ? IRating.ChangeAt(field.Ratings, field.Me, position)
            : null;
    }

    /// <summary>A car ahead this close means he's in a pack, still racing for the place (his, 12-10).</summary>
    public const double InAPackS = 0.3;

    /// <summary>His default (12-10): a gap up to this he can see, so it isn't said; set on the page.</summary>
    public const double DefaultVisibleS = 3;

    public double VisibleS { get; set; } = DefaultVisibleS;

    /// <summary>Rule 2: green laps looked at for a car's pace.</summary>
    public const int PaceLaps = 5;

    /// <summary>A car's typical lap (12-10, his: the middle 3 of the last 5 green laps; with 4, the middle 2;
    /// with 3, all three); null with fewer than 3.</summary>
    public static double? TypicalLapS(Car car, int sessionNum)
    {
        ArgumentNullException.ThrowIfNull(car);
        if (!car.Laps.TryGetValue(sessionNum, out Dictionary<int, Lap>? laps))
        {
            return null;
        }
        List<double> recent = [.. laps.Values.Where(l => l.Green && l.LapTimeS is > 0).OrderByDescending(l => l.LapNumber)
            .Take(PaceLaps).Select(l => l.LapTimeS!.Value).Order()];
        if (recent.Count < 3)
        {
            return null;
        }
        return recent.Count > 3 ? recent.Skip(1).Take(recent.Count - 2).Average() : recent.Average();
    }

    /// <summary>The car or group ahead, the gap to its nearest car and his pace against that car's. Null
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
        double? delta = TypicalLapS(nearest, session.SessionNum) is { } theirs && TypicalLapS(me, session.SessionNum) is { } mine
            ? theirs - mine
            : null;
        return new PassFact(nearest.Position, front, gap, delta);
    }

    /// <summary>Seconds <paramref name="ahead"/> is in front of <paramref name="behind"/> (see <see cref="Gaps"/>).</summary>
    public static double? LiveGapS(Session session, Car ahead, Car behind) => Gaps.LiveS(session, ahead, behind);
}
