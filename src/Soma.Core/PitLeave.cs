namespace Soma;

/// <summary>Leave the pits or lose a lap (Chris, 12-09 Pocono: "a must-leave countdown for when we're
/// repairing damage and the pace car is coming around the final corner"). In the stall with repairs
/// running: the time until the threat reaches pit exit, less his drive out. The threat is the pace car
/// under caution (the field is behind it), else the race leader. Pit exit is learned from cars leaving
/// pit road. Checked on his two long Pocono stops: he left with 18 s of this margin and was out about
/// 15 s before the pace car; the real drive out was 12 s against 9.5 s at the limit (the launch).</summary>
internal sealed class PitLeaveWatch
{
    /// <summary>Marks in seconds left to leave (Claude's, 12-09); set on the page.</summary>
    public static readonly IReadOnlyList<int> DefaultMarksS = [30, 10, 5, 3, 2, 1];

    /// <summary>Getting going from the stall, on top of the drive at the limit: median of 8 clean stops (12-11), may
    /// differ by car.</summary>
    public const double DefaultLaunchS = 2.1;

    private const double KphToMps = 1 / 3.6;

    public IReadOnlyList<int> MarksS { get; set; } = DefaultMarksS;
    public double LaunchS { get; set; } = DefaultLaunchS;

    private double? _marginS;
    private int _lowestSaid = int.MaxValue;
    private (double Dist, double Time)? _pacePrev;
    private double? _paceLapsPerS;
    private bool _spareSaid;

    public LeaveFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        TrackPaceCar(session);
        _spareSaid &= session.InPitStall;
        // Only while leaving is his call: required repairs that run past it mean the lap is gone
        // whatever he does (12-09 Bugatti: "Go now" with 6 minutes of repairs left).
        if (MarginS(session) is not { } now || session.PitRepairLeftS > now)
        {
            _marginS = null;
            _lowestSaid = int.MaxValue;
            return null;
        }
        double? before = _marginS;
        _marginS = now;
        if (before is not { } b)
        {
            // Stopping: arm, and say once what optional repair he'll leave behind (Chris, 12-11). A mark
            // already passed isn't said late.
            if (_spareSaid || SpareOptionalS(session, now) is not { } spare)
            {
                return null;
            }
            _spareSaid = true;
            return new LeaveFact((int)Math.Floor(now), First: false, spare, (int)Math.Ceiling(session.PitOptRepairLeftS));
        }
        if (b > 0 && now <= 0 && _lowestSaid > 0)
        {
            _lowestSaid = 0;
            return new LeaveFact(0, First: false);
        }
        int? mark = MarksS.Where(m => b > m && now <= m).Select(m => (int?)m).Min();
        if (mark is not { } passed || passed >= _lowestSaid)
        {
            return null;
        }
        bool first = _lowestSaid == int.MaxValue;
        _lowestSaid = passed;
        return new LeaveFact(passed, first);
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

    /// <summary>Seconds he can still wait in the stall; null when it doesn't apply or isn't known.</summary>
    public double? MarginS(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || !session.InPitStall || (session.PitRepairLeftS <= 0 && session.PitOptRepairLeftS <= 0)
            || session.PitExitPct is not { } exit || session.Info is not { PitStallPct: >= 0 } info
            || info.Weekend.PitSpeedLimitKph <= 0 || session.TrackLengthM <= 0 || Threat(session) is not { } threat)
        {
            return null;
        }
        double threatToExitS = threat.ToExitS ?? ((((exit - threat.Dist) % 1) + 1) % 1 / threat.LapsPerS);
        double driveOutS = ((((exit - info.PitStallPct) % 1) + 1) % 1) * session.TrackLengthM / (info.Weekend.PitSpeedLimitKph * KphToMps);
        return threatToExitS - driveOutS - LaunchS;
    }

    /// <summary>Where the threat is and its pace; <c>ToExitS</c> when iRacing's estimated clock can
    /// time it to pit exit through the corners (the leader, once pit exit has a time).</summary>
    private static (double Dist, double LapsPerS, double? ToExitS)? Leader(Session session, Car leader, double lapS)
    {
        double? toExit = session.PitExitEstS is { } exitEst && leader.EstTimeS is { } est && session.Info?.EstLapTimeS is > 0 and { } refLap
            ? ((((exitEst - est) % refLap) + refLap) % refLap) * lapS / refLap
            : null;
        return (leader.LapDist, 1 / lapS, toExit);
    }

    private (double Dist, double LapsPerS, double? ToExitS)? Threat(Session session)
    {
        if (session.CautionOut)
        {
            return session.PaceCarLapDist is { } d && _paceLapsPerS is > 0 and { } v ? (d, v, null) : null;
        }
        // The leader's last lap, not its speed this instant (12-09 Bugatti: a road course's corners
        // made the count jump).
        return session.Positions.TryGetValue(1, out int leaderIdx) && leaderIdx != session.PlayerCarIdx
            && session.Cars.TryGetValue(leaderIdx, out Car? leader) && leader.LapDist >= 0
            && leader.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            && laps[laps.Keys.Max()].LapTimeS is > 0 and { } lapS
            ? Leader(session, leader, lapS)
            : null;
    }
}
