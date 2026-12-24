namespace Soma;

/// <summary>What a leave-the-pits count protects (12-20, his: "first priority is to not get lapped by leader, but then if
/// there's a position behind me ... it's possible to come out ahead of them").</summary>
internal enum LeaveFor
{
    Lap,
    Place,
}

/// <summary>Leave the pits or lose a lap (Chris, 12-09 Pocono: "a must-leave countdown for when we're
/// repairing damage and the pace car is coming around the final corner"). In the stall with repairs
/// running: the time until a threat reaches pit exit, less his drive out. The threat is the pace car
/// under caution (the field is behind it), else his class leader and the car behind him on his lap. Pit exit is learned
/// from cars leaving pit road. Checked on his two long Pocono stops: he left with 18 s of this margin and was out about
/// 15 s before the pace car; the real drive out was 12 s against 9.5 s at the limit (the launch).
/// <para>Under green (his rules, 12-20, after being lapped at the Glen's last pit exit "when I thought I left on time": Soma
/// was 2 s late on the leader and his out lap cost 4 to 5 s more): zero is early enough to stay ahead through his out lap,
/// <see cref="CushionS"/> + <see cref="OutLapPercent"/> of his lap + what the car gains on him in a lap; just the cushion when it's due to pit
/// within <see cref="DueLaps"/> (it'll stop behind him). The leader first, then the place; the count runs to the earliest
/// it can still make. Too late for the leader with repairs left: "Let the leader by", a string of cars as one. Once a
/// count has run out in a stop, only the leader counts again.</para></summary>
internal sealed class PitLeaveWatch
{
    /// <summary>Marks in seconds left to leave (Claude's, 12-09); set on the page.</summary>
    public static readonly IReadOnlyList<int> DefaultMarksS = [30, 10, 5, 3, 2, 1];

    /// <summary>Getting going from the stall, on top of the drive at the limit: median of 8 clean stops (12-11), may
    /// differ by car.</summary>
    public const double DefaultLaunchS = 2.1;

    /// <summary>Soma's error on when a car reaches pit exit (the Glen 12-20: 2 s late); set on the page.</summary>
    public const double DefaultCushionS = 2;

    /// <summary>The same against the pace car (his, 12-23, Talladega: "add a small little cushion"): there was none, and "Go
    /// now" would have put him out 0.7 s behind it, his getaway slower than <see cref="DefaultLaunchS"/>. Covers that and his
    /// reaction; set on the page.</summary>
    public const double DefaultCautionCushionS = 3;

    /// <summary>What his out lap costs against his typical lap, the limiter taken out, percent (the Glen 12-20: 4 to 5 s of
    /// a 104 s lap; his: "some percent of the lap time for the moment", until it's measured per track); set on the page.</summary>
    public const double DefaultOutLapPercent = 4;

    /// <summary>A car whose stint is this close to its longest this race is about to pit.</summary>
    public const int DueLaps = 2;

    /// <summary>Past zero by this much, still in the stall with repairs left: too late, let them by.</summary>
    public const double TooLateS = 3;

    /// <summary>The margin jumping up by this much is the car past pit exit and a lap away again.</summary>
    private const double LapAroundS = 20;

    /// <summary>Rule 3: cars and stops remembered.</summary>
    public const int MaxCars = 64, MaxStops = 32;

    private const double KphToMps = 1 / 3.6;

    public IReadOnlyList<int> MarksS { get; set; } = DefaultMarksS;
    public double LaunchS { get; set; } = DefaultLaunchS;
    public double CushionS { get; set; } = DefaultCushionS;
    public double CautionCushionS { get; set; } = DefaultCautionCushionS;
    public double OutLapPercent { get; set; } = DefaultOutLapPercent;

    /// <summary>A car about to pass pit exit: when, and how much margin he has against it.</summary>
    private sealed record Threat(int CarIdx, double ToExitS, double MarginS, LeaveFor For, int Position);

