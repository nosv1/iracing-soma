namespace Soma;

/// <summary>What is said about a car pitting around him, in the order it can come.</summary>
internal enum CarPitsMoment
{
    /// <summary>It has gone in, and comes out near him if it only takes fuel.</summary>
    Entered,

    /// <summary>Still stopped with its fuel done, after <see cref="Entered"/>: not out near him now, on newer tyres than his.</summary>
    TakingTyres,

    /// <summary>Still stopped with its fuel done, and four tyres bring it out near him.</summary>
    TyresNearHim,

    /// <summary>Done in its box, near him.</summary>
    Leaving,
}

/// <summary>What a stop was, from its length against the fuel it needed (his, 12-24).</summary>
internal enum StopKind
{
    /// <summary>Between fuel and four tyres, longer than both, or under a rule that hides it: not named.</summary>
    Unknown,
    FuelOnly,
    FourTyres,

    /// <summary>Less than the fuel to the flag.</summary>
    StopsAgain,
}

/// <summary>A car's last stop this race (his, 12-28: "every car keeps that information"): its laps done as it left, his own as
/// it went in (Pocono, 12-09: a car in with him that stood two minutes left a lap after him), and what the stop was, guessed as
/// the leaving call guesses it.</summary>
internal sealed record CarLastStop(int Laps, int HisLaps, StopKind Kind)
{
    /// <summary>When it drove onto pit road, session seconds (the pit wall's list of stops, 12-30).</summary>
    public double InAtS { get; init; }

    /// <summary>Seconds it stood still on pit road.</summary>
    public double StoppedS { get; init; }
}

/// <summary>When a car on pit road will be at pit exit: the session time, and that place in race distance on the lap's
/// clock. Kept with the call so its gap is worked out again as it's said.</summary>
internal sealed record CarExit(double AtS, double RaceLaps, double OutLapShare)
{
    /// <summary>Seconds he gets there after the car does (+ = it comes out ahead of him); null without him on track or a lap
    /// of his. His part: iRacing's estimated clock at his typical lap, the rest of an out lap slower.</summary>
    public double? AheadOfHimS(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PlayerCar is not { OnPitRoad: false, LapDist: >= 0 } me
            || (session.PaceWindow.TypicalS(me, session.SessionNum) ?? session.ClassLapS(me) ?? session.Info?.EstLapTimeS) is not (> 0 and { } lapS))
        {
            return null;
        }
        double at = Gaps.ClockShare(session, me) is { } share ? Math.Clamp(share, 0, 1) : me.LapDist;
        double toGo = RaceLaps - me.EventLapsCompleted - at;
        double slow = me.OnOutLap && toGo > 0 ? Math.Min(toGo, 1 - at) * OutLapShare : 0;
        return session.SessionTime + ((toGo + slow) * lapS) - AtS;
    }
}

/// <summary>A car of his class pitting that comes out around him (his design, 12-24): push now or not. His words for the
/// first two; the rest are placeholders. <paramref name="AheadS"/>: + = it comes out ahead of him.
/// <paramref name="TyresHidden"/>: tyres go on with the fuel here and take no longer, so nothing is said of them.</summary>
internal sealed record CarPitsFact(CarPitsMoment Moment, int CarIdx, int Position, double AheadS, StopKind Stop, CarExit Exit,
    bool TyresHidden = false) : EventFact
{
    /// <summary>This long after it was to be out, a call still waiting for its moment isn't worth saying: he can see.</summary>
    public const double StaleAfterS = 5;

    public override string ToSpeech()
    {
        string who = Who(Position);
        return Moment switch
        {
            CarPitsMoment.Entered => $"{who} has entered pits. He will exit {Where()}{(TyresHidden ? "" : " if he doesn't take tires")}",
            CarPitsMoment.TakingTyres => $"{who} is taking tires, we'll keep an eye on him",
            CarPitsMoment.TyresNearHim => $"{who} is taking tires. He will exit {Where()}",
            CarPitsMoment.Leaving => $"{who} is leaving his box. He will exit {Where()}{Did()}",
            _ => throw new InvalidOperationException($"unknown moment {Moment}"),
        };
    }

    private string Where()
    {
        int s = (int)Math.Round(Math.Abs(AheadS), MidpointRounding.AwayFromZero);
        return s == 0 ? "right with you" : $"{(s == 1 ? "1 second" : $"{s} seconds")} {(AheadS > 0 ? "ahead of" : "behind")} you";
    }

    private string Did() => Stop switch
    {
        StopKind.FuelOnly => ", no new tires",
        StopKind.FourTyres => ", on fresh tires",
        StopKind.StopsAgain => ", and he stops again",
        _ => "",
    };
}

