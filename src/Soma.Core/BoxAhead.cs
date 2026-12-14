namespace Soma;

/// <summary>A stop at this track in this car, from races.db: drive-through + box in + launch + the fill's fixed part,
/// and the fill rate (12-11: his own stops in the car only).</summary>
internal sealed record StopPrior(double FixedS, double LitresPerS);

/// <summary>Box ahead of the class leader (Chris, 12-13, from his old endurance sheet: "the biggest gap to P1 to be able
/// to pit and come out before the leader", so the stop doesn't put him in the leader's traffic). The leader is
/// behind him on the road by the time it takes them to reach him; a stop costs the drive-through, the box, the fill and
/// the tyres. While a stop is due and that cushion, less the stop and <see cref="MarginS"/>, runs out within
/// <see cref="WithinLaps"/> laps at the leader's gain on typical pace: "Box within N laps", every lap, at the line, at once (his, 12-13: "if it's an emergency for strategy's sake, the engineer can step in at any time"). Once
/// it's gone: "Too late", then, when the leader is by, "Box this lap" (his: go as long as possible until lapped).
/// Silent without the stop's numbers (no stops here), a burn, or a stop due; fuel short before the window closes is
/// the fuel call's.</summary>
internal sealed class BoxAheadWatch
{
    /// <summary>His defaults (12-13); set on the page.</summary>
    public const int DefaultWithinLaps = 3;
    public const double DefaultMarginS = 3;

    /// <summary>A tyre change at the Glen in the Merc (12-13, one stop: 33.7 s stopped for 30.1 L), sequential service.</summary>
    public const double DefaultTyresS = 21;

    public int WithinLaps { get; set; } = DefaultWithinLaps;
    public double MarginS { get; set; } = DefaultMarginS;

    /// <summary>Tyres in the stop; 0 = fuel only.</summary>
    public double TyresS { get; set; } = DefaultTyresS;

    /// <summary>The stop here from races.db; null = not known, silent.</summary>
    public StopPrior? Prior { get; set; }

    private bool _missed;
    private bool _done;

    public BoxAheadFact? Update(Session session, FuelWatch fuel, PaceWindow window)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(fuel);
        ArgumentNullException.ThrowIfNull(window);
        if (!session.IsRace || session.PlayerOnPitRoad || session.Events.OfType<SessionChanged>().Any())
        {
            _missed = _done = false; // a stop (or a new session) starts it over
            return null;
        }
        if (session.PlayerCar is not { NewLapDetected: true, IsPastLapOne: true } me || session.CautionOut
            || session.Flags.HasFlag(SessionFlags.Checkered) || _done)
        {
            return null;
        }
        if (Due(session, fuel) is not { } due || ClassLeader(session, me) is not { } leader)
        {
            _missed = false;
            return null;
        }
        bool by = leader.RaceDistance - me.RaceDistance >= 1;
        double? behindOnRoadS = BehindOnRoadS(session, me, leader);
        if (!by && behindOnRoadS is null)
        {
            return null;
        }
        int? laps = by ? null : LapsLeft(behindOnRoadS!.Value, due.StopS, MarginS, window.TypicalVersus(me, leader, session.SessionNum));
        return Step(by, laps, due.LapsOfFuel);
    }

    /// <summary>One line crossing with a stop due: the leader by (a lap up on him), else the laps until a stop puts him
    /// behind the leader (0 = already, null = not closing), and the laps his fuel lasts.</summary>
    public BoxAheadFact? Step(bool leaderBy, int? laps, double lapsOfFuel)
    {
        if (leaderBy)
        {
            bool say = _missed; // once, after a "too late"; then quiet until he's stopped
            _done = say;
            _missed = false;
            return say ? new BoxAheadFact(BoxAheadCall.LeaderBy) : null;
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
    private (double StopS, double LapsOfFuel)? Due(Session session, FuelWatch fuel)
    {
        if (Prior is not { LitresPerS: > 0 } prior || fuel.LitresPerLap is not { } perLap
            || fuel.Now(session) is not { } plan || plan.LapsOfFuel >= plan.LapsLeft)
        {
            return null;
        }
        double tankSpace = Math.Max(0, (session.Info?.FuelMaxL ?? 0) - session.FuelLevelL);
        double litres = Math.Min((plan.LapsLeft - plan.LapsOfFuel) * perLap, tankSpace);
        return (StopSeconds(prior, litres, TyresS), plan.LapsOfFuel);
    }

    /// <summary>A stop's cost: the fixed part, the fill, the tyres.</summary>
    public static double StopSeconds(StopPrior prior, double litres, double tyresS)
    {
        ArgumentNullException.ThrowIfNull(prior);
        return prior.LitresPerS > 0 ? prior.FixedS + (Math.Max(0, litres) / prior.LitresPerS) + Math.Max(0, tyresS) : double.NaN;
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

    /// <summary>Laps until a stop puts him behind the leader on the road: 0 = already; null = not closing.</summary>
    public static int? LapsLeft(double behindOnRoadS, double stopS, double marginS, double? leaderGainS)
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
        return leaderGainS is > 0 and { } gain ? Math.Max(1, (int)Math.Ceiling(cushion / gain)) : null;
    }
}
