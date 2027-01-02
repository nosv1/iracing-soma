namespace Soma;

/// <summary>The flag on the pit wall: the session's, broadest first.</summary>
internal enum PitWallFlag
{
    Green,
    Caution,
    White,
    Checkered,
    Other,
}

/// <summary>Where a car is, as the pit wall shows it (its numbers are the page's).</summary>
internal enum PitWallCarState
{
    OnTrack = 0,
    PitRoad = 1,
    InStall = 2,
    OffTrack = 3,
    NotInWorld = 4,
}

/// <summary>The weather at a moment. <paramref name="Wetness"/>: iRacing's TrackWetness, 0 unknown, 1 dry to 7 flooded;
/// <paramref name="Precip"/>: iRacing's Precipitation, 0 to 1. The temperatures are null when the frame lacks them.</summary>
internal sealed record PitWallWeather(double? TrackC, double? AirC, int Wetness, double? Precip);

/// <summary>The plan as Soma would set the next stop now: its strategy's name, the lap he boxes by, the fuel and tyres the box
/// call would set (<see cref="BoxAheadWatch.ServiceFor"/>). The lap and the service are null when no stop is due.</summary>
internal sealed record PitWallPlan(string Name, int? NextStopLap, double? FillL, bool? Tyres);

/// <summary>The fuel window (<see cref="FuelWindowWatch"/>): boxing at the end of a lap from <paramref name="OpenLap"/> to
/// <paramref name="CloseLap"/> needs no more stops. Open now when his lap's end is past the open lap.</summary>
internal sealed record PitWallWindow(int OpenLap, int CloseLap);

/// <summary>Him at a moment. <paramref name="Pos"/>: over every class; <paramref name="ClassPos"/>: in his class (Soma's
/// order on track in a race). <paramref name="Lap"/>: laps done.</summary>
internal sealed record PitWallMe(int Pos, int ClassPos, int Lap, int? Incidents)
{
    public double? FuelL { get; init; }
    public double? BurnL { get; init; }
    public double? LapsOfFuel { get; init; }

    /// <summary>The fuel in the car at his green burn a minute (<see cref="FuelWatch.LitresPerMinute"/>), seconds.</summary>
    public double? FuelTimeS { get; init; }

    /// <summary>The laps he can box early over the race without adding a stop ("box up to 9 laps early").</summary>
    public int? SpareLaps { get; init; }

    /// <summary>The stint line as the Ask tab says it ("38 minutes to your stop").</summary>
    public string? Stint { get; init; }
    public PitWallPlan? Plan { get; init; }
    public PitWallWindow? Window { get; init; }

    /// <summary>Where he'd come out boxing now: Soma doesn't work it out yet (<see cref="PitWindow"/> isn't wired live).</summary>
    public int? PitNowPos { get; init; }

    /// <summary>His iRating change finishing in his place now, an estimate (races only).</summary>
    public double? IrDelta { get; init; }

    /// <summary>His own flag now: "black" (a penalty to serve) or "meatball" (damage to repair), iRacing's SessionFlags bits as
    /// <see cref="PenaltyWatch"/> reads them; null with neither.</summary>
    public string? CarFlag { get; init; }
}

/// <summary>A car at a moment. <paramref name="Pos"/> and <paramref name="ClassPos"/>: 0, no place, for a car missing from the frame
/// (it left the server). <paramref name="GapToMeS"/>: + = ahead of him on the road, the nearer way round, as iRacing's relative
/// (<see cref="Gaps.RoadS"/>); <paramref name="RaceGapS"/>: + = ahead of him in the race, laps included (<see cref="Gaps.LiveS"/>, as
/// the gap calls); both 0 for him. <paramref name="TypicalS"/>: Soma's pace window.</summary>
internal sealed record PitWallCar(int Idx, int Pos, int ClassPos, int LapsDone, double? LapPct, double? GapToMeS, double? LastLapS,
    double? BestLapS, double? TypicalS, int Stops, PitWallCarState State, double? RaceGapS);

/// <summary>Soma's guess at a car's next stop (<see cref="CarPitsWatch.NextStopOf"/>).</summary>
internal sealed record PitWallNext(int Idx, int Lap, bool Sure);

