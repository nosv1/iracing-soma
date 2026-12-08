namespace Soma;

/// <summary>The session as of the latest frame. One instance lives for the run; each
/// frame builds a throwaway one with <see cref="FromFrame"/> and merges it in.</summary>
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
    public Dictionary<int, Car> Cars { get; init; } = [];
    public Dictionary<int, Driver> Drivers { get; init; } = [];
    /// <summary>{position: car idx}</summary>
    public Dictionary<int, int> Positions { get; private set; } = [];
    /// <summary>Events noticed on the latest frame; cleared every frame.</summary>
    public List<SessionEvent> Events { get; } = [];

    public Car? PlayerCar => Cars.GetValueOrDefault(PlayerCarIdx);
    public bool IsRace => SessionType.IsRace();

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
                return SessionTimeRemain / SessionTimeTotal;
            }
            if (DurationType == DurationType.Laps && SessionLapsTotal > 0 && LapsRemaining is { } laps)
            {
                return (double)laps / SessionLapsTotal;
            }
            return null;
        }
    }

    /// <summary>Timed race: laps left at the leader's best-lap pace, from where the leader
    /// is now. The "+ 1" is the finish rule, not yet measured. Null without P1 or a best lap.</summary>
    public int? EstimateLapsLeft()
    {
        if (!Positions.TryGetValue(1, out int leaderIdx) || !Cars.TryGetValue(leaderIdx, out Car? leader))
        {
            return null;
        }
        if (leader.BestLap(SessionNum)?.LapTimeS is not { } best || best <= 0)
        {
            return null;
        }
        double doneThisLap = leader.LapDist * best;
        if (SessionTimeRemain < best - doneThisLap)
        {
            return 1;
        }
        return (int)((SessionTimeRemain + doneThisLap) / best) + 1;
    }

    public static Session FromFrame(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        SessionEntry entry = frame.Info.FindSession(frame.SessionNum)
            ?? throw new CorruptRecordingException(
                $"tick {frame.SessionTick}: no YAML session for SessionNum {frame.SessionNum}");
        DurationType duration = DurationTypes.Parse(entry.SessionLaps);
        Dictionary<int, Car> cars = Car.CarsFromFrame(frame);
        return new Session
        {
            SubSessionId = frame.Info.Weekend.SubSessionId,
            SessionUid = frame.SessionUniqueId,
            SessionId = frame.Info.Weekend.SessionId,
            SessionNum = frame.SessionNum,
            SessionTime = frame.SessionTime,
            SessionTick = frame.SessionTick,
            SessionType = SessionTypes.Parse(entry.SessionType),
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
            Drivers = Driver.FromInfo(frame.Info),
            Positions = PositionsOf(cars),
        };
    }

    public void HandleFrame(Session newSession)
    {
        ArgumentNullException.ThrowIfNull(newSession);
        Events.Clear();
        DetectSessionChange(newSession);
        DetectFlagChanges(newSession);
        UpdateSession(newSession);

        foreach ((int idx, Car newCar) in newSession.Cars)
        {
            Cars.TryAdd(idx, newCar);
        }
        foreach ((int idx, Car car) in Cars)
        {
            // Cars missing from this frame keep their state (dropped out; not handled yet).
            if (newSession.Cars.TryGetValue(idx, out Car? newCar))
            {
                car.HandleFrame(newCar);
            }
            else
            {
                car.Events.Clear();
            }
        }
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
        Flags = newSession.Flags;
        Positions = PositionsOf(newSession.Cars);
        foreach ((int idx, Driver driver) in newSession.Drivers)
        {
            Drivers[idx] = driver;
        }
    }

    private void DetectSessionChange(Session newSession)
    {
        if (SessionNum != newSession.SessionNum || SubSessionId != newSession.SubSessionId)
        {
            Events.Add(new SessionChanged(SessionUid, newSession.SessionUid));
        }
    }

    private void DetectFlagChanges(Session newSession)
    {
        if (Flags != newSession.Flags)
        {
            Events.Add(new FlagsChanged(Flags, newSession.Flags));
        }
    }

    private static Dictionary<int, int> PositionsOf(Dictionary<int, Car> cars)
    {
        var positions = new Dictionary<int, int>(cars.Count);
        foreach (Car car in cars.Values)
        {
            positions[car.Position] = car.Idx;
        }
        return positions;
    }
}