/// <summary>His own stop as it happens, for what the same takes another car: how fast fuel goes in and the seconds around it
/// (<see cref="FuelStop"/>), from the level rising in the box; no history needed. Whether it took tyres.</summary>
internal sealed class OwnStopWatch
{
    /// <summary>Less than this isn't enough fuel to time.</summary>
    private const double MinLitres = 5;

    /// <summary>The level moves by less than this without a fill, litres.</summary>
    private const double RisingL = 0.005;

    /// <summary>Halted to fuel, and fuel to moving off, when something else filled it (tyres, repairs, a wait): about what his
    /// fuel-only stops took. Either one longer than <see cref="MostS"/> did (Glen, 12-20: 210 s on a 25 L fill).</summary>
    private const double UsualS = 1, MostS = 3;

    private readonly TyreSetWatch _sets = new();
    private double _level = -1;
    private double? _stoppedAt, _fuelFrom, _fuelTo;
    private double _fromL, _toL;
    private bool _tyresNow, _repair;

    /// <summary>He has made a service stop this session.</summary>
    public bool Made { get; private set; }

    /// <summary>His latest service stop put tyres on.</summary>
    public bool TookTyres { get; private set; }

    /// <summary>Litres a second into his car; null until a stop has shown it.</summary>
    public double? LitresPerS { get; private set; }

    /// <summary>Stopped before the fuel starts and after it ends, seconds.</summary>
    public double FixedS { get; private set; }

    public void Reset() => (Made, TookTyres, LitresPerS, FixedS, _stoppedAt, _fuelFrom, _level) = (false, false, null, 0, null, null, -1);

    public void Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool set = _sets.Update(session);
        double before = _level;
        _level = session.FuelLevelL;
        bool stopped = session.InPitStall && session.SpeedMs < CarPitsWatch.StoppedMps;
        if (!stopped && !session.InPitStall)
        {
            Close(session.SessionTime);
            return;
        }
        if (stopped && _stoppedAt is null)
        {
            (_stoppedAt, _fuelFrom, _fuelTo, _tyresNow, _repair) = (session.SessionTime, null, null, false, false);
        }
        _tyresNow |= set;
        _repair |= session.PitRepairLeftS > 0;
        if (_stoppedAt is not null && before >= 0 && _level > before + RisingL)
        {
            if (_fuelFrom is null)
            {
                (_fuelFrom, _fromL) = (session.SessionTime, before);
            }
            (_fuelTo, _toL) = (session.SessionTime, _level);
        }
    }

    /// <summary>He's out of the stall: a stop long enough to be a service counts, its fuel timed when it took some.</summary>
    private void Close(double nowS)
    {
        if (_stoppedAt is not { } from)
        {
            return;
        }
        _stoppedAt = null;
        if (nowS - from < CarStop.ServiceS)
        {
            return;
        }
        (Made, TookTyres) = (true, _tyresNow);
        if (_fuelFrom is { } start && _fuelTo is { } end && end > start && _toL - _fromL >= MinLitres)
        {
            LitresPerS = (_toL - _fromL) / (end - start);
            FixedS = Around(start - from) + (_tyresNow || _repair ? UsualS : Around(nowS - end));
        }
    }

    private static double Around(double seconds) => seconds > MostS ? UsualS : seconds;
}

/// <summary>
/// A car he's racing pits and comes out around him (his design, 12-24): "I can push a little harder if I need to for position
/// on track". Road-course races, green, his class, and only once he has made his own stop ("less relevant if I have not pit
/// yet"). A car going in is placed at pit exit with fuel only: the least it needs, at his own car's fill rate, plus the pit
/// lane as timed from the cars seen through it. Within <see cref="WithinS"/> of him there, it's said. Still stopped
/// <see cref="OverdueS"/> after that fuel is in, it's taking tyres: a car he was warned about is said if he has none himself
/// ("he may be an issue later"; if he took them "our strats are equal"). Past <see cref="FourTyresAfterS"/> it's four of them, and
/// one they bring out near him is said.
/// Leaving its box near him, it's said with what the stop was. A car with a black flag to serve or damage to fix is said only then: until it
/// goes, nothing shows how long it stands (Road America, 12-24). A car a lap up or down is never within the seconds.
/// Every car's last stop is kept, on ovals too, for the Ask tab (his, 12-28); the call stays off on ovals.
/// </summary>
internal sealed class CarPitsWatch
{
    /// <summary>His, 12-24: "3 seconds either side". Claude's: how long past its fuel a car sits before it's taking tyres, and
    /// before it's four of them (of 19 longer stops in three races, 12-15 to 12-22, 7 were only 10 to 12 s longer).</summary>
    public const double DefaultWithinS = 3, DefaultOverdueS = 4, DefaultFourTyresAfterS = 14;