/// <summary>A stop that happened, as <see cref="CarPitsWatch"/> kept it: in at, its laps done as it left, seconds stood still,
/// what it was.</summary>
internal sealed record PitWallStopSeen(int Idx, double InAtS, int Lap, double StoppedS, StopKind Kind);

/// <summary>What Soma knew at one moment of a session (the pit wall, his design 12-30: "what Soma thought against what
/// happened"). Only numbers Soma already works out; null where it has none.</summary>
internal sealed record PitWallSnapshot(double T, PitWallFlag Flag, int? LapsLeft, double? TimeLeftS, PitWallWeather Weather, PitWallMe? Me,
    IReadOnlyList<PitWallCar> Cars, IReadOnlyList<PitWallNext> Predicted);

/// <summary>Reads Soma's numbers off the session and the player into a <see cref="PitWallSnapshot"/>. Pure.</summary>
internal static class PitWall
{
    public static PitWallSnapshot Snapshot(Session session, Player player, WeatherSample? weather, IReadOnlyDictionary<int, int> stops)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(stops);
        Car? me = session.PlayerCar;
        List<PitWallCar> cars = [.. AllCars(session).Select(c => CarOf(session, player, me, c, stops.GetValueOrDefault(c.Idx)))];
        return new PitWallSnapshot(session.SessionTime, FlagOf(session), session.HisLapsLeft,
            session.DurationType == DurationType.Timed ? Math.Max(0, session.SessionTimeRemain) : null,
            new PitWallWeather(weather?.TrackC, weather?.AirC, session.TrackWetness, session.Precipitation >= 0 ? session.Precipitation : null),
            me is null ? null : MeOf(session, player, me), cars, Predicted(session, player));
    }

    /// <summary>Every car in the session, placed or not, but the pace car; by its index.</summary>
    public static IEnumerable<Car> AllCars(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Cars.Values.Concat(session.Unplaced.Values.Where(u => !session.Cars.ContainsKey(u.Idx)))
            .Where(c => c.ClassId != Car.NoClass).OrderBy(c => c.Idx).Take(IrsdkVars.CarSlots);
    }

    public static PitWallFlag FlagOf(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Flags.HasFlag(SessionFlags.Checkered) || session.LeaderFinished)
        {
            return PitWallFlag.Checkered;
        }
        if (session.CautionOut)
        {
            return PitWallFlag.Caution;
        }
        if (session.Flags.HasFlag(SessionFlags.White))
        {
            return PitWallFlag.White;
        }
        return session.State == SessionState.Racing ? PitWallFlag.Green : PitWallFlag.Other;
    }

    private static PitWallMe MeOf(Session session, Player player, Car me)
    {
        int done = Math.Max(0, me.EventLapsCompleted);
        double? burnPerMinute = player.Fuel.LitresPerMinute;
        bool fuel = session.FuelLevelL >= 0;
        var now = new PitWallMe(PosOf(me), me.Position, done, session.PlayerIncidents >= 0 ? session.PlayerIncidents : null)
        {
            FuelL = fuel ? session.FuelLevelL : null,
            BurnL = player.Fuel.LitresPerLap,
            LapsOfFuel = player.Fuel.Now(session)?.LapsOfFuel,
            FuelTimeS = fuel && burnPerMinute is > 0 and { } perMinute ? session.FuelLevelL / perMinute * 60 : null,
            Stint = player.Fuel.StintNow(session)?.ToSpeech(),
            IrDelta = session.IsRace && me.Position > 0 ? PassWatch.IRatingAt(session, me.Position) : null,
            CarFlag = session.Flags.HasFlag(SessionFlags.Black) ? "black" : session.Flags.HasFlag(SessionFlags.Meatball) ? "meatball" : null,
        };
        return session.IsRace && !session.LeaderFinished ? WithStops(session, player, me, now) : now;
    }

    /// <summary>The window, the spare and the plan, as the fuel window and the box call count them.</summary>
    private static PitWallMe WithStops(Session session, Player player, Car me, PitWallMe now)
    {
        int done = Math.Max(0, me.EventLapsCompleted);
        StintCounts? worst = player.WindowCounts(session).Worst;
        (int Stops, int Spare)? pot = worst is { TankLaps: > 0 } counts ? FuelWindowWatch.Pot(counts) : null;
        int? close = pot is null || worst is null ? null : done + worst.FuelLaps;
        PitPlan? service = close is null ? null : player.ServiceShown; // Soma's own number, as set (01-01, his)
        return now with
        {
            SpareLaps = pot?.Spare,
            Window = close is { } c && pot is { } p ? new PitWallWindow(c - p.Spare, c) : null,
            Plan = new PitWallPlan(RacePlanFact.NameOf(player.BoxAhead.Strategy), close, service?.Litres, service?.Tyres),
        };
    }

    /// <summary>Over every class: Soma's order on track in a race, iRacing's otherwise.</summary>
    private static int PosOf(Car car) => car.OverallPosition > 0 ? car.OverallPosition : car.OfficialPosition;

    private static PitWallCar CarOf(Session session, Player player, Car? me, Car car, int stops)
    {
        bool here = car.InFrame(session);
        int num = session.SessionNum;
        bool both = me is not null && here && me.InFrame(session);
        double? road = !both ? null : car.Idx == me!.Idx ? 0 : Gaps.RoadS(session, car, me);
        double? race = !both ? null : car.Idx == me!.Idx ? 0 : GapS(session, me, car);
        // A car missing from the frame (it left the server) keeps the place it had in the session; iRacing has none for it now,
        // so neither does the wall (12-30: Carroll still P5, marked OUT, beside McGrath's P5).
        return new PitWallCar(car.Idx, here ? PosOf(car) : 0, here ? car.Position : 0, Math.Max(0, car.EventLapsCompleted), here && car.LapDist >= 0 ? car.LapDist : null,
            road, CarSaid.LastLapS(car, num), car.BestLap(num)?.LapTimeS, player.PaceWindow.TypicalS(car, num), stops, StateOf(session, car), race);
    }

    /// <summary>+ = <paramref name="car"/> ahead of him in the race.</summary>
    private static double? GapS(Session session, Car me, Car car)
    {
        if (me.LapDist < 0 || car.LapDist < 0)
        {
            return null;
        }
        return car.RaceDistance >= me.RaceDistance ? Gaps.LiveS(session, car, me) : -Gaps.LiveS(session, me, car);
    }

    public static PitWallCarState StateOf(Session session, Car car)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(car);
        return !car.InFrame(session) || car.TrackSurface == TrackSurface.NotInWorld ? PitWallCarState.NotInWorld
            : car.TrackSurface == TrackSurface.InPitStall ? PitWallCarState.InStall
            : car.OnPitRoad || car.TrackSurface == TrackSurface.ApproachingPits ? PitWallCarState.PitRoad
            : car.TrackSurface == TrackSurface.OffTrack ? PitWallCarState.OffTrack
            : PitWallCarState.OnTrack;
    }

    private static List<PitWallNext> Predicted(Session session, Player player)
    {
        double? perLap = player.Fuel.LitresPerLap;
        return [.. session.Cars.Values.OrderBy(c => c.Idx).Take(IrsdkVars.CarSlots)
            .Select(c => player.CarPits.NextStopOf(session, c, perLap) is { } next ? new PitWallNext(c.Idx, next.Lap, next.Sure) : null)
            .OfType<PitWallNext>()];
    }
}

