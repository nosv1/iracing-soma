namespace Soma;

/// <summary>The session as of the latest frame. One instance lives for the run; each
/// frame builds a throwaway one with <see cref="FromFrame"/> and merges it in.</summary>
/// <summary>Pit road at a track from races.db (12-14): entry and exit as lap fractions, and the clock at the exit.</summary>
internal sealed record PitPrior(double? EntryPct, double? ExitPct, double? ExitEstS);

internal sealed class Session
{
    public required int SubSessionId { get; set; }
    public required int SessionUid { get; set; }
    public required int SessionId { get; set; }
    public required int SessionNum { get; set; }
    public required double SessionTime { get; set; }
    public required int SessionTick { get; set; }
    public required SessionType SessionType { get; set; }
    public required DurationType DurationType { get; set; }
    public required double SessionTimeTotal { get; set; }
    public required double SessionTimeRemain { get; set; }
    /// <summary>Lap count of a lap race; 0 when timed or unknown.</summary>
    public required int SessionLapsTotal { get; set; }
    /// <summary>SessionLapsRemainEx; 32767 for timed sessions.</summary>
    public required int SessionLapsRemain { get; set; }
    public required int PlayerCarIdx { get; set; }
    public SessionFlags Flags { get; set; }
    public SessionState State { get; set; }
    /// <summary>The player is in the car (IsOnTrack): false in the garage or the menus.</summary>
    public bool PlayerInCar { get; set; }
    /// <summary>The player's own incident count this session; -1 unknown (trimmed fixtures).</summary>
    public int PlayerIncidents { get; set; } = -1;
    /// <summary>iRacing's time for his last lap: 0 before the first, -1 for one it threw out; null unknown (trimmed fixtures).</summary>
    public double? PlayerLastLapS { get; set; }
    public IncidentLimits IncidentLimits { get; set; } = IncidentLimits.None;
    /// <summary>Metres; 0 when the YAML lacks it (hand-made fixtures).</summary>
    public double TrackLengthM { get; set; }
    /// <summary>The session YAML in effect (12-09: qualifying results and the field's ratings).</summary>
    public SessionInfo? Info { get; set; }
    public int TrackWetness { get; set; }
    /// <summary>iRacing's Precipitation, 0 to 1; -1 unknown.</summary>
    public double Precipitation { get; set; } = -1;
    public int PlayerTireCompound { get; set; } = -1;
    /// <summary>Compound indexes that are wets for his car (YAML DriverTires).</summary>
    public IReadOnlyList<int> WetCompounds { get; set; } = [];
    /// <summary>In his pit box, held through a blip (<see cref="StallHeld"/>).</summary>
    public bool InPitStall { get; set; }

    /// <summary>iRacing's in-the-box flag can drop for a frame with the car stopped (01-01, Chicagoland 12-30 live: "This stint
    /// will be 17 laps" on arriving, the fuel before the fill, then "26 laps" leaving; the recording's 10 frames a second
    /// missed it). Out of the box only once the car moves off (<see cref="StallLeftMps"/>) or the flag stays down this long.</summary>
    public const double StallHeldS = 2;

    /// <summary>Faster than this, a car out of the box has driven off it (leaving the box, 0.8 to 1.2 m/s the first frame).</summary>
    public const double StallLeftMps = 0.5;

    /// <summary>When the flag last dropped with the car still stopped; null when it hasn't.</summary>
    private double? _stallDownAt;

    /// <summary>iRacing's debris flag blinks while the debris is out (01-01 Motegi: back every 10 to 45 s, "Debris" five times in
    /// two minutes; his: "once per flag"): back within this long of going off, it's the same flag.</summary>
    public const double DebrisSameFlagS = 60;

    /// <summary>When the debris flag last went off (session time); null before it has.</summary>
    private double? _debrisOffAt;

    /// <summary>The debris flag is back within <see cref="DebrisSameFlagS"/> of going off: not said again.</summary>
    public bool DebrisJustCleared => _debrisOffAt is { } at && SessionTime - at is >= 0 and < DebrisSameFlagS;
    /// <summary>As in <see cref="Frame.PitStopActive"/>.</summary>
    public bool PitStopActive { get; set; }
    public int PitServiceStatus { get; set; }
    /// <summary>The player is on pit road between the cones (false when the recording lacks CarIdxOnPitRoad).</summary>
    public bool PlayerOnPitRoad { get; set; }
    public PitService PitService { get; set; }
    public double PitFuelL { get; set; }
    /// <summary>His car's yaw rate, rad/s; NaN when the recording lacks it (12-23: a spin shows here before it counts).</summary>
    public double YawRateRadS { get; set; } = double.NaN;
    /// <summary>His car's speed, m/s; 0 when the recording lacks it.</summary>
    public double SpeedMs { get; set; }
    /// <summary>Litres in his tank; -1 unknown.</summary>
    public double FuelLevelL { get; set; } = -1;
    /// <summary>Full-course caution (irsdk caution / caution waving, 0x4000 / 0x8000): not spoken as a flag.</summary>
    public bool UnderCaution { get; set; }
    /// <summary>iRacing's green held (irsdk_greenHeld): the pace car is about to pit, the green comes next.</summary>
    public bool GreenHeld { get; set; }
    public bool PitsOpen { get; set; } = true;
    public int TireSetLimit { get; set; }
    public int TireSetsAvailable { get; set; }
    public int TireSetsUsed { get; set; }
    public double PitRepairLeftS { get; set; }
    public double PitOptRepairLeftS { get; set; }
    public Dictionary<int, Car> Cars { get; init; } = [];
    public Dictionary<int, Driver> Drivers { get; init; } = [];
    /// <summary>{position: car idx}, his class only in a multiclass session (12-13).</summary>
    public Dictionary<int, int> Positions { get; private set; } = [];