    /// <summary>Four tyres, give or take this.</summary>
    private const double TyresSpreadS = 5;

    /// <summary>Under this a car on pit road is stopped, as races.db counts it.</summary>
    public const double StoppedMps = CarTrack.StoppedMps;

    /// <summary>Moving this long: it has left its box, not rolled in it.</summary>
    private const double MovedOffS = 0.7;

    /// <summary>Off pit road for less than this and back on it: still the same visit.</summary>
    public const double FlickerS = 3;

    /// <summary>Stopped this long on pit road, it's kept as the car's last stop: shorter than a service (<see cref="CarStop.ServiceS"/>)
    /// for an oval's fuel splash (Pocono, 12-09: the field under the caution stood 5 to 6 s, him too); a drive-through doesn't stop.</summary>
    private const double KeptStopS = 3;

    /// <summary>Rule 3: pit lane times kept.</summary>
    private const int MaxLanes = 32;

    public double WithinS { get; set; } = DefaultWithinS;

    public double OverdueS { get; set; } = DefaultOverdueS;

    public double FourTyresAfterS { get; set; } = DefaultFourTyresAfterS;

    /// <summary>Four tyres: seconds after the fuel, and with it (IMSA), as his own stops are planned.</summary>
    public double TyresS { get; set; } = BoxAheadWatch.DefaultTyresS;

    public double TogetherTyresS { get; set; } = BoxAheadWatch.DefaultTogetherTyresS;

    /// <summary>His own stop, for the scores.</summary>
    public OwnStopWatch Mine { get; } = new();

    /// <summary>One car's time on pit road.</summary>
    private sealed class Visit(double inAtS, double? exitLaps, int lap, int hisLaps)
    {
        public double InAtS { get; } = inAtS;

        /// <summary>His laps done as it went in.</summary>
        public int HisLaps { get; } = hisLaps;

        /// <summary>Pit exit in race laps; null when it went in before pit exit was known: kept, not said.</summary>
        public double? ExitLaps { get; } = exitLaps;
        public int Lap { get; } = lap;
        public double StoppedS { get; set; }
        public double? StoppedAtS { get; set; }
        public double? MovingFromS { get; set; }
        public bool Judged { get; set; }
        public bool Warned { get; set; }
        public bool OverdueSeen { get; set; }
        public bool FourSeen { get; set; }
        public bool Left { get; set; }

        /// <summary>It has a flag to serve or damage to fix: how long it stands isn't its fuel and tyres.</summary>
        public bool Held { get; set; }

        /// <summary>Off pit road since then; null while on it.</summary>
        public double? OffAtS { get; set; }
    }

    private readonly Dictionary<int, Visit> _visits = [];
    private readonly Dictionary<int, CarLastStop> _stops = [];
    private readonly Queue<double> _lanes = [];
    private double _lastS = double.NaN;

    /// <summary>What a car's fuel-only stop takes and why, for the scores; null until his own stop and burn are known.</summary>
    private sealed record Known(double DriveS, FuelStop Fuel, int? TankLaps, int RaceLaps, bool Together);