    private double? _marginS;
    private int? _targetIdx;
    private Threat? _target;
    private int _lowestSaid = int.MaxValue;
    private (double Dist, double Time)? _pacePrev;
    private double? _paceLapsPerS;
    private bool _spareSaid, _letBySaid;
    /// <summary>The cars whose count ran out this stop. From then on only they count, as they come round again (his, 12-20:
    /// "if I've let P1 go and the position to stay ahead go, I'm going to let everybody else go too. Until the leader or the
    /// position comes back around"; the Glen's 4-minute stop had counted P11, P12, P13 in turn).</summary>
    private readonly HashSet<int> _missed = [];
    /// <summary>Each car's laps done when it drove onto pit road, this session.</summary>
    private readonly Dictionary<int, List<int>> _pitLaps = [];

    /// <summary>The count is being said: from its first mark until "Go now", or until it no longer applies. The repair
    /// countdown is quiet meanwhile (his, 12-23: "prioritize the leave before pace car time, and then when that expires,
    /// resume the count for the repair time").</summary>
    public bool Counting => _marginS is > 0 && _lowestSaid is > 0 and < int.MaxValue;

    /// <summary>The next mark's line while a count runs, to render ahead ("Leave in 30 to stay ahead of P7"); null without one.</summary>
    public EventFact? Next { get; private set; }

    public EventFact? Update(Session session)
    {
        EventFact? said = Watch(session);
        Next = _marginS is { } left && _target is { } target && MarksS.Where(m => m < left && m < _lowestSaid).Select(m => (int?)m).Max() is { } mark
            ? new LeaveFact(mark, First: _lowestSaid == int.MaxValue) { For = target.For, Position = target.Position }
            : null;
        return said;
    }

    private EventFact? Watch(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        TrackPaceCar(session);
        TrackStops(session);
        _spareSaid &= session.InPitStall;
        _letBySaid &= session.InPitStall;
        if (!session.InPitStall)
        {
            _missed.Clear();
        }
        List<Threat> threats = Threats(session);
        Threat? target = threats.Where(t => t.MarginS >= 0).MinBy(t => t.MarginS)
            ?? threats.FirstOrDefault(t => t.CarIdx == _targetIdx) ?? threats.FirstOrDefault(t => t.For == LeaveFor.Lap);
        // Only while leaving is his call: required repairs that run past it mean the lap is gone
        // whatever he does (12-09 Bugatti: "Go now" with 6 minutes of repairs left).
        if (target is null || session.PitRepairLeftS > Math.Max(0, target.MarginS))
        {
            (_marginS, _targetIdx, _lowestSaid) = (null, null, int.MaxValue);
            return null;
        }
        if (target.CarIdx != _targetIdx)
        {
            (_marginS, _targetIdx, _lowestSaid) = (null, target.CarIdx, int.MaxValue);
        }
        double? before = _marginS;
        _target = target;
        _marginS = target.MarginS;
        if (before is { } was && target.MarginS > was + LapAroundS)
        {
            _lowestSaid = int.MaxValue; // it went by and is coming round again: another lap, its own count
        }
        if (target.MarginS < -TooLateS)
        {
            return LetBy(session, threats);
        }
        return before is { } b ? Count(b, target) : Stopping(session, target);
    }

    /// <summary>Stopping: arm, and say once what optional repair he'll leave behind (Chris, 12-11). A mark already passed
    /// isn't said late.</summary>
    private LeaveFact? Stopping(Session session, Threat target)
    {
        if (_spareSaid || target.MarginS < 0 || SpareOptionalS(session, target.MarginS) is not { } spare)
        {
            return null;
        }
        _spareSaid = true;
        return new LeaveFact((int)Math.Floor(target.MarginS), First: false, spare, (int)Math.Ceiling(session.PitOptRepairLeftS))
        {
            For = target.For,
            Position = target.Position,
        };
    }

    private LeaveFact? Count(double before, Threat target)
    {
        double now = target.MarginS;
        if (before > 0 && now <= 0 && _lowestSaid > 0)
        {
            _lowestSaid = 0;
            Missed(target.CarIdx);
            return new LeaveFact(0, First: false);
        }
        int? mark = MarksS.Where(m => before > m && now <= m).Select(m => (int?)m).Min();
        if (mark is not { } passed || passed >= _lowestSaid)
        {
            return null;
        }
        bool first = _lowestSaid == int.MaxValue;
        _lowestSaid = passed;
        return new LeaveFact(passed, first) { For = target.For, Position = target.Position };
    }

