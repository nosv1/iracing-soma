namespace Soma;

/// <summary>
/// Where the pace car is, on ovals, while he's catching the pack (his, 12-25: "as it goes through the different turns, and while I'm
/// not in the pack, it should say, oh, it's on turn 2 ... up until I get to the pack"). Said as it comes to each turn and straight
/// (<see cref="OvalPlaces"/>), from its rolling until he's in line behind it. Quiet on pit road, where the leave count tells him.
/// </summary>
internal sealed class PaceCarWatch
{
    /// <summary>Claude's default: short tracks go by every 3 to 5 s.</summary>
    public const double DefaultApartS = 6;

    /// <summary>In the pack: every car in the line from him up to the pace car this close to the next (his, 12-28).</summary>
    public const double DefaultPackGapM = 150;

    /// <summary>In the pack: no quicker than this times the pace car (115 km/h at Michigan, up to 147 in line, 200 catching it).</summary>
    public const double DefaultPackSpeed = 1.3;

    /// <summary>In line this long before it counts, so a crash he slows for isn't the pack.</summary>
    private const double PackHoldS = 2;

    /// <summary>Out of it again: this much further or quicker than what made him in it (the line stretches and closes up).</summary>
    private const double LostGap = 2, LostSpeed = 1.2;

    /// <summary>The pace car's speed is read over this long; its position moves in steps.</summary>
    private const double SpeedOverS = 1;

    public double ApartS { get; set; } = DefaultApartS;
    public double PackGapM { get; set; } = DefaultPackGapM;
    public double PackSpeed { get; set; } = DefaultPackSpeed;

    /// <summary>In line behind the pace car: an unbroken line of cars from him up to it.</summary>
    public bool InPack { get; private set; }

    private double? _prev;
    private double? _slowSince;
    private double _saidAt;
    private (double Time, double Dist)? _from;
    private double? _paceMs;

    public PaceCarAtFact? Update(Session session, IReadOnlyList<OvalPlace> places)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(places);
        if (!session.IsRace || session.Info?.Weekend.IsOval != true || session.State != SessionState.Racing || !session.CautionOut
            || session.PaceCarOnPitRoad != false || session.PaceCarLapDist is not { } dist || session.Events.OfType<SessionChanged>().Any())
        {
            (InPack, _prev, _slowSince, _from, _paceMs) = (false, null, null, null, null);
            return null;
        }
        if (_prev is not { } before)
        {
            (_prev, _saidAt) = (dist, session.SessionTime); // "Pace car is rolling" has just been said
            return null;
        }
        _prev = dist;
        TrackSpeed(session, dist);
        UpdatePack(session, dist);
        if (InPack || session.PlayerOnPitRoad || !session.PlayerInCar || session.SessionTime - _saidAt < ApartS
            || places.LastOrDefault(p => Ahead(before, p.Pct) is > 0 and var to && to <= Ahead(before, dist)) is not { } place
            || Ahead(before, dist) > 0.5) // it doesn't go backwards: a jump
        {
            return null;
        }
        _saidAt = session.SessionTime;
        return new PaceCarAtFact(place.Spot);
    }

    /// <summary>How far round the lap <paramref name="to"/> is from <paramref name="from"/>, 0–1.</summary>
    private static double Ahead(double from, double to) => (((to - from) % 1) + 1) % 1;

    private void TrackSpeed(Session session, double dist)
    {
        if (_from is not { } from)
        {
            _from = (session.SessionTime, dist);
            return;
        }
        double seconds = session.SessionTime - from.Time;
        if (seconds >= SpeedOverS)
        {
            _paceMs = Ahead(from.Dist, dist) * session.TrackLengthM / seconds;
            _from = (session.SessionTime, dist);
        }
    }

    private void UpdatePack(Session session, double paceDist)
    {
        if (session.PlayerOnPitRoad || session.PlayerCar is not { LapDist: >= 0 } me || _paceMs is not { } pace || pace <= 0)
        {
            (InPack, _slowSince) = (false, null);
            return;
        }
        double gapM = WidestLinkM(session, me, paceDist);
        if (InPack)
        {
            InPack = gapM <= PackGapM * LostGap && session.SpeedMs <= pace * PackSpeed * LostSpeed;
            _slowSince = null;
            return;
        }
        bool inLine = gapM <= PackGapM && session.SpeedMs <= pace * PackSpeed;
        _slowSince = inLine ? _slowSince ?? session.SessionTime : null;
        InPack = _slowSince is { } since && session.SessionTime - since >= PackHoldS;
    }

    /// <summary>The widest gap in the line from him up to the pace car, metres (his, 12-28: "as soon as it's all one clump"). Not just
    /// the car ahead: 12-09 Pocono, 3369 s, he was 108 m behind a car slowing for the caution with the pace car 3,354 m on.</summary>
    private static double WidestLinkM(Session session, Car me, double paceDist)
    {
        double toPace = Ahead(me.LapDist, paceDist);
        IEnumerable<double> line = session.Cars.Values
            .Where(c => c.Idx != me.Idx && c.TrackSurface == TrackSurface.OnTrack && !c.OnPitRoad && c.LapDist >= 0).Take(IrsdkVars.CarSlots)
            .Select(c => Ahead(me.LapDist, c.LapDist)).Where(d => d < toPace).Order().Append(toPace);
        double at = 0, widest = 0;
        foreach (double d in line)
        {
            widest = Math.Max(widest, d - at);
            at = d;
        }
        return widest * session.TrackLengthM;
    }
}

/// <summary>Get ready for the green, on ovals (his, 12-25: "a get ready call would tell me, hey, get ready. And that would be my trigger
/// to put it in second gear, instead of having it be car specific"): iRacing's green-held flag, as the pace car comes to turn 4. Over 18
/// starts and restarts it came 13 to 15 s before the green at Michigan and Nashville, 24 to 25 s at Talladega.</summary>
internal sealed class GetReadyWatch
{
    private bool _held;

    public GetReadyFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool was = _held;
        _held = session.GreenHeld;
        return _held && !was && session.IsRace && session.PlayerInCar && session.Info?.Weekend.IsOval == true ? new GetReadyFact() : null;
    }
}