    public CarPitsFact? Update(Session session, double? litresPerLap)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.BeforeStart || session.Events.OfType<SessionChanged>().Any())
        {
            Reset();
            return null;
        }
        Mine.Update(session);
        double dt = double.IsNaN(_lastS) ? 0 : session.SessionTime - _lastS;
        _lastS = session.SessionTime;
        foreach (Car car in session.Cars.Values.Where(c => c.InFrame(session)).Take(IrsdkVars.CarSlots))
        {
            Follow(session, car, Math.Clamp(dt, 0, 1), litresPerLap);
        }
        bool quiet = session.CautionOut || !session.PlayerInCar || session.Flags.HasFlag(SessionFlags.Checkered)
            || session.Info?.Weekend.IsOval != false; // the stops are kept on ovals (12-28), the call isn't made there
        return quiet || KnownNow(session, litresPerLap) is not { } known || session.PlayerCar is not { OnPitRoad: false } me
            ? null
            : session.Cars.Values.Where(c => c.Idx != me.Idx && c.SameClass(me) && c.OnPitRoad && _visits.ContainsKey(c.Idx))
                .Take(IrsdkVars.CarSlots).Select(c => Say(session, c, _visits[c.Idx], known)).FirstOrDefault(f => f is not null);
    }

    private void Reset()
    {
        _visits.Clear();
        _stops.Clear();
        _lanes.Clear();
        _lastS = double.NaN;
        Mine.Reset();
    }

    /// <summary>A car's last service stop this race; null before one.</summary>
    public CarLastStop? LastStopOf(int carIdx) => _stops.GetValueOrDefault(carIdx);

    /// <summary>A car's visit, his own too: in, stopped, moving off, out.</summary>
    private void Follow(Session session, Car car, double dt, double? litresPerLap)
    {
        if (car.Events.Contains(CarEvent.EnteredPitRoad) && !_visits.ContainsKey(car.Idx))
        {
            double? exitLaps = session.PitExitPct is { } exit
                ? car.EventLapsCompleted + (car.LapDist > exit ? 1 : 0) + ExitShare(session, exit)
                : null;
            _visits[car.Idx] = new Visit(session.SessionTime, exitLaps, car.EventLapsCompleted + 1, session.PlayerCar?.EventLapsCompleted ?? 0);
        }
        if (!_visits.TryGetValue(car.Idx, out Visit? visit))
        {
            return;
        }
        if (!car.OnPitRoad)
        {
            Out(session, car, visit, litresPerLap);
            return;
        }
        visit.OffAtS = null;
        visit.Held |= (car.Flags & (SessionFlags.Black | SessionFlags.Meatball)) != 0;
        if (Math.Abs(car.LapsPerS ?? 0) * session.TrackLengthM < StoppedMps)
        {
            visit.StoppedS += dt;
            visit.StoppedAtS ??= session.SessionTime;
            visit.MovingFromS = null;
        }
        else
        {
            visit.MovingFromS ??= session.SessionTime;
        }
    }

    /// <summary>Off pit road for good, not a flicker at its entry (Monza, 12-18: on and off it three times in 3 s).</summary>
    private void Out(Session session, Car car, Visit visit, double? litresPerLap)
    {
        visit.OffAtS ??= session.SessionTime;
        if (session.SessionTime - visit.OffAtS < FlickerS)
        {
            return;
        }
        _visits.Remove(car.Idx);
        if (visit.StoppedS < KeptStopS)
        {
            return;
        }
        if (visit.StoppedS >= CarStop.ServiceS)
        {
            if (_lanes.Count >= MaxLanes)
            {
                _lanes.Dequeue();
            }
            _lanes.Enqueue(visit.OffAtS.Value - visit.InAtS - visit.StoppedS);
        }
        StopKind kind = visit.Held || KnownNow(session, litresPerLap) is not { } known ? StopKind.Unknown : KindOf(car, visit, known);
        _stops[car.Idx] = new CarLastStop(car.EventLapsCompleted, visit.HisLaps, kind) { InAtS = visit.InAtS, StoppedS = visit.StoppedS };
    }

    /// <summary>When a car of his class next stops for fuel (the pit wall, 12-30): from its last stop (the start before one),
    /// the laps his own tank and burn run, as <see cref="LeaderStopS"/> counts the class leader's stops, over the race laps the
    /// pit window gives every rival (his laps done and left). Not sure when that stop is for one lap of fuel
    /// (<see cref="MaySkipStop"/>: saved, it goes). Null when it reaches the flag without one, or nothing is known.</summary>
    public (int Lap, bool Sure)? NextStopOf(Session session, Car car, double? litresPerLap)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(car);
        if (!session.IsRace || session.BeforeStart || litresPerLap is not (> 0 and { } perLap)
            || session.Info is not { FuelMaxL: > 0, Weekend.IsOval: false } info || session.PlayerCar is not { } me
            || car.Idx == me.Idx || !car.SameClass(me) || session.HisLapsLeft is not { } left)
        {
            return null;
        }
        int from = LastStopOf(car.Idx)?.Laps ?? 0;
        int done = Math.Max(0, car.EventLapsCompleted);
        int used = Math.Max(0, done - from);
        int tankLaps = (int)(info.FuelMaxL / perLap);
        int laps = Math.Max(0, me.EventLapsCompleted) + left - done;
        return tankLaps <= 0 || laps - Math.Max(0, tankLaps - used) <= 0 ? null : (from + tankLaps, !MaySkipStop(laps, tankLaps, used));
    }

    /// <summary>Seconds the overall leader still has to spend in the pits in a timed road race (12-25, Motegi): the stops its
    /// fuel needs, on his own tank and burn, each at the fixed part, and the litres at the fill rate. Fuel only and a tank run
    /// to empty: the least it can be, so the race is never taken as shorter than it is by more than a stop saved. In the
    /// pits now, that much less. 0 when it isn't in his class (another tank) or nothing is known.</summary>
    public double LeaderStopS(Session session, double? litresPerLap, StopPrior? prior)
    {
        ArgumentNullException.ThrowIfNull(session);
        LeaderMaySkipStop = false;
        if (!session.IsRace || session.BeforeStart || litresPerLap is not (> 0 and { } perLap) || prior is not { FixedS: > 0, LitresPerS: > 0 }
            || session.Info is not { FuelMaxL: > 0, Weekend.IsOval: false } info || session.PlayerCar is not { } me
            || session.OverallLeader is not { } leader || !leader.SameClass(me) || session.LeaderLapsWithoutStops() is not { } laps)
        {
            return 0;
        }
        int used = Math.Max(0, leader.EventLapsCompleted - (LastStopOf(leader.Idx)?.Laps ?? 0));
        int tankLaps = (int)(info.FuelMaxL / perLap);
        LeaderMaySkipStop = MaySkipStop(laps, tankLaps, used);
        double stopsS = StopsS(laps, tankLaps, used, new FuelStop(prior.FixedS, perLap / prior.LitresPerS));
        double inPitsS = _visits.TryGetValue(leader.Idx, out Visit? visit) ? session.SessionTime - visit.InAtS : 0;
        return Math.Max(0, stopsS - Math.Max(0, inPitsS));
    }

    /// <summary>The leader's last stop is for one lap of fuel: saved, the stop goes. As of the last <see cref="LeaderStopS"/>.</summary>
    public bool LeaderMaySkipStop { get; private set; }

    /// <summary>Over <paramref name="laps"/> more laps the fuel is one short of a stop fewer; a tank and what's used as <see cref="StopsS"/>.</summary>
    internal static bool MaySkipStop(int laps, int tankLaps, int used)
    {
        int shortBy = laps - Math.Max(0, tankLaps - used);
        return tankLaps > 0 && shortBy > 0 && (shortBy - 1) % tankLaps == 0;
    }

    /// <summary>The time in the pits over <paramref name="laps"/> more laps: a tank of <paramref name="tankLaps"/>, <paramref name="used"/>
    /// of them gone. Worked, Motegi 12-25 at 862 s: 6 laps left, 8 in a tank, 6 used, 2 still in: 4 short, one stop, 22.9 s +
    /// 4 laps × 3.19 L ÷ 2.60 L/s = 27.8 s.</summary>
    internal static double StopsS(int laps, int tankLaps, int used, FuelStop stop)
    {
        ArgumentNullException.ThrowIfNull(stop);
        int shortBy = laps - Math.Max(0, tankLaps - used);
        return tankLaps <= 0 || shortBy <= 0 ? 0 : (Math.Ceiling((double)shortBy / tankLaps) * stop.FixedS) + (shortBy * stop.PerLapS);
    }

    /// <summary>Pit exit on the lap's clock, as his own place is read; the track's distance without it.</summary>
    private static double ExitShare(Session session, double exitPct) =>
        session.PitExitEstS is { } est && session.PlayerCar is { } me && (session.ClassLapS(me) ?? session.Info?.EstLapTimeS) is > 0 and { } lapS
            ? est / lapS
            : exitPct;

    private Known? KnownNow(Session session, double? litresPerLap)
    {
        if (!Mine.Made || Mine.LitresPerS is not { } rate || litresPerLap is not (> 0 and { } perLap) || _lanes.Count == 0
            || session.PlayerCar is not { } me || session.HisLapsLeft is not { } left || session.Info is not { } info)
        {
            return null;
        }
        int? tank = info.FuelMaxL > 0 ? (int)(info.FuelMaxL / perLap) : null;
        return new Known(PitLane.Median(_lanes), new FuelStop(Mine.FixedS, perLap / rate), tank, Math.Max(0, me.EventLapsCompleted) + left,
            info.Weekend.PitRule == PitRule.Together);
    }

    /// <summary>The laps of fuel a car needs at least: what it has used, or what it's short of to the flag.</summary>
    private double LapsNeeded(Car car, Visit visit, Known known)
    {
        int used = visit.Lap - (LastStopOf(car.Idx)?.Laps ?? 0);
        int toFlag = known.RaceLaps - visit.Lap;
        int inTank = known.TankLaps is { } tank ? Math.Max(0, tank - used) : 0;
        return Math.Clamp(toFlag - inTank, 0, Math.Max(0, used));
    }

    /// <summary>What the visit's fuel takes at least, and four tyres; hidden: tyres take too little longer to be told apart.</summary>
    private (double FuelS, double TyresS, bool Hidden) Times(Car car, Visit visit, Known known)
    {
        double fuelS = known.Fuel.FixedS + (LapsNeeded(car, visit, known) * known.Fuel.PerLapS);
        double tyresS = known.Together ? Math.Max(fuelS, TogetherTyresS) : fuelS + TyresS;
        return (fuelS, tyresS, tyresS - fuelS < OverdueS);
    }

    private CarPitsFact? Say(Session session, Car car, Visit visit, Known known)
    {
        (double fuelS, double tyresS, bool hidden) = Times(car, visit, known);
        CarPitsFact? At(CarPitsMoment moment, double stopS, StopKind kind, bool near = true)
        {
            if (visit.ExitLaps is not { } exitLaps)
            {
                return null;
            }
            var exit = new CarExit(Math.Max(session.SessionTime, visit.InAtS + known.DriveS + stopS), exitLaps, PitLane.UsualOutLapShare);
            return exit.AheadOfHimS(session) is { } ahead && (!near || Math.Abs(ahead) <= WithinS)
                ? new CarPitsFact(moment, car.Idx, car.Position, ahead, kind, exit, hidden)
                : null;
        }
        if (visit.MovingFromS is { } moving && visit.StoppedS >= CarStop.ServiceS)
        {
            if (visit.Left || session.SessionTime - moving < MovedOffS)
            {
                return null;
            }
            visit.Left = true;
            return At(CarPitsMoment.Leaving, visit.StoppedS, visit.Held ? StopKind.Unknown : KindOf(car, visit, known), near: !visit.Warned || visit.OverdueSeen);
        }
        if (visit.Held)
        {
            return null;
        }
        if (!visit.Judged)
        {
            visit.Judged = true;
            CarPitsFact? warning = visit.StoppedS > fuelS + OverdueS ? null : At(CarPitsMoment.Entered, fuelS, StopKind.Unknown);
            visit.Warned = warning is not null;
            return warning;
        }
        if (!hidden && !visit.OverdueSeen && visit.StoppedS >= fuelS + OverdueS)
        {
            visit.OverdueSeen = true;
            return visit.Warned && !Mine.TookTyres ? At(CarPitsMoment.TakingTyres, tyresS, StopKind.Unknown, near: false) : null;
        }
        if (hidden || visit.FourSeen || visit.StoppedS < Math.Min(fuelS + FourTyresAfterS, tyresS))
        {
            return null;
        }
        visit.FourSeen = true;
        return At(CarPitsMoment.TyresNearHim, tyresS, StopKind.FourTyres);
    }

    /// <summary>What the stop was from how long it stood. Before its last stop is kept: it's read against the one before.</summary>
    private StopKind KindOf(Car car, Visit visit, Known known)
    {
        (double fuelS, double tyresS, bool hidden) = Times(car, visit, known);
        double stoppedS = visit.StoppedS;
        return stoppedS < fuelS - OverdueS ? StopKind.StopsAgain
            : hidden ? StopKind.Unknown
            : stoppedS <= fuelS + OverdueS ? StopKind.FuelOnly
            : Math.Abs(stoppedS - tyresS) <= TyresSpreadS ? StopKind.FourTyres
            : StopKind.Unknown;
    }
}