    /// <summary>Too late for the leader, repairs still running: the seconds until it, and the cars each within the group gap
    /// behind it, have passed pit exit, less his drive out; once a stop.</summary>
    private LetByFact? LetBy(Session session, List<Threat> threats)
    {
        if (_letBySaid || threats.FirstOrDefault(t => t.For == LeaveFor.Lap) is not { } leader || session.PitOptRepairLeftS + session.PitRepairLeftS <= 0
            || session.PlayerCar is not { } me || DriveOutS(session) is not { } driveOut)
        {
            return null;
        }
        _letBySaid = true;
        Missed(leader.CarIdx);
        List<double> behind = [.. session.Cars.Values.Take(MaxCars)
            .Where(c => c.Idx != leader.CarIdx && c.SameClass(me) && c.RaceDistance > me.RaceDistance && LapS(session, c) is not null)
            .Select(c => ToExitS(session, c, LapS(session, c)!.Value)).OfType<double>().Where(t => t > leader.ToExitS).Order()];
        double last = leader.ToExitS;
        int cars = 1;
        foreach (double t in behind.TakeWhile(t => t - last <= ApproachWatch.DefaultGroupGapS))
        {
            (last, cars) = (t, cars + 1);
        }
        return new LetByFact(Math.Max(1, (int)Math.Ceiling(last - driveOut - LaunchS)), cars);
    }

    private void Missed(int carIdx)
    {
        if (_missed.Count < MaxCars)
        {
            _missed.Add(carIdx);
        }
    }