/// <summary>Every stop <see cref="CarPitsWatch"/> keeps, as it keeps it (it holds only each car's last one): a new last stop is a
/// new stop. Rule 3: <see cref="MaxStops"/>.</summary>
internal sealed class PitWallStops
{
    public const int MaxStops = 2048;

    private readonly Dictionary<int, CarLastStop> _last = [];
    private readonly Dictionary<int, int> _counts = [];
    private readonly List<PitWallStopSeen> _seen = [];

    /// <summary>Stops so far by car.</summary>
    public IReadOnlyDictionary<int, int> Counts => _counts;

    public IReadOnlyList<PitWallStopSeen> Seen => _seen;

    public void Update(Session session, Player player)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(player);
        foreach (Car car in PitWall.AllCars(session))
        {
            if (player.CarPits.LastStopOf(car.Idx) is not { } stop || ReferenceEquals(_last.GetValueOrDefault(car.Idx), stop)
                || _seen.Count >= MaxStops)
            {
                continue;
            }
            _last[car.Idx] = stop;
            _counts[car.Idx] = _counts.GetValueOrDefault(car.Idx) + 1;
            _seen.Add(new PitWallStopSeen(car.Idx, stop.InAtS, stop.Laps, stop.StoppedS, stop.Kind));
        }
    }
}

