namespace Soma;

/// <summary>Where the car he'd meet is as he joins the track.</summary>
internal enum PitOutPlace
{
    /// <summary>There with him.</summary>
    Level,
    Behind,
    Ahead,
}

/// <summary>Cars on track reaching the first turn as he does, coming out of the pits (his, 12-24: "hey, 2 cars are about to
/// reach turn 1 right when you get there"). The spotter's, from clips rendered ahead.</summary>
/// <paramref name="TurnOne"/>: the turn is the lap's first; else it's said as "the first turn".
internal sealed record PitOutFact(int Cars, PitOutPlace Place, bool TurnOne) : EventFact
{
    public override string ToSpeech() => PitOutPhrases.Of(Cars, Place, TurnOne);
}

/// <summary>Nobody at the first turn with him. The engineer's, not the spotter's (his, 12-24: when the spotter talks "means
/// there's danger"). Placeholder wording.</summary>
internal sealed record PitClearFact : EventFact
{
    public override string ToSpeech() => "Pit exit clear";
}

/// <summary>Every phrase the call uses, each rendered once per voice and kept.</summary>
internal static class PitOutPhrases
{
    public static string Of(int cars, PitOutPlace place, bool turnOne)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cars, 1);
        string turn = turnOne ? "turn 1" : "the first turn";
        if (cars > 1)
        {
            return $"{Math.Min(cars, PitExitPhrases.MaxCars)} cars coming, at {turn} with you";
        }
        return place switch
        {
            PitOutPlace.Level => $"Car coming, at {turn} with you",
            PitOutPlace.Behind => $"Car coming, just behind you at {turn}",
            PitOutPlace.Ahead => $"Car coming, just ahead of you at {turn}",
            _ => throw new ArgumentOutOfRangeException(nameof(place), place, "unknown place"),
        };
    }

    public static IEnumerable<string> All() => On(turnOne: true).Concat(On(turnOne: false));

    private static IEnumerable<string> On(bool turnOne) =>
        Enum.GetValues<PitOutPlace>().Select(place => Of(1, place, turnOne))
            .Concat(Enumerable.Range(2, PitExitPhrases.MaxCars - 1).Select(cars => Of(cars, PitOutPlace.Level, turnOne)));
}

/// <summary>
/// He's leaving the pits and cars on track will be at the first turn when he is (his design, 12-24; road courses, as
/// <see cref="PitExitWatch"/>, and to the same place on the road). Said once a stop, from <see cref="LeadS"/> before pit
/// exit until he's at the turn. His time: pit road at the limit, then what cars leaving here take. Theirs: iRacing's
/// estimated clock, at their own lap. Nobody there, the engineer says so (<see cref="PitClearFact"/>): from
/// <see cref="ClearAheadS"/> earlier, before "Cold tyres", when nobody is close to it either; else once it's decided. A car
/// that turns up after that is still the spotter's to call. Cars just out of the pits themselves aren't coming at him
/// (Monza, 12-18: two of the four at the turn with him). Not in lone qualifying (the others aren't on his track) nor under a caution.
/// </summary>
internal sealed class PitOutWatch
{
    /// <summary>Claude's numbers, 12-24; set on the page.</summary>
    public const double DefaultWithinS = 2, DefaultLeadS = 3;

    /// <summary>A car this much in front of him at the turn has gone.</summary>
    public const double AheadS = 1;

    /// <summary>"Clear" comes this much before the spotter would speak, if nobody is within this much of being called.</summary>
    public const double ClearAheadS = 2, ClearSpareS = 1;

    /// <summary>Rule 3: cars looked at, and readings of the clock at the turn kept.</summary>
    private const int MaxCars = 64, MaxReadings = 32;

    /// <summary>A car this close before the turn, in laps, reads the clock there.</summary>
    private const double AtTurnLap = 0.003;

    private const double MovingMps = 2;

    /// <summary>A typical lap further than this from its class's, as a share, isn't how fast the car is going now.</summary>
    private const double FarOffLap = 0.15;

    /// <summary>This much longer to the turn than cars take: he has stopped or gone off, and the spotter's own calls take over.</summary>
    private const double LateS = 3;

    public double WithinS { get; set; } = DefaultWithinS;

    public double LeadS { get; set; } = DefaultLeadS;

    private readonly Queue<double> _clockAtTurn = [];
    private double _turn = -1;
    private double? _leftAt;
    private bool _onPitRoad, _said, _clearSaid;

    /// <summary>He has left the pits and is past the first turn, for the frame it happens on: the engineer's cue.</summary>
    public bool JustOut { get; private set; }