    /// <summary>Whole seconds of optional repair still to run when he must leave: required and optional
    /// left, less the margin. Null when it all fits. Assumes the repairs run one after the other, required
    /// first, with nothing else after them (fuel and tyres run alongside; unchecked).</summary>
    public static int? SpareOptionalS(Session session, double marginS)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!double.IsFinite(marginS) || session.PitOptRepairLeftS <= 0)
        {
            return null;
        }
        double spare = Math.Min(session.PitOptRepairLeftS, session.PitRepairLeftS + session.PitOptRepairLeftS - marginS);
        return spare >= 1 ? (int)Math.Ceiling(spare) : null;
    }

    /// <summary>The pace car's speed, laps per second, from its last two positions.</summary>
    private void TrackPaceCar(Session session)
    {
        if (session.PaceCarLapDist is not { } dist)
        {
            _pacePrev = null;
            _paceLapsPerS = null;
            return;
        }
        if (_pacePrev is { } prev && session.SessionTime > prev.Time)
        {
            double step = ((dist - prev.Dist) % 1 + 1) % 1;
            _paceLapsPerS = step < 0.5 ? step / (session.SessionTime - prev.Time) : null;
        }
        _pacePrev = (dist, session.SessionTime);
    }

    /// <summary>Each car's pit entries this session, by its laps done (a new session starts them over).</summary>
    private void TrackStops(Session session)
    {
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _pitLaps.Clear();
        }
        foreach (Car car in session.Cars.Values.Take(MaxCars).Where(c => c.Events.Contains(CarEvent.EnteredPitRoad)))
        {
            if (!_pitLaps.TryGetValue(car.Idx, out List<int>? laps))
            {
                _pitLaps[car.Idx] = laps = [];
            }
            if (laps.Count < MaxStops)
            {
                laps.Add(Math.Max(0, car.EventLapsCompleted));
            }
        }
    }

    /// <summary>The car is within <see cref="DueLaps"/> of its longest stint this race (from the start or its last stop);
    /// false before it has stopped.</summary>
    private bool DueToPit(Car car)
    {
        if (!_pitLaps.TryGetValue(car.Idx, out List<int>? laps) || laps.Count == 0)
        {
            return false;
        }
        int longest = laps.Select((lap, i) => lap - (i == 0 ? 0 : laps[i - 1])).Max();
        return longest - (car.EventLapsCompleted - laps[^1]) <= DueLaps;
    }

    /// <summary>His drive from the stall to pit exit at the limit; null when it isn't known.</summary>
    private static double? DriveOutS(Session session) =>
        session.PitExitPct is { } exit && session.Info is { PitStallPct: >= 0 } info && info.Weekend.PitSpeedLimitKph > 0 && session.TrackLengthM > 0
            ? ((((exit - info.PitStallPct) % 1) + 1) % 1) * session.TrackLengthM / (info.Weekend.PitSpeedLimitKph * KphToMps)
            : null;

    /// <summary>Who he must be out ahead of, and his margin against each; none when it doesn't apply.</summary>
    private List<Threat> Threats(Session session)
    {
        if (!session.IsRace || !session.InPitStall || (session.PitRepairLeftS <= 0 && session.PitOptRepairLeftS <= 0)
            || session.PitExitPct is not { } exit || session.PlayerCar is not { } me || DriveOutS(session) is not { } driveOut)
        {
            return [];
        }
        double out0 = driveOut + LaunchS;
        if (session.CautionOut)
        {
            return session.PaceCarLapDist is { } d && _paceLapsPerS is > 0 and { } v
                ? [new Threat(-1, (((exit - d) % 1) + 1) % 1 / v, ((((exit - d) % 1) + 1) % 1 / v) - out0 - CautionCushionS, LeaveFor.Lap, 0)]
                : [];
        }
        if (_missed.Count > 0)
        {
            return Again(session, me, out0); // only the cars he let go, as they come round
        }
        var threats = new List<Threat>(2);
        if (session.Positions.TryGetValue(1, out int leaderIdx) && leaderIdx != me.Idx && session.Cars.GetValueOrDefault(leaderIdx) is { } leader
            && Against(session, me, leader, out0, LeaveFor.Lap) is { } lap)
        {
            threats.Add(lap);
        }
        if (session.Positions.TryGetValue(me.Position + 1, out int nextIdx) && session.Cars.GetValueOrDefault(nextIdx) is { } next
            && next.RaceDistance > me.RaceDistance - 1 && Against(session, me, next, out0, LeaveFor.Place) is { } place)
        {
            threats.Add(place);
        }
        return threats;
    }

    /// <summary>The cars he let go, each a lap more if it gets by again.</summary>
    private List<Threat> Again(Session session, Car me, double out0) =>
        [.. _missed.Select(session.Cars.GetValueOrDefault).OfType<Car>().Select(car => Against(session, me, car, out0, LeaveFor.Lap)).OfType<Threat>()];

    /// <summary>His margin against one car: its time to pit exit, less his drive out and launch, the cushion, and unless
    /// it's due to pit, his out lap's loss and its gain on him in a lap.</summary>
    private Threat? Against(Session session, Car me, Car car, double out0, LeaveFor kind)
    {
        if (car.LapDist < 0 || LapS(session, car) is not { } lapS || ToExitS(session, car, lapS) is not { } toExit)
        {
            return null;
        }
        double myLapS = session.PaceWindow.TypicalS(me, session.SessionNum) ?? me.BestLap(session.SessionNum)?.LapTimeS ?? lapS;
        double outLap = DueToPit(car) ? 0 : (OutLapPercent / 100 * myLapS) + Math.Max(0, session.PaceWindow.TypicalVersus(me, car, session.SessionNum) ?? 0);
        return new Threat(car.Idx, toExit, toExit - out0 - CushionS - outLap, kind, car.Position);
    }

    /// <summary>A car's last lap (not its speed this instant: 12-09 Bugatti, a road course's corners made the count jump).</summary>
    private static double? LapS(Session session, Car car) =>
        car.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            && laps[laps.Keys.Max()].LapTimeS is > 0 and { } lapS ? lapS : null;

    /// <summary>Seconds until a car reaches pit exit: by iRacing's estimated clock once pit exit has a time (it follows the
    /// corners), else by distance at its lap.</summary>
    private static double? ToExitS(Session session, Car car, double lapS)
    {
        if (session.PitExitEstS is { } exitEst && car.EstTimeS is { } est && session.Info?.EstLapTimeS is > 0 and { } refLap)
        {
            return ((((exitEst - est) % refLap) + refLap) % refLap) * lapS / refLap;
        }
        return session.PitExitPct is { } exit ? ((((exit - car.LapDist) % 1) + 1) % 1) * lapS : null;
    }
}