/// <summary>One session of a recording on the pit wall: a snapshot each whole second of session time (a frame missing for a
/// while repeats the one after it, so frame i is at <see cref="StartS"/> rounded up, + i). A race runs from its start, the formation
/// lap in it (12-31, his, Motegi: "it's saying theres no data during pre-race formation lap"), to his checkered (his, 12-30: "chop it
/// there"), or the session's end; practice and qualifying run whole.</summary>
internal sealed class PitWallSpan(int sessionNum)
{
    /// <summary>Rule 3: a day of seconds.</summary>
    public const int MaxFrames = 86_400;

    private readonly List<PitWallSnapshot> _frames = [];
    private double _nextT;

    public int SessionNum { get; } = sessionNum;
    public double? StartS { get; private set; }
    public double? EndS { get; private set; }
    public double? GreenS { get; private set; }
    public double? CheckeredS { get; private set; }

    /// <summary>The session is over (or its frames are capped): nothing more to read.</summary>
    public bool Done { get; private set; }

    /// <summary>The latest session YAML seen in the session; null before it.</summary>
    public SessionInfo? Info { get; private set; }

    /// <summary>The session as of its latest frame (the names are read from it as the calls say them); null before it.</summary>
    public Session? Last { get; private set; }
    public SessionType Type { get; private set; }

    /// <summary>Session seconds read so far, from its start; 0 before it.</summary>
    public double ReadS { get; private set; }

    /// <summary>The session's length when it has one (a timed race); null otherwise.</summary>
    public double? LengthS { get; private set; }

    public IReadOnlyList<PitWallSnapshot> Frames => _frames;
    public PitWallStops Stops { get; } = new();

    /// <summary>His inputs over the span, a tenth of a second apart.</summary>
    public PitWallInputs Inputs { get; } = new();

    /// <summary>After each frame is handled.</summary>
    public void Update(Frame frame, Session session, Player player)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(player);
        if (Done)
        {
            return;
        }
        if (session.SessionNum != SessionNum)
        {
            Done = StartS is not null;
            return;
        }
        (Info, Type, Last) = (session.Info, session.SessionType, session);
        LengthS = session.DurationType == DurationType.Timed && session.SessionTimeTotal is > 0 and < MaxFrames ? session.SessionTimeTotal : null;
        double t = session.SessionTime;
        if (StartS is null)
        {
            Begin(t);
        }
        if (session.IsRace && GreenS is null && session.State >= SessionState.Racing)
        {
            GreenS = t;
        }
        Stops.Update(session, player);
        bool hisFlag = session.IsRace && session.LeaderFinished && session.PlayerCar is { NewLapDetected: true };
        if (!session.IsRace && CheckeredS is null && (session.Flags.HasFlag(SessionFlags.Checkered) || session.State >= SessionState.Checkered))
        {
            CheckeredS = t;
        }
        Sample(session, player, frame.Weather);
        Inputs.Add(frame);
        (EndS, ReadS) = (t, t - StartS!.Value);
        if (hisFlag || _frames.Count >= MaxFrames)
        {
            CheckeredS = hisFlag ? t : CheckeredS;
            Done = true;
        }
    }

    /// <summary>The span starts at the session's first frame, whatever the session.</summary>
    private void Begin(double t)
    {
        if (!double.IsFinite(t) || t < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(t), t, "a session time is a finite count of seconds");
        }
        StartS = t;
        _nextT = Math.Ceiling(t);
    }

    private void Sample(Session session, Player player, WeatherSample? weather)
    {
        double t = session.SessionTime;
        if (t < _nextT)
        {
            return;
        }
        PitWallSnapshot snap = PitWall.Snapshot(session, player, weather, Stops.Counts);
        for (int i = 0; i < MaxFrames && _nextT <= t && _frames.Count < MaxFrames; i++)
        {
            _frames.Add(snap with { T = _nextT });
            _nextT++;
        }
    }
}