    /// <summary>Practice and qualifying: racers in the world that iRacing gives no place (no timed lap yet, or its results are
    /// away: Ricard 12-22, 31 cars at once for two minutes), followed like the others. They aren't in <see cref="Cars"/>, so
    /// nothing that ranks, counts or names by place meets a P0; what's about the road reads <see cref="OnRoad"/> (12-25).
    /// Always empty in a race.</summary>
    public Dictionary<int, Car> Unplaced { get; init; } = [];

    /// <summary>Every car he can meet on the road, placed or not (12-25: "Safe to rejoin" didn't know about a car on its first
    /// laps). A <see cref="Car.Position"/> of 0 here is no place: never said, never compared. In lone qualifying the others
    /// aren't on his track.</summary>
    public IEnumerable<Car> OnRoad => Unplaced.Count == 0 || SessionType == SessionType.LoneQualify ? Cars.Values
        : Cars.Values.Where(c => !Unplaced.ContainsKey(c.Idx)).Concat(Unplaced.Values);

    /// <summary>A car by its index, placed or not; null when it was never seen.</summary>
    public Car? CarOf(int idx) => Unplaced.GetValueOrDefault(idx) ?? Cars.GetValueOrDefault(idx);

    /// <summary>The overall leader on track this frame, any class (races only; null otherwise).</summary>
    public int? OverallLeaderIdx { get; private set; }
    /// <summary>Events noticed on the latest frame; cleared every frame.</summary>
    public List<SessionEvent> Events { get; } = [];

    public Car? PlayerCar => Cars.GetValueOrDefault(PlayerCarIdx);
    /// <summary>The pace car is on pit road; null when there's none, it's not in the world, or the
    /// recording predates CarIdxOnPitRoad.</summary>
    public bool? PaceCarOnPitRoad { get; set; }
    /// <summary>The pace car's lap distance; null when there's none or it's not in the world.</summary>
    public double? PaceCarLapDist { get; set; }
    public bool IsRace => SessionType.IsRace();

    /// <summary>The overall leader has taken the checkered (12-22, Ricard, debrief A1): iRacing's state goes to Checkered and
    /// its clock jumps to the time it gives the rest to finish (174.6 s there), counting that down; it isn't race time. Every
    /// car finishes at its next line, so the lap he's on is his last. His own checkered flag comes only near his line
    /// (65 s later there).</summary>
    public bool LeaderFinished => IsRace && State is SessionState.Checkered or SessionState.CoolDown;

    /// <summary>His class has started racing (<see cref="ClassStartWatch"/>, 12-13): iRacing's green in the fastest
    /// class; its own leader going in a slower one. Set by the player each frame; true outside races.</summary>
    public bool ClassStarted { get; set; } = true;

    /// <summary>Not racing yet: before iRacing's green, or before his class has gone (a split start, 12-13). Also true from a
    /// caution until his class restarts (<see cref="ClassStartWatch"/>, a slower class); what the race keeps from its start
    /// on (the cars' stops) goes by <see cref="BeforeGreen"/>.</summary>
    public bool BeforeStart => State < SessionState.Racing || !ClassStarted;

    /// <summary>Before iRacing's green: the race hasn't begun. A caution later isn't before it (12-29 Motegi: the cars' stops
    /// were wiped at the caution, 6 kept of 39).</summary>
    public bool BeforeGreen => State < SessionState.Racing;

    /// <summary>A GTP as said, so its lines can be rendered ahead.</summary>
    public const string Prototype = "prototype";

    /// <summary>Another class's car as said (12-13, his: "a GTP is lapping you"): iRacing's short class name without a
    /// trailing "Class" ("GT3 Class" is "GT3"), with "a" or "an"; "a car from another class" when iRacing gives none.
    /// A GTP is "a prototype" (12-15, his: "hard to hear difference between GT3 and GTP"; Claude's word).</summary>
    public string ClassNameOf(int carIdx)
    {
        if (ClassNounOf(carIdx) is not { } name)
        {
            return "a car from another class";
        }
        // "an" before a vowel, or before a letter said with one when it starts an abbreviation ("an LMP2", "an SF Lights").
        bool abbreviation = name.Length > 1 && char.IsUpper(name[0]) && (char.IsUpper(name[1]) || char.IsDigit(name[1]));
        bool an = "AEIOU".Contains(char.ToUpperInvariant(name[0]), StringComparison.Ordinal)
            || (abbreviation && "FHLMNRSX".Contains(name[0], StringComparison.Ordinal));
        return (an ? "an " : "a ") + name;
    }

    /// <summary>The class alone, as said ("prototype", "GT3"); null when iRacing gives none.</summary>
    public string? ClassNounOf(int carIdx)
    {
        string name = Info?.Drivers.FirstOrDefault(d => d.CarIdx == carIdx)?.CarClassName.Trim() ?? "";
        if (name.EndsWith(" Class", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^" Class".Length].TrimEnd();
        }
        return name.Length == 0 ? null : name.Equals("GTP", StringComparison.OrdinalIgnoreCase) ? Prototype : name;
    }

    /// <summary>iRacing's estimated lap for a car's class; null when it gives none.</summary>
    public double? ClassLapS(Car car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return Info?.Drivers.FirstOrDefault(d => d.CarIdx == car.Idx)?.CarClassEstLapS is > 0 and { } lap ? lap : null;
    }

    /// <summary>More than one class on the grid (the pace car's isn't one).</summary>
    public bool IsMulticlass => Cars.Values.Where(c => c.ClassId != Car.NoClass).Select(c => c.ClassId).Distinct().Take(2).Count() > 1;

