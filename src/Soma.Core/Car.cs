namespace Soma;

/// <summary><see cref="DeltaGap"/>: this lap (+ = self slower); <see cref="RateS"/>: a lap on typical pace, for what
/// comes next (12-10); the same before both cars have a typical lap.</summary>
internal sealed record CarDeltaGap(int CarIdx, double DeltaGap, double RateS);

/// <summary>One car, kept for the whole run and updated in place each frame.</summary>
internal sealed class Car
{
    /// <summary>Rule 3 bound: laps kept per session (a 24 h race at 60 s laps is 1,440).</summary>
    public const int MaxLapsPerSession = 5000;

    public Car(int idx, int position, int sessionNum, double sessionTime,
        TrackSurface trackSurface, double lapDist, int eventLapsCompleted)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(idx);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(idx, IrsdkVars.CarSlots);
        Idx = idx;
        Position = position;
        OfficialPosition = position;
        SessionNum = sessionNum;
        SessionTime = sessionTime;
        TrackSurface = trackSurface;
        LapDist = lapDist;
        EventLapsCompleted = eventLapsCompleted;
    }

    /// <summary>iRacing's "no distance" is -1; a hair below zero is the line itself (12-08; 12-25, the 10-19 F4 qualifying:
    /// one such frame read as gone from the track, so "safe by" took the line for the pit exit).</summary>
    private static double AtLine(double lapDist) => lapDist is > -0.5 and < 0 ? 0 : lapDist;

    public int Idx { get; }
    /// <summary>In a race, the order on track (Session.RankOnTrack); otherwise iRacing's. In a multiclass session,
    /// the place within the car's class (his, 12-13: "always position in class"; Session.RankInClass).</summary>
    public int Position { get; set; }
    /// <summary>In a race, the place on track among every class (0 outside races): the overall leader ends a timed race.</summary>
    public int OverallPosition { get; set; }
    /// <summary>iRacing's car class (DriverInfo CarClassID); 0 when the session info lacks it (old fixtures),
    /// <see cref="NoClass"/> for the pace car.</summary>
    public int ClassId { get; set; }

    /// <summary>The pace car's class: never counted as a class of its own.</summary>
    public const int NoClass = -1;

    /// <summary>Same car class as <paramref name="other"/> (12-13): only these are raced for position.</summary>
    public bool SameClass(Car other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ClassId == other.ClassId;
    }
    /// <summary>iRacing's CarIdxPosition: updated at the line, lags passes.</summary>
    public int OfficialPosition { get; set; }
    public int SessionNum { get; set; }
    public double SessionTime { get; set; }

    /// <summary>When it last left pit road (session time); null since it hasn't. A car that turns up close to him out of the
    /// pits is said at once by the calls that otherwise wait for one to close from further off (01-01).</summary>
    public double? LeftPitRoadAtS { get; private set; }

    /// <summary>It left pit road within <paramref name="withinS"/> of <paramref name="nowS"/> (a new session's clock is earlier: no).</summary>
    public bool JustOutOfPits(double nowS, double withinS) => LeftPitRoadAtS is { } at && nowS - at is >= 0 && nowS - at <= withinS;
    public TrackSurface TrackSurface { get; set; }
    public double LapDist { get; set; }
    /// <summary>Signed speed in laps a second since the last frame (negative: going backwards);
    /// null on its first frame in the world.</summary>
    public double? LapsPerS { get; private set; }
    /// <summary>iRacing's CarIdxEstTime for this car; null when not recorded or not in the world.</summary>
    public double? EstTimeS { get; set; }
    /// <summary>CarIdxLapCompleted: -1 until the first crossing, resets per session.</summary>
    public int EventLapsCompleted { get; set; }
    public int PrevSessionLapNum { get; set; }
    /// <summary>{session_num: {lap_number: Lap}}</summary>
    public Dictionary<int, Dictionary<int, Lap>> Laps { get; } = [];
    /// <summary>{session_num: lap_number of the best timed lap}; absent until one is timed.</summary>
    public Dictionary<int, int> BestLaps { get; } = [];
    public List<CarEvent> Events { get; } = [];

    public bool IsP1 => Position == 1;
    /// <summary>Laps completed + distance into the current lap: the race order key. A hair below
    /// zero right at the line (12-08: -0.00001) counts as zero.</summary>
    public double RaceDistance => EventLapsCompleted + Math.Max(LapDist, 0);
    /// <summary>In the world with a lap distance (iRacing's "none" is -1, not just any negative).</summary>
    public bool IsOnTrackForOrder => TrackSurface != TrackSurface.NotInWorld && LapDist > -0.5;
    public bool NewLapDetected => Events.Contains(CarEvent.NewLap);
    /// <summary>This car's own flags this frame (CarIdxSessionFlags); none when not recorded.</summary>
    public SessionFlags Flags { get; set; }

    /// <summary>On pit road this frame (CarIdxOnPitRoad).</summary>
    public bool OnPitRoad { get; set; }

    /// <summary>The lap under way touched pit road or a caution.</summary>
    private bool _lapNotGreen;
    private bool _wasOnPitRoad;
    /// <summary>The lap under way touched pit road.</summary>
    private bool _lapOnPitRoad;

    /// <summary>Out of the pits and not yet across the line (12-12): an out lap. Any other lap on track is a hot lap
    /// in practice (his rule: a second lap or later since leaving the pits).</summary>
    public bool OnOutLap => _lapOnPitRoad && !OnPitRoad;

    /// <summary>On its out lap when <paramref name="followed"/>, the same car as it was followed without a place, is.</summary>
    public void OnOutLapAs(Car followed)
    {
        ArgumentNullException.ThrowIfNull(followed);
        _lapOnPitRoad = followed._lapOnPitRoad;
    }

    /// <summary>Stopped, crawling or going backwards: under <see cref="Yellows.SlowMps"/> (the yellow's cause, 12-09). Not a car
    /// coming at him (12-29 Motegi: a prototype stopped off track was "approaching, 1 second" as he drove past it). False while
    /// its speed or the track's length isn't known.</summary>
    public bool Crawling(double trackLengthM) => trackLengthM > 0 && LapsPerS is { } lapsPerS && lapsPerS * trackLengthM < Yellows.SlowMps;

    /// <summary>In this frame: a car missing from a frame keeps its last state in the session (12-12: three cars from
    /// the server he'd just left sat frozen on track, and read as cars beside him as he drove past them).</summary>
    public bool InFrame(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return SessionNum == session.SessionNum && SessionTime == session.SessionTime;
    }

    public bool IsPastLapOne => Laps.TryGetValue(SessionNum, out var laps) && laps.Count > 1;

    public static Car FromFrame(Frame frame, int idx)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return new Car(
            idx: idx,
            position: frame.CarIdxPosition[idx],
            sessionNum: frame.SessionNum,
            sessionTime: frame.SessionTime,
            trackSurface: (TrackSurface)frame.CarIdxTrackSurface[idx],
            lapDist: AtLine(frame.CarIdxLapDistPct[idx]),
            eventLapsCompleted: frame.CarIdxLapCompleted[idx])
        {
            EstTimeS = idx < frame.CarIdxEstTime.Count && frame.CarIdxLapDistPct[idx] >= 0 ? frame.CarIdxEstTime[idx] : null,
            OnPitRoad = idx < frame.CarIdxOnPitRoad.Count && frame.CarIdxOnPitRoad[idx],
            Flags = idx < frame.CarIdxSessionFlags.Count ? (SessionFlags)frame.CarIdxSessionFlags[idx] : 0,
            ClassId = ClassOf(frame.Info, idx),
        };
    }

    /// <summary>The car's class from the session info: <see cref="NoClass"/> for the pace car, 0 when not listed.</summary>
    private static int ClassOf(SessionInfo info, int idx)
    {
        ArgumentNullException.ThrowIfNull(info);
        DriverEntry? entry = info.Drivers.FirstOrDefault(d => d.CarIdx == idx);
        return entry is null ? 0 : entry.IsPaceCar ? NoClass : entry.CarClassId;
    }

    /// <summary>Cars iRacing has placed. In a race (<paramref name="racersInWorld"/>), also real
    /// drivers in the world but not yet placed: every car is position 0 until its first crossing, so
    /// lap 1 had no field (12-09: three lap-1 passes never said). Not the pace car or spectators.
    /// His own car always, once it's in the world: in practice and qualifying iRacing gives no
    /// position until a timed lap, so his out lap had no car (12-09 South Boston: the radio calls came
    /// two laps late, and the pit and tyre calls couldn't fire).</summary>
    public static Dictionary<int, Car> CarsFromFrame(Frame frame, bool racersInWorld = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var cars = new Dictionary<int, Car>();
        HashSet<int> racers = racersInWorld ? [.. frame.Info.Drivers.Where(d => d.IsRacer).Select(d => d.CarIdx)] : [];
        racers.Add(frame.PlayerCarIdx);
        for (int i = 0; i < frame.CarIdxPosition.Count; i++)
        {
            bool unplacedRacer = racers.Contains(i) && i < frame.CarIdxTrackSurface.Count
                && (TrackSurface)frame.CarIdxTrackSurface[i] != TrackSurface.NotInWorld && frame.CarIdxLapDistPct[i] > -0.5;
            if (frame.CarIdxPosition[i] > 0 || unplacedRacer)
            {
                cars[i] = FromFrame(frame, i);
            }
        }
        return cars;
    }

    /// <summary>Real drivers in the world that iRacing hasn't placed and <paramref name="placed"/> doesn't have. One that hasn't
    /// been over the line yet is on its out lap, wherever it's first seen.</summary>
    public static Dictionary<int, Car> UnplacedFromFrame(Frame frame, IReadOnlyDictionary<int, Car> placed)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(placed);
        Dictionary<int, Car> unplaced = CarsFromFrame(frame, racersInWorld: true);
        foreach (int idx in placed.Keys)
        {
            unplaced.Remove(idx);
        }
        foreach (Car car in unplaced.Values)
        {
            car._lapOnPitRoad = car.EventLapsCompleted < 0;
        }
        return unplaced;
    }

    /// <summary>The same car with the same history, followed on its own from here.</summary>
    public Car Copy()
    {
        var copy = new Car(Idx, Position, SessionNum, SessionTime, TrackSurface, LapDist, EventLapsCompleted)
        {
            OfficialPosition = OfficialPosition,
            OverallPosition = OverallPosition,
            ClassId = ClassId,
            EstTimeS = EstTimeS,
            LapsPerS = LapsPerS,
            PrevSessionLapNum = PrevSessionLapNum,
            Flags = Flags,
            OnPitRoad = OnPitRoad,
            _wasOnPitRoad = _wasOnPitRoad,
            LeftPitRoadAtS = LeftPitRoadAtS,
            _lapNotGreen = _lapNotGreen,
            _lapOnPitRoad = _lapOnPitRoad,
        };
        foreach ((int session, Dictionary<int, Lap> laps) in Laps)
        {
            copy.Laps[session] = new Dictionary<int, Lap>(laps);
        }
        foreach ((int session, int lap) in BestLaps)
        {
            copy.BestLaps[session] = lap;
        }
        return copy;
    }

    /// <summary><paramref name="caution"/>: a caution is out this frame (the lap won't count as green).</summary>
    /// <param name="timeFirstLap">Time the first lap from the -1 -> 0 crossing: outside races only (12-11), where
    /// it ends the qualifying out lap; a race's rolling start keeps lap 1 untimed, as the pace calls expect.</param>
    public void HandleFrame(Car newCar, bool caution = false, bool timeFirstLap = false)
    {
        ArgumentNullException.ThrowIfNull(newCar);
        Events.Clear();
        if (_wasOnPitRoad && !newCar.OnPitRoad && newCar.LapDist >= 0)
        {
            Events.Add(CarEvent.LeftPitRoad);
            LeftPitRoadAtS = newCar.SessionTime;
        }
        // Driven in: a short step along the track (a tow jumps to the stall), not a car appearing in its stall (01-02, the Ricard
        // practice 12-22: cars getting in, reset or placed there at a new session read as pit entries at 0.00 to 0.04, and the
        // learned entry moved from 0.93 to 0.013). Coming from out of the world still counts: a frame's blip (the 12-18 race, P4
        // drove in at 0.985 one frame after it).
        if (!_wasOnPitRoad && newCar.OnPitRoad && LapDist >= 0 && newCar.LapDist >= 0 && (((newCar.LapDist - LapDist) % 1) + 1) % 1 < 0.01
            && newCar.TrackSurface != TrackSurface.InPitStall)
        {
            Events.Add(CarEvent.EnteredPitRoad);
        }
        _wasOnPitRoad = newCar.OnPitRoad;
        // iRacing took a lap back (12-09 goldens: the leader's count went 87, 88, back to 87): the next lap is timed
        // from the wrong crossing (45.25 against a 52.49 best), so it isn't a green lap.
        bool lapTakenBack = newCar.EventLapsCompleted >= 0 && newCar.EventLapsCompleted < EventLapsCompleted && newCar.SessionNum == SessionNum;
        bool notGreenNow = newCar.OnPitRoad || caution || lapTakenBack;
        if (newCar.DidFinishLap(this))
        {
            HandleNewLap(newCar, green: !_lapNotGreen);
            _lapNotGreen = notGreenNow;
            _lapOnPitRoad = newCar.OnPitRoad;
        }
        else if (timeFirstLap && newCar.DidStartFirstLap(this))
        {
            HandleNewLap(newCar, green: false, finished: false);
            _lapNotGreen = notGreenNow;
            _lapOnPitRoad = newCar.OnPitRoad;
        }
        else
        {
            _lapNotGreen |= notGreenNow;
            _lapOnPitRoad |= newCar.OnPitRoad;
        }
        UpdateCar(newCar);
    }

    /// <summary>Lap distance moved over time, the line wrap taken out (a step of over half a lap
    /// is the wrap, either way).</summary>
    private double? SpeedSince(Car newCar)
    {
        double dt = newCar.SessionTime - SessionTime;
        if (dt <= 0 || LapDist < 0 || newCar.LapDist < 0)
        {
            return null;
        }
        double moved = newCar.LapDist - LapDist;
        moved += moved < -0.5 ? 1 : moved > 0.5 ? -1 : 0;
        return moved / dt;
    }

    /// <summary>Out of the world: no speed, its last place kept. His own car with no position yet is missing from the frame once
    /// he's out of it, which left it on track where it last was (12-25: "Hot lap behind" after a disqualification).</summary>
    public void LeaveWorld()
    {
        TrackSurface = TrackSurface.NotInWorld;
        LapsPerS = null;
    }

    public void UpdateCar(Car newCar)
    {
        ArgumentNullException.ThrowIfNull(newCar);
        if (newCar.TrackSurface == TrackSurface.NotInWorld)
        {
            LeaveWorld();
            return;
        }
        TrackSurface = newCar.TrackSurface; // 12-09: was never updated after the first frame
        LapsPerS = SpeedSince(newCar);
        EstTimeS = newCar.EstTimeS;
        Flags = newCar.Flags;
        OnPitRoad = newCar.OnPitRoad;
        SessionTime = newCar.SessionTime;
        SessionNum = newCar.SessionNum;
        Position = newCar.Position;
        OfficialPosition = newCar.OfficialPosition;
        ClassId = newCar.ClassId;
        OverallPosition = newCar.OverallPosition;
        LapDist = newCar.LapDist;
        EventLapsCompleted = newCar.EventLapsCompleted;
    }

    /// <summary>This (newer) car crossed the line since <paramref name="oldCar"/>. The
    /// rolling-start crossing (-1 -> 0), tows / not-in-world flicker (-1 -> n) and a
    /// session change (counts and clock restart; 10-20 race, tick 50713) don't count.</summary>
    public bool DidFinishLap(Car oldCar)
    {
        ArgumentNullException.ThrowIfNull(oldCar);
        return oldCar.SessionNum == SessionNum
            && oldCar.SessionTime <= SessionTime
            && oldCar.EventLapsCompleted >= 0
            && oldCar.EventLapsCompleted < EventLapsCompleted
            && oldCar.LapDist > LapDist;
    }

    /// <summary>The -1 -> 0 crossing on track (12-11: the end of his qualifying out lap): no lap finished, but the
    /// next lap is timed from it. Before, his first qualifying lap had no time.</summary>
    public bool DidStartFirstLap(Car oldCar)
    {
        ArgumentNullException.ThrowIfNull(oldCar);
        return oldCar.SessionNum == SessionNum
            && oldCar.SessionTime <= SessionTime
            && oldCar.EventLapsCompleted == -1
            && EventLapsCompleted == 0
            && oldCar.LapDist >= 0
            && oldCar.LapDist > LapDist;
    }

    /// <summary>Records the crossing as a lap; <paramref name="finished"/> false = only a start mark, FirstLapStarted
    /// instead of NewLap.</summary>
    private void HandleNewLap(Car newCar, bool green, bool finished = true)
    {
        Events.Add(finished ? CarEvent.NewLap : CarEvent.FirstLapStarted);
        if (!Laps.TryGetValue(SessionNum, out Dictionary<int, Lap>? sessionLaps))
        {
            sessionLaps = [];
            Laps[SessionNum] = sessionLaps;
        }
        sessionLaps.TryGetValue(PrevSessionLapNum, out Lap? prevLap);

        double timestamp = Lap.EstimateTimestamp(
            sessionTime: newCar.SessionTime,
            prevSessionTime: SessionTime,
            lapDist: newCar.LapDist,
            prevLapDist: LapDist);
        double? lapTime = prevLap is null ? null : timestamp - prevLap.EstimatedTimestamp;

        var lap = new Lap(Idx, SessionNum, newCar.EventLapsCompleted, lapTime,
            newCar.SessionTime, timestamp) { Green = green };
        if (sessionLaps.Count >= MaxLapsPerSession)
        {
            sessionLaps.Remove(sessionLaps.Keys.Min());
        }
        sessionLaps[lap.LapNumber] = lap;
        PrevSessionLapNum = lap.LapNumber;
        UpdateBestLap(lap);
    }

    /// <summary>Untimed laps never count; a tie keeps the earlier lap.</summary>
    public void UpdateBestLap(Lap newLap)
    {
        ArgumentNullException.ThrowIfNull(newLap);
        if (newLap.LapTimeS is not { } newTime)
        {
            return;
        }
        if (BestLaps.TryGetValue(newLap.SessionNumber, out int bestNumber)
            && Laps.TryGetValue(newLap.SessionNumber, out var laps)
            && laps.TryGetValue(bestNumber, out Lap? best)
            && best.LapTimeS is { } bestTime
            && bestTime <= newTime)
        {
            return;
        }
        BestLaps[newLap.SessionNumber] = newLap.LapNumber;
    }

    public Lap? BestLap(int sessionNum) =>
        BestLaps.TryGetValue(sessionNum, out int number)
        && Laps.TryGetValue(sessionNum, out var laps)
        && laps.TryGetValue(number, out Lap? lap)
            ? lap
            : null;

    /// <summary>The latest lap number both cars have completed this session, else 0.</summary>
    public int GetLastSharedCompletedLap(Car other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (!Laps.TryGetValue(SessionNum, out var mine) || !other.Laps.TryGetValue(SessionNum, out var theirs))
        {
            return 0;
        }
        int shared = Math.Min(PrevSessionLapNum, other.PrevSessionLapNum);
        return mine.ContainsKey(shared) && theirs.ContainsKey(shared) ? shared : 0;
    }

    /// <summary>Change in gap over the last shared lap = self lap time - other lap time.
    /// + means self was slower that lap, whoever leads.</summary>
    public double? GetDeltaGapAfterLap(Car other)
    {
        ArgumentNullException.ThrowIfNull(other);
        int lap = GetLastSharedCompletedLap(other);
        if (lap <= 1)
        {
            return null;
        }
        var mine = Laps[SessionNum];
        var theirs = other.Laps[SessionNum];
        if (!mine.TryGetValue(lap - 1, out Lap? myPrev) || !theirs.TryGetValue(lap - 1, out Lap? theirPrev)
            || !mine[lap].Green || !theirs[lap].Green)
        {
            return null; // a pit or caution lap for either car says nothing about pace
        }
        double gapBefore = myPrev.EstimatedTimestamp - theirPrev.EstimatedTimestamp;
        double gapAfter = mine[lap].EstimatedTimestamp - theirs[lap].EstimatedTimestamp;
        return gapAfter - gapBefore;
    }

    /// <summary>Cars ahead of this one, sorted most-gained-on first (most negative delta).</summary>
    public List<CarDeltaGap> GetDeltaGapsAhead(
        IReadOnlyDictionary<int, Car> cars, IReadOnlyDictionary<int, int> positionToIdx, PaceWindow? window = null)
    {
        ArgumentNullException.ThrowIfNull(cars);
        ArgumentNullException.ThrowIfNull(positionToIdx);
        var gaps = new List<CarDeltaGap>();
        for (int pos = 1; pos < Position && pos <= IrsdkVars.CarSlots; pos++)
        {
            if (!positionToIdx.TryGetValue(pos, out int idx) || !cars.TryGetValue(idx, out Car? ahead))
            {
                continue;
            }
            if (window?.Versus(this, ahead, SessionNum) is { } v)
            {
                gaps.Add(new CarDeltaGap(ahead.Idx, v.Line, v.Rate));
            }
            else if (GetDeltaGapAfterLap(ahead) is { } delta)
            {
                gaps.Add(new CarDeltaGap(ahead.Idx, delta, delta));
            }
        }
        gaps.Sort((a, b) => a.DeltaGap.CompareTo(b.DeltaGap));
        return gaps;
    }

    /// <summary>Time gap at the last shared crossing (self - other; + = self behind).</summary>
    public double? GetGapTo(Car other)
    {
        ArgumentNullException.ThrowIfNull(other);
        int lap = GetLastSharedCompletedLap(other);
        if (lap <= 1)
        {
            return null;
        }
        return Laps[SessionNum][lap].EstimatedTimestamp - other.Laps[SessionNum][lap].EstimatedTimestamp;
    }
}