    public EventFact? Update(Session session, PitExitSpot? spot)
    {
        ArgumentNullException.ThrowIfNull(session);
        JustOut = false;
        if (spot is not { } here || session.PlayerCar is not { LapDist: >= 0 } me || !session.PlayerInCar
            || (session.IsRace && session.BeforeStart) || session.Events.OfType<SessionChanged>().Any())
        {
            (_leftAt, _onPitRoad, _said, _clearSaid) = (null, false, false, false);
            return null;
        }
        ReadClock(session, here);
        if (HisS(session, me, here) is not { } his || _said || session.CautionOut || session.SessionType == SessionType.LoneQualify)
        {
            return null;
        }
        double[] near = [.. session.Cars.Values.Concat(session.Unplaced.Where(c => !JustLeft(c, here))).Where(c => c.Idx != me.Idx && !c.OnOutLap && OnTrack(session, c)).Take(MaxCars)
            .Select(c => TheirS(session, c, here) - his).OfType<double>().Where(d => d >= -AheadS - ClearSpareS && d <= WithinS + ClearSpareS)];
        double[] meets = [.. near.Where(d => d >= -AheadS && d <= WithinS)];
        bool early = his - here.CarS > LeadS;
        if (early || meets.Length == 0)
        {
            bool clear = !_clearSaid && me.OnPitRoad && (early ? near.Length == 0 : meets.Length == 0);
            _clearSaid |= clear;
            return clear ? new PitClearFact() : null;
        }
        _said = true;
        double nearest = meets.MinBy(Math.Abs);
        PitOutPlace place = Math.Abs(nearest) < PitExitWatch.BesideS ? PitOutPlace.Level : nearest > 0 ? PitOutPlace.Behind : PitOutPlace.Ahead;
        return new PitOutFact(meets.Length, place, here.TurnOne);
    }

    /// <summary>Between pit exit and the turn: with no history of the car, taken as out of the pits itself (Ricard's open
    /// qualifying, 12-22). One coming down the track was seen before it got there.</summary>
    private static bool JustLeft(Car car, PitExitSpot spot) =>
        LapClock.Ahead(spot.Exit, car.LapDist) <= LapClock.Ahead(spot.Exit, spot.Turn);

    private static bool OnTrack(Session session, Car car) =>
        car.InFrame(session) && car is { OnPitRoad: false, LapDist: >= 0, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack };

    /// <summary>His seconds to the turn, from <see cref="ClearAheadS"/> before the spotter's <see cref="LeadS"/>; null when he isn't on his way out.</summary>
    private double? HisS(Session session, Car me, PitExitSpot spot)
    {
        if (me.OnPitRoad)
        {
            (_onPitRoad, _leftAt) = (true, null);
            _said &= me.TrackSurface != TrackSurface.InPitStall;
            _clearSaid &= me.TrackSurface != TrackSurface.InPitStall;
            double toExitM = LapClock.Ahead(me.LapDist, spot.Exit) * session.TrackLengthM;
            bool pastBox = me.TrackSurface != TrackSurface.InPitStall && session.Info is { PitStallPct: >= 0 } info
                && LapClock.Ahead(info.PitStallPct, me.LapDist) <= LapClock.Ahead(info.PitStallPct, spot.Exit);
            return pastBox && me.LapsPerS * session.TrackLengthM is >= MovingMps and { } speed
                && PitExitWatch.DriveS(toExitM, speed, spot.LimitMps) is { } toExit && toExit <= LeadS + ClearAheadS
                ? toExit + spot.CarS
                : null;
        }
        if (_onPitRoad)
        {
            (_onPitRoad, _leftAt) = (false, session.SessionTime);
        }
        if (_leftAt is not { } left)
        {
            return null;
        }
        if (LapClock.Ahead(spot.Exit, me.LapDist) is < 0.5 and { } gone && gone >= LapClock.Ahead(spot.Exit, spot.Turn))
        {
            (_leftAt, _said, _clearSaid, JustOut) = (null, false, false, true);
            return null;
        }
        double toTurn = spot.CarS - (session.SessionTime - left);
        return toTurn < -LateS ? null : Math.Max(0, toTurn);
    }

    /// <summary>iRacing's estimated clock at the turn, as a share of the lap, from cars passing it; a moved turn starts over.</summary>
    private void ReadClock(Session session, PitExitSpot spot)
    {
        if (Math.Abs(spot.Turn - _turn) > AtTurnLap)
        {
            _clockAtTurn.Clear();
            _turn = spot.Turn;
        }
        foreach (Car car in session.Cars.Values.Where(c => OnTrack(session, c) && LapClock.Ahead(c.LapDist, _turn) <= AtTurnLap).Take(MaxCars))
        {
            if (Gaps.ClockShare(session, car) is { } share)
            {
                if (_clockAtTurn.Count >= MaxReadings)
                {
                    _clockAtTurn.Dequeue();
                }
                _clockAtTurn.Enqueue(share);
            }
        }
    }

    /// <summary>A car's typical lap, or its class's when that's far off it: a practice car's only lap can be one it crawled round
    /// (the Glen, 12-20).</summary>
    private static double? LapS(Session session, Car car)
    {
        double? typical = session.PaceWindow.TypicalS(car, session.SessionNum), usual = session.ClassLapS(car) ?? session.Info?.EstLapTimeS;
        return typical is { } t && !(usual is > 0 and { } u && Math.Abs(t - u) > u * FarOffLap) ? t : usual;
    }

    /// <summary>A car's seconds to the turn at its own lap; null when it's past it (over half a lap to go) or has no lap.</summary>
    private double? TheirS(Session session, Car car, PitExitSpot spot)
    {
        double laps = LapClock.Ahead(car.LapDist, spot.Turn);
        if (LapS(session, car) is not (> 0 and { } lap))
        {
            return null;
        }
        if (laps >= 0.5)
        {
            return -(1 - laps) * lap;
        }
        return lap * (_clockAtTurn.Count > 0 && Gaps.ClockShare(session, car) is { } share
            ? LapClock.Ahead(share, PitLane.Median(_clockAtTurn))
            : laps);
    }
}