    /// <summary>A caution is out: iRacing's caution bits (never seen in his recordings, 12-09) or the
    /// pace car out, from "Pace car is rolling" to "Pace car in the pits" (seen live). Not the pace
    /// car's position alone: on road courses it sits off pit road all race.</summary>
    public bool CautionOut => UnderCaution || PaceCarOut;

    /// <summary>Rule 3: pit exits remembered.</summary>
    public const int MaxPitExits = 32;

    /// <summary>Where cars came off pit road (12-09: Pocono, 324 exits within 0.0002 of 0.0938).
    /// iRacing doesn't give pit exit; every car leaving teaches it.</summary>
    private readonly Queue<double> _pitExits = new();
    private readonly Queue<double> _pitExitEsts = new();
    private int _pitExitTrack;

    /// <summary>Pit exit in iRacing's estimated seconds from the line (CarIdxEstTime, the relative's
    /// clock), once 3 cars have left with one: time to it follows the corners, not just distance.</summary>
    public double? PitExitEstS => _pitExitEsts.Count < 3 ? PriorPitExitEstS : _pitExitEsts.Order().ElementAt(_pitExitEsts.Count / 2);

    /// <summary>The clock (seconds left) when his qualifying window ends, from the race plan he saved; 0 = the session's end.
    /// Set by the app.</summary>
    public double QualiWindowEndS { get; set; }

    /// <summary>Time the overall leader still has to spend in the pits (<see cref="CarPitsWatch.LeaderStopS"/>); 0 = none
    /// known. Set by the player each frame.</summary>
    public double LeaderStopS { get; set; }

    /// <summary>The leader is a lap short of one stop fewer: it can save that and skip the stop, a lap more to race (12-25, Motegi).</summary>
    public bool LeaderMaySkipStop { get; set; }

    /// <summary>The clock at pit exit from his races here (races.db, 12-14), until 3 cars leave live; set by the app.</summary>
    public double? PriorPitExitEstS { get; set; }

    /// <summary>Pit exit as a fraction of the lap, once 3 cars have left pit road on this track.</summary>
    public double? PitExitPct => MedianPct(_pitExits) ?? PriorPitExitPct;

    /// <summary>Pit entry and exit from his races here (races.db, 12-14: in the Glen AI test he pitted first, so nothing
    /// had taught them and "Box, box" never came); live learning takes over once 3 cars have pitted. Set by the app.</summary>
    public double? PriorPitEntryPct { get; set; }
    public double? PriorPitExitPct { get; set; }

    /// <summary>Where cars drove onto pit road (12-13, his: "too late to box" comes as he passes it), once 3 have.</summary>
    private readonly Queue<double> _pitEntries = new();

    /// <summary>Pit entry as a fraction of the lap, once 3 cars have driven onto pit road on this track.</summary>
    public double? PitEntryPct => MedianPct(_pitEntries) ?? PriorPitEntryPct;

    /// <summary>The median of lap fractions that may straddle the line; null under 3.</summary>
    public static double? MedianPct(IReadOnlyCollection<double> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count < 3)
        {
            return null;
        }
        double first = points.First();
        double[] near = [.. points.Select(p => first + ((p - first + 1.5) % 1) - 0.5).Order()]; // across the line
        return ((near[near.Length / 2] % 1) + 1) % 1;
    }

    /// <summary>A new track forgets pit exit and entry.</summary>
    private void CheckPitTrack()
    {
        int track = Info?.Weekend.TrackId ?? 0;
        if (track != _pitExitTrack)
        {
            _pitExits.Clear();
            _pitExitEsts.Clear();
            _pitEntries.Clear();
            _pitExitTrack = track;
        }
    }

    private void LearnPitExit(double lapDist, double? estS)
    {
        CheckPitTrack();
        if (_pitExits.Count >= MaxPitExits)
        {
            _pitExits.Dequeue();
        }
        _pitExits.Enqueue(lapDist);
        if (estS is > 0 && lapDist is > 0.01 and < 0.99) // not across the line, where the clock wraps
        {
            if (_pitExitEsts.Count >= MaxPitExits)
            {
                _pitExitEsts.Dequeue();
            }
            _pitExitEsts.Enqueue(estS.Value);
        }
    }

    private void LearnPitEntry(double lapDist)
    {
        CheckPitTrack();
        if (_pitEntries.Count >= MaxPitExits)
        {
            _pitEntries.Dequeue();
        }
        _pitEntries.Enqueue(lapDist);
    }

    /// <summary>Between the pace car leaving pit road and coming back in, this session.</summary>
    public bool PaceCarOut { get; private set; }

    /// <summary>irsdk_caution | irsdk_cautionWaving.</summary>
    public const uint CautionBits = 0x4000 | 0x8000;

    /// <summary>irsdk_greenHeld.</summary>
    public const uint GreenHeldBit = 0x0400;

    /// <summary>How pace is read (the player's settings; set by the player each frame).</summary>
    public PaceWindow PaceWindow { get; set; } = new();

    public int? LapsRemaining => DurationType switch
    {
        DurationType.Timed => EstimateLapsLeft(),
        DurationType.Laps => SessionLapsRemain,
        _ => null,
    };

    public double? PercentRemaining
    {
        get
        {
            if (DurationType == DurationType.Timed && SessionTimeTotal > 0)
            {
                return LeaderFinished ? 0 : SessionTimeRemain / SessionTimeTotal;
            }
            if (DurationType == DurationType.Laps && SessionLapsTotal > 0 && LapsRemaining is { } laps)
            {
                return (double)laps / SessionLapsTotal;
            }
            return null;
        }
    }

    /// <summary>His laps to the flag, the one he's on included, counted from its start (fuel, 12-18). A lap race's
    /// count is the leader's (its lap included), so just before his own line, the leader already across, it's one short
    /// for him (the 1.1-lap reserve hid that until it left the fuel comparison): his laps are where he'll be when the
    /// leader finishes, as in a timed race. Without the leader's pace, the count as it is.</summary>
    public int? HisLapsLeft => DurationType switch
    {
        _ when LeaderFinished => 1,
        DurationType.Timed => EstimateLapsLeft(),
        DurationType.Laps when SessionLapsRemain >= 1 && LeaderPace() is ({ } leader, { } lap) => HisLaps(leader, lap, SessionLapsRemain),
        DurationType.Laps => SessionLapsRemain,
        _ => null,
    };

    /// <summary><see cref="HisLapsLeft"/> with <paramref name="stopS"/> of a stop he's about to make taken off his driving
    /// time (his, 12-20, the Glen: "not sure why I had > 1 lap spare"; 86 laps counted, 85 driven). A timed race only: in a
    /// lap race the leader's own stops move the end as well, and they aren't counted.</summary>
    public int? HisLapsLeftAfterStop(double stopS)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stopS);
        return DurationType == DurationType.Timed && !LeaderFinished && LeaderPace() is ({ } leader, { } lap)
            ? HisLaps(leader, lap, LeaderLaps(leader, lap), stopS)
            : HisLapsLeft;
    }

    /// <summary>Timed race: his laps left (12-10, his). The leader ends the race: the leader's laps left at its
    /// typical lap (<see cref="PaceWindow"/>, the middle 3 of its last 5 green laps; its best lap before it has
    /// one), from where it is now; his are those he drives in that time (12-15: a GT3 was given the GTPs' laps, and
    /// laps down were taken off though they don't shorten his race). The "+ 1" is the finish rule. Pit stops still to come aren't counted yet (backlog). Null without P1 or a lap time.</summary>
    public int? EstimateLapsLeft() =>
        LeaderFinished ? 1 : LeaderPace() is ({ } leader, { } lap) ? HisLaps(leader, lap, LeaderLaps(leader, lap)) : null;

    /// <summary>Timed race on a border (his, 12-18 after Monza: "how unlikely it is that the leader causes another lap"):
    /// how much quicker a lap than its typical the leader must be to finish one more lap before the clock runs out,
    /// seconds; only when that lap would be one more of his too. Null in a lap race, without the leader's pace, or with
    /// the clock run out.</summary>
    public double? ExtraLapGainS()
    {
        if (DurationType != DurationType.Timed || LeaderFinished || RaceClockS <= 0 || LeaderPace() is not ({ } leader, { } lap))
        {
            return null;
        }
        int laps = LeaderLaps(leader, lap);
        double toLastLine = laps - leader.LapDist; // its last line now comes after the clock runs out
        double driveS = Math.Max(0, RaceClockS - LeaderStopS);
        if (toLastLine <= 0 || HisLaps(leader, lap, laps + 1) <= HisLaps(leader, lap, laps))
        {
            return null;
        }
        return lap - (driveS / toLastLine);
    }

    /// <summary>Timed race: could he have one more lap to drive than counted (his, 12-25, Road America: a lap of fuel carried for an extra
    /// lap that needed 1:50s, 2:02.3 the race's fastest: "the extra lap was not a threat at any moment")? The leader quicker by
    /// <paramref name="borderS"/> a lap, or running its best lap every lap if that's more; he quicker by the border; or a leader a lap
    /// short of the flag that saves it and skips the stop (<see cref="LeaderMaySkipStop"/>). True while the leader's pace isn't known: the safe side.</summary>
    /// <param name="borderS">Seconds a lap.</param>
    /// <param name="stopS">Of a stop he's about to make, as <see cref="HisLapsLeftAfterStop"/>.</param>
    public bool ExtraLapPossible(double borderS, double stopS)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(borderS);
        ArgumentOutOfRangeException.ThrowIfNegative(stopS);
        if (LeaderFinished)
        {
            return false;
        }
        if (LeaderPace() is not ({ } leader, { } lap) || LeaderMaySkipStop)
        {
            return true;
        }
        int counted = HisLaps(leader, lap, LeaderLaps(leader, lap), stopS);
        double quick = Math.Min(lap - borderS, leader.BestLap(SessionNum)?.LapTimeS ?? lap);
        return quick <= 0 || HisLaps(leader, quick, LeaderLaps(leader, quick), stopS) > counted
            || HisLaps(leader, lap, LeaderLaps(leader, lap), stopS, borderS) > counted;
    }

    /// <summary>The overall leader, who ends the race whatever its class (12-13, his: "need to use the overall leader"),
    /// and its lap; null without either.</summary>
    private (Car Leader, double LapS)? LeaderPace()
    {
        Car? leader = OverallLeaderIdx is { } overall ? Cars.GetValueOrDefault(overall)
            : Positions.TryGetValue(1, out int leaderIdx) ? Cars.GetValueOrDefault(leaderIdx) : null;
        return leader is not null && PaceS(leader) is { } lap && lap > 0 ? (leader, lap) : null;
    }

    /// <summary>The overall leader's car; null when it isn't known.</summary>
    public Car? OverallLeader => LeaderPace()?.Leader;

    /// <summary>The leader's laps left as if it had no stop to make.</summary>
    public int? LeaderLapsWithoutStops() =>
        DurationType == DurationType.Timed && !LeaderFinished && LeaderPace() is ({ } leader, { } lap) ? LeaderLaps(leader, lap, RaceClockS) : null;

    /// <summary>The leader's laps left at <paramref name="lapS"/>, the one it's on included, "+ 1" for the finish rule; what
    /// it still has to spend in the pits isn't driving time (12-25, Motegi: a race counted a lap long, 3 L too much).</summary>
    private int LeaderLaps(Car leader, double lapS) => LeaderLaps(leader, lapS, Math.Max(0, RaceClockS - LeaderStopS));

    private static int LeaderLaps(Car leader, double lapS, double clockS)
    {
        double doneThisLap = leader.LapDist * lapS;
        return clockS < lapS - doneThisLap ? 1 : (int)((clockS + doneThisLap) / lapS) + 1;
    }

    /// <summary>A timed race's clock: before the green its whole length (12-23: on the grid iRacing's time left is the
    /// gridding countdown, so with a P1 there, from qualifying, the 12-09 F4 race at the Red Bull Ring counted about one lap
    /// for the incident allowance and the grid's fuel plan); the time left after.</summary>
    public double RaceClockS =>
        IsRace && State is SessionState.GetInCar or SessionState.Warmup or SessionState.ParadeLaps ? SessionTimeTotal : SessionTimeRemain;

    private double? PaceS(Car car) => PaceWindow.TypicalS(car, SessionNum) ?? car.BestLap(SessionNum)?.LapTimeS;

    /// <summary>The laps he drives until the leader is done, the one he's on included: where he'll be on track when it
    /// finishes, at his pace (the leader's until he has a lap time: more laps, the safe side for fuel), then to the end of
    /// that lap. Never past the leader's lap count. <paramref name="stopS"/>: time of it he spends in the pits;
    /// <paramref name="quickerS"/>: a lap, than his pace.</summary>
    private int HisLaps(Car leader, double leaderLapS, int leaderLaps, double stopS = 0, double quickerS = 0)
    {
        if (PlayerCar is not { } me || me.Idx == leader.Idx)
        {
            return Math.Max(leaderLaps, 1);
        }
        double endS = Math.Max(0, ((leaderLaps - leader.LapDist) * leaderLapS) + LeaderStopS - stopS);
        double mine = PaceS(me) is { } pace && pace > quickerS ? pace - quickerS : leaderLapS;
        int laps = (int)Math.Ceiling(Math.Max(me.LapDist, 0) + (endS / mine) - 1e-9);
        int most = leaderLaps + Math.Max(0, leader.EventLapsCompleted - me.EventLapsCompleted);
        return Math.Clamp(laps, 1, Math.Max(most, 1));
    }

    public static Session FromFrame(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        SessionEntry entry = frame.Info.FindSession(frame.SessionNum)
            ?? throw new CorruptRecordingException(
                $"tick {frame.SessionTick}: no YAML session for SessionNum {frame.SessionNum}");
        DurationType duration = DurationTypes.Parse(entry.SessionLaps);
        SessionType type = SessionTypes.Parse(entry.SessionType);
        Dictionary<int, Car> cars = Car.CarsFromFrame(frame, racersInWorld: type.IsRace());
        if (type.IsRace() && frame.SessionState is SessionState.Checkered or SessionState.CoolDown)
        {
            RankOfficial(cars); // after the leader's flag (12-23): finished cars head for the garage and leave the track
        }
        else if (type.IsRace())
        {
            RankOnTrack(cars);
        }
        RankInClass(cars);
        return new Session
        {
            SubSessionId = frame.Info.Weekend.SubSessionId,
            SessionUid = frame.SessionUniqueId,
            SessionId = frame.Info.Weekend.SessionId,
            SessionNum = frame.SessionNum,
            SessionTime = frame.SessionTime,
            SessionTick = frame.SessionTick,
            SessionType = type,
            DurationType = duration,
            SessionTimeTotal = frame.SessionTimeTotal,
            SessionTimeRemain = frame.SessionTimeRemain,
            SessionLapsTotal = duration == DurationType.Laps
                ? int.Parse(entry.SessionLaps, System.Globalization.CultureInfo.InvariantCulture)
                : 0,
            SessionLapsRemain = frame.SessionLapsRemainEx,
            PlayerCarIdx = frame.PlayerCarIdx,
            Flags = SessionFlagsExtensions.FromRaw(frame.SessionFlags),
            Cars = cars,
            Unplaced = Car.UnplacedFromFrame(frame, cars),
            Drivers = Driver.FromInfo(frame.Info),
            Positions = PositionsOf(cars, frame.PlayerCarIdx),
            OverallLeaderIdx = cars.Values.FirstOrDefault(c => c.OverallPosition == 1)?.Idx,
            PaceCarOnPitRoad = PaceCarOnPitRoadOf(frame),
            PaceCarLapDist = PaceCarOnPitRoadOf(frame) is not null && frame.Info.PaceCarIdx is { } pace && pace < frame.CarIdxLapDistPct.Count
                && frame.CarIdxLapDistPct[pace] >= 0 ? frame.CarIdxLapDistPct[pace] : null,
            State = frame.SessionState,
            PlayerInCar = frame.IsOnTrack,
            PlayerIncidents = frame.PlayerIncidents,
            PlayerLastLapS = frame.PlayerLastLapS,
            IncidentLimits = frame.Info.Weekend.Incidents ?? IncidentLimits.None,
            TrackLengthM = frame.Info.Weekend.TrackLengthM,
            Info = frame.Info,
            TrackWetness = frame.TrackWetness,
            Precipitation = frame.Precipitation,
            PlayerTireCompound = frame.PlayerTireCompound,
            WetCompounds = frame.Info.WetCompounds ?? [],
            InPitStall = frame.InPitStall,
            PitStopActive = frame.PitStopActive,
            PitServiceStatus = frame.PitServiceStatus,
            PitService = frame.PitService,
            PitFuelL = frame.PitFuelL,
            YawRateRadS = frame.YawRateRadS,
            SpeedMs = frame.SpeedMs,
            FuelLevelL = frame.FuelLevelL,
            UnderCaution = (frame.SessionFlags & CautionBits) != 0,
            GreenHeld = (frame.SessionFlags & GreenHeldBit) != 0,
            PitsOpen = frame.PitsOpen,
            TireSetLimit = frame.TireSetLimit,
            TireSetsAvailable = frame.TireSetsAvailable,
            TireSetsUsed = frame.TireSetsUsed,
            PlayerOnPitRoad = frame.PlayerCarIdx >= 0 && frame.PlayerCarIdx < frame.CarIdxOnPitRoad.Count
                && frame.CarIdxOnPitRoad[frame.PlayerCarIdx],
            PitRepairLeftS = frame.PitRepairLeftS,
            PitOptRepairLeftS = frame.PitOptRepairLeftS,
        };
    }

    public void HandleFrame(Session newSession)
    {
        ArgumentNullException.ThrowIfNull(newSession);
        Events.Clear();
        DetectSessionChange(newSession);
        DetectFlagChanges(newSession);
        DetectPaceCar(newSession);
        DetectSessionTiming(newSession);
        UpdateSession(newSession);

        foreach ((int idx, Car newCar) in newSession.Cars)
        {
            Cars.TryAdd(idx, newCar);
        }
        foreach ((int idx, Car car) in Cars)
        {
            // Cars missing from this frame keep their state (Car.InFrame tells), but his own is out of the world.
            if (newSession.Cars.TryGetValue(idx, out Car? newCar))
            {
                car.HandleFrame(newCar, CautionOut, timeFirstLap: !IsRace);
                if (car.Events.Contains(CarEvent.LeftPitRoad))
                {
                    LearnPitExit(car.LapDist, car.EstTimeS);
                }
                if (car.Events.Contains(CarEvent.EnteredPitRoad))
                {
                    LearnPitEntry(car.LapDist);
                }
            }
            else
            {
                car.Events.Clear();
                if (idx == newSession.PlayerCarIdx)
                {
                    car.LeaveWorld();
                }
            }
        }
        FollowUnplaced(newSession);
    }

    /// <summary>Each car with no place keeps its history (its out lap, its speed) from frame to frame, starting from what's
    /// known of it. Placed, it's the one in <see cref="Cars"/> again, told only whether it's on its out lap: the laps timed
    /// before that aren't, as a race opens on qualifying's (12-25: six races said another pace with them).</summary>
    private void FollowUnplaced(Session newSession)
    {
        if (Events.OfType<SessionChanged>().Any())
        {
            Unplaced.Clear();
        }
        foreach ((int idx, Car now) in newSession.Cars)
        {
            if (Unplaced.Remove(idx, out Car? followed))
            {
                followed.HandleFrame(now, CautionOut, timeFirstLap: true);
                Cars[idx].OnOutLapAs(followed);
            }
        }
        foreach ((int idx, Car newCar) in newSession.Unplaced)
        {
            if (!Unplaced.TryGetValue(idx, out Car? car))
            {
                // A copy: the one in Cars stays as it was when it lost its place, as a car missing from the frame does.
                car = Cars.TryGetValue(idx, out Car? known) ? known.Copy() : newCar;
                Unplaced[idx] = car;
            }
            car.HandleFrame(newCar, CautionOut, timeFirstLap: true);
        }
        foreach (Car gone in Unplaced.Values.Where(c => !newSession.Unplaced.ContainsKey(c.Idx)))
        {
            gone.Events.Clear();
            gone.LeaveWorld();
        }
    }

    /// <summary>The flag as iRacing gives it, except a drop with the car stopped in the box holds for <see cref="StallHeldS"/>.</summary>
    private bool StallHeld(Session newSession)
    {
        if (newSession.InPitStall || !InPitStall || newSession.SpeedMs > StallLeftMps)
        {
            _stallDownAt = null;
            return newSession.InPitStall;
        }
        _stallDownAt ??= newSession.SessionTime;
        bool held = newSession.SessionTime >= _stallDownAt.Value && newSession.SessionTime - _stallDownAt.Value < StallHeldS;
        if (!held)
        {
            _stallDownAt = null;
        }
        return held;
    }

    private void UpdateSession(Session newSession)
    {
        SubSessionId = newSession.SubSessionId;
        SessionUid = newSession.SessionUid;
        SessionId = newSession.SessionId;
        SessionNum = newSession.SessionNum;
        SessionTime = newSession.SessionTime;
        SessionTick = newSession.SessionTick;
        SessionType = newSession.SessionType;
        DurationType = newSession.DurationType;
        SessionTimeTotal = newSession.SessionTimeTotal;
        SessionTimeRemain = newSession.SessionTimeRemain;
        SessionLapsTotal = newSession.SessionLapsTotal;
        SessionLapsRemain = newSession.SessionLapsRemain;
        PlayerCarIdx = newSession.PlayerCarIdx;
        if (Flags.HasFlag(SessionFlags.Debris) && !newSession.Flags.HasFlag(SessionFlags.Debris))
        {
            _debrisOffAt = newSession.SessionTime;
        }
        Flags = newSession.Flags;
        State = newSession.State;
        PlayerInCar = newSession.PlayerInCar;
        PlayerIncidents = newSession.PlayerIncidents;
        PlayerLastLapS = newSession.PlayerLastLapS;
        IncidentLimits = newSession.IncidentLimits;
        TrackLengthM = newSession.TrackLengthM;
        Info = newSession.Info;
        TrackWetness = newSession.TrackWetness;
        Precipitation = newSession.Precipitation;
        PlayerTireCompound = newSession.PlayerTireCompound;
        WetCompounds = newSession.WetCompounds;
        InPitStall = StallHeld(newSession);
        PitStopActive = newSession.PitStopActive;
        PitServiceStatus = newSession.PitServiceStatus;
        PlayerOnPitRoad = newSession.PlayerOnPitRoad;
        PitService = newSession.PitService;
        PitFuelL = newSession.PitFuelL;
        YawRateRadS = newSession.YawRateRadS;
        SpeedMs = newSession.SpeedMs;
        FuelLevelL = newSession.FuelLevelL;
        UnderCaution = newSession.UnderCaution;
        GreenHeld = newSession.GreenHeld;
        PitsOpen = newSession.PitsOpen;
        TireSetLimit = newSession.TireSetLimit;
        TireSetsAvailable = newSession.TireSetsAvailable;
        TireSetsUsed = newSession.TireSetsUsed;
        PitRepairLeftS = newSession.PitRepairLeftS;
        PitOptRepairLeftS = newSession.PitOptRepairLeftS;
        Positions = PositionsOf(newSession.Cars, newSession.PlayerCarIdx);
        OverallLeaderIdx = newSession.Cars.Values.FirstOrDefault(c => c.OverallPosition == 1)?.Idx;
        PaceCarOnPitRoad = newSession.PaceCarOnPitRoad;
        PaceCarLapDist = newSession.PaceCarLapDist;
        foreach ((int idx, Driver driver) in newSession.Drivers)
        {
            Drivers[idx] = driver;
        }
    }

    /// <summary>A switch to another session or server must hold this long (ticks, 60 a second)
    /// before it counts (12-09: four "session changed" live while his car loaded at Daytona, none
    /// in the recording; ticks were missing there).</summary>
    public const int SwitchHoldTicks = 60;

    /// <summary>The session and server a frame switched to, and the tick it was first seen.</summary>
    private (int Num, int Sub, int SinceTick)? _pendingSwitch;

    /// <summary>The clock going back this far in a session with no server (sub-session 0) is a new run.</summary>
    public const double RestartBackS = 5;

    /// <summary>A restarted AI race or offline session (his OK, 12-23; the Ricard pit test 12-22: one Soma, the race restarted,
    /// and the plan and its stops carried over): sub-session 0 and session 0 every time, so only the session clock going back
    /// tells (259.5 s, then 69.3). A hosted or official race has a real sub-session id, so a rejoin keeps its state.</summary>
    public bool Restarted(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return SubSessionId == 0 && frame.Info.Weekend.SubSessionId == 0 && frame.SessionNum == SessionNum
            && frame.SessionTime < SessionTime - RestartBackS;
    }

    /// <summary>True while a frame names another session or server that hasn't held for
    /// <see cref="SwitchHoldTicks"/>: the frame is skipped. A glitch that flips back clears it.</summary>
    public bool SwitchPending(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        int num = frame.SessionNum, sub = frame.Info.Weekend.SubSessionId;
        if (num == SessionNum && sub == SubSessionId)
        {
            _pendingSwitch = null;
            return false;
        }
        if (_pendingSwitch is not { } pending || pending.Num != num || pending.Sub != sub || frame.SessionTick < pending.SinceTick)
        {
            _pendingSwitch = (num, sub, frame.SessionTick);
            return true;
        }
        return frame.SessionTick - pending.SinceTick < SwitchHoldTicks;
    }

    private void DetectSessionChange(Session newSession)
    {
        if (SessionNum != newSession.SessionNum || SubSessionId != newSession.SubSessionId)
        {
            Events.Add(new SessionChanged(SessionUid, newSession.SessionUid));
        }
    }

    /// <summary>Pace car out on the track, off pit road = rolling; anything else = in (Chris, 12-08; 12-10: parked at
    /// pit exit is in). Not across a
    /// session change, and not through a frame where it's not in the world.</summary>
    private void DetectPaceCar(Session newSession)
    {
        if (PaceCarOnPitRoad is { } was && newSession.PaceCarOnPitRoad is { } now && was != now
            && !Events.OfType<SessionChanged>().Any())
        {
            Events.Add(new PaceCarMoved(Rolling: !now));
            PaceCarOut = !now;
        }
        if (Events.OfType<SessionChanged>().Any())
        {
            PaceCarOut = false;
        }
    }

    /// <summary>Marks said in practice and qualifying, in seconds left (Chris, 12-09; the marks are Claude's).</summary>
    public static readonly IReadOnlyList<int> SessionMarksS = [600, 300, 60];

    /// <summary>The gridding countdown, in seconds left (Chris, 12-09); in the car on the grid too (12-10, his).</summary>
    public static readonly IReadOnlyList<int> GriddingMarksS = [60, 30, 15, 10, 5, 3, 2, 1];

    /// <summary>Session timing (Chris, 12-09, DRE-style). Recordings 12-08: a race's gridding is
    /// SessionState GetInCar, about two minutes; SessionTimeRemain counts it down in a timed race
    /// only (a lap race holds 604800 there). Practice and qualifying count down while Racing.
    /// -1 is iRacing's "no time" for a frame or two at a session start.</summary>
    private void DetectSessionTiming(Session newSession)
    {
        bool gridding = newSession.IsRace && newSession.State == SessionState.GetInCar;
        if (gridding && State != SessionState.GetInCar && !newSession.PlayerInCar)
        {
            Events.Add(new GriddingOpened());
        }
        if (newSession.IsRace && State == SessionState.GetInCar && newSession.State != SessionState.GetInCar
            && !Events.OfType<SessionChanged>().Any())
        {
            Events.Add(new GriddingClosed()); // a heads up in or out of the car (Chris, 12-09)
        }
        if (Events.OfType<SessionChanged>().Any() || SessionTimeRemain < 0 || newSession.SessionTimeRemain < 0)
        {
            return;
        }
        IReadOnlyList<int> marks = (gridding, newSession.IsRace, newSession.State) switch
        {
            (true, _, _) when newSession.SessionTimeRemain < newSession.SessionTimeTotal => GriddingMarksS,
            (false, false, SessionState.Racing) => SessionMarksS,
            _ => [],
        };
        // Qualifying counts to his window's end, not the session's (his, 12-14 and 12-25: "it should use the race briefing
        // data"; Motegi, window end 5:00, "10 minutes left" with 5 left).
        double endS = newSession.SessionType == SessionType.OpenQualify && QualiWindowEndS < newSession.SessionTimeTotal
            ? Math.Max(0, QualiWindowEndS) : 0;
        double before = SessionTimeRemain - endS, now = newSession.SessionTimeRemain - endS;
        // Several marks passed in one step (a stall): only the last is current.
        int? passed = marks.Where(markS => before > markS && now <= markS)
            .Select(markS => (int?)markS).Min();
        if (passed is { } seconds)
        {
            Events.Add(new TimeLeftPassed(seconds, newSession.SessionType, gridding));
        }
    }

    private static bool? PaceCarOnPitRoadOf(Frame frame)
    {
        if (frame.Info.PaceCarIdx is not { } idx || idx >= frame.CarIdxOnPitRoad.Count || idx >= frame.CarIdxTrackSurface.Count)
        {
            return null;
        }
        // In unless it's on the racing surface (12-10 Charlotte: off pit road but parked at pit exit, "approaching
        // pits", all race; read as rolling, the race went silent as a caution).
        return (TrackSurface)frame.CarIdxTrackSurface[idx] switch
        {
            TrackSurface.NotInWorld => null,
            TrackSurface.OnTrack => frame.CarIdxOnPitRoad[idx],
            _ => true,
        };
    }

    private void DetectFlagChanges(Session newSession)
    {
        if (Flags != newSession.Flags)
        {
            Events.Add(new FlagsChanged(Flags, newSession.Flags));
        }
    }

    /// <summary>Race position = order on track (Chris, 12-08): laps completed + distance into the
    /// lap, highest first. iRacing's CarIdxPosition (kept as OfficialPosition) lags passes by up to
    /// a few seconds after the line. Cars not on track go last, in iRacing's order.</summary>
    internal static void RankOnTrack(Dictionary<int, Car> cars)
    {
        ArgumentNullException.ThrowIfNull(cars);
        List<Car> order = [.. cars.Values];
        order.Sort(static (a, b) =>
        {
            bool aOn = a.IsOnTrackForOrder, bOn = b.IsOnTrackForOrder;
            if (aOn != bOn)
            {
                return aOn ? -1 : 1;
            }
            int byDistance = aOn ? b.RaceDistance.CompareTo(a.RaceDistance) : 0;
            return byDistance != 0 ? byDistance : a.OfficialPosition.CompareTo(b.OfficialPosition);
        });
        for (int i = 0; i < order.Count; i++)
        {
            order[i].Position = i + 1;
            order[i].OverallPosition = i + 1;
        }
    }

    /// <summary>After the leader's checkered, iRacing's order (12-23; the Glen 12-15, Ricard 12-22): the cars that finish
    /// drive off to the garage and leave the track, and ranked on track each one dropped behind him, a place gained that
    /// wasn't ("Gap to P19 ahead" as iRacing had him P21). iRacing keeps every finished car's place (Ricard, 5875 s: 16 cars
    /// gone, all placed). Unplaced cars go last.</summary>
    internal static void RankOfficial(Dictionary<int, Car> cars)
    {
        ArgumentNullException.ThrowIfNull(cars);
        List<Car> order = [.. cars.Values.OrderBy(c => c.OfficialPosition > 0 ? c.OfficialPosition : int.MaxValue).ThenBy(c => c.Idx)];
        for (int i = 0; i < order.Count; i++)
        {
            order[i].Position = i + 1;
            order[i].OverallPosition = i + 1;
        }
    }

    /// <summary>Multiclass (his, 12-13: "always position in class"): each car's <see cref="Car.Position"/> becomes
    /// its place among the cars of its class, in the order it already has (on track in a race, iRacing's otherwise).
    /// Unplaced cars (position 0) stay 0. A session with one class is left exactly as it was.</summary>
    internal static void RankInClass(Dictionary<int, Car> cars)
    {
        ArgumentNullException.ThrowIfNull(cars);
        if (cars.Values.Where(c => c.ClassId != Car.NoClass).Select(c => c.ClassId).Distinct().Count() <= 1)
        {
            return;
        }
        foreach (IGrouping<int, Car> cls in cars.Values.Where(c => c.Position > 0).GroupBy(c => c.ClassId))
        {
            int place = 0;
            foreach (Car car in cls.OrderBy(c => c.Position))
            {
                car.Position = ++place;
            }
        }
    }

    /// <summary>{position: car idx} for the cars of his class (every car in a one-class session); a car of
    /// another class has a place in its own class only, so it isn't listed.</summary>
    private static Dictionary<int, int> PositionsOf(Dictionary<int, Car> cars, int playerIdx)
    {
        var positions = new Dictionary<int, int>(cars.Count);
        int? myClass = cars.TryGetValue(playerIdx, out Car? me) ? me.ClassId : null;
        foreach (Car car in cars.Values)
        {
            if (myClass is null || car.ClassId == myClass)
            {
                positions[car.Position] = car.Idx;
            }
        }
        return positions;
    }
}
