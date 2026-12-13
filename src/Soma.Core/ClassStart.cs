namespace Soma;

/// <summary>
/// When his class starts racing (his design, 12-13, for BWRL's split start): iRacing's green is for the whole field, but a
/// slower class goes when its own leader goes. Not in the fastest class, his class starts once, after iRacing's green, its
/// leader runs faster than the pace speed (TrackPaceSpeed) by <see cref="MarginKph"/> for <see cref="HoldS"/>, or crosses
/// the line (BWRL: "if they haven't by the S/F line, the race is started"), whichever is first. The same after every
/// caution. In the fastest class, or with no pace speed or class lap times, iRacing's green is his start, as before.
/// Measured 12-13 on the 12-08 Spa GT3 start (pace speed 96.55): the leader ran up to 29 kph over it on the pace laps,
/// so the speed only counts after iRacing's green.
/// </summary>
internal sealed class ClassStartWatch
{
    /// <summary>Claude's pick (12-13), a setting: well over what pacing wobbles by once the field is formed.</summary>
    public const double DefaultMarginKph = 15;

    /// <summary>Claude's pick (12-13), a setting.</summary>
    public const double DefaultHoldS = 0.5;

    /// <summary>Started anyway this long after iRacing's green: a leader that never shows (not in the world).</summary>
    public const double MaxWaitS = 120;

    public double MarginKph { get; set; } = DefaultMarginKph;
    public double HoldS { get; set; } = DefaultHoldS;

    /// <summary>His class started on this frame (not the fastest class): "Green" is said now.</summary>
    public bool NewGreen { get; private set; }

    private string _session = "";
    private bool _started;
    private double? _gateAt;
    private int _leaderLapsAtGate;
    private int _leaderAtGate = -1;
    private double? _fastSince;

    /// <summary>One frame; true once his class is racing (always true outside races, or when iRacing's green is his).</summary>
    public bool Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        NewGreen = false;
        string key = $"{session.SubSessionId}:{session.SessionNum}";
        if (key != _session)
        {
            (_session, _started, _gateAt, _fastSince, _leaderAtGate) = (key, false, null, null, -1);
        }
        if (!session.IsRace || IracingGreenIsHis(session))
        {
            return true;
        }
        if (session.State < SessionState.Racing || session.CautionOut)
        {
            (_started, _gateAt, _fastSince, _leaderAtGate) = (false, null, null, -1); // before the green, or a caution: wait for the restart
            return false;
        }
        if (_started)
        {
            return true;
        }
        Car? leader = session.Positions.TryGetValue(1, out int idx) ? session.Cars.GetValueOrDefault(idx) : null;
        _gateAt ??= session.SessionTime;
        if (leader is not null && leader.Idx != _leaderAtGate)
        {
            (_leaderAtGate, _leaderLapsAtGate, _fastSince) = (leader.Idx, leader.EventLapsCompleted, null); // a new leader: its own line
        }
        _started = LeaderWent(session, leader) || session.SessionTime - _gateAt.Value > MaxWaitS;
        NewGreen = _started;
        return _started;
    }

    /// <summary>Its leader went: over the pace speed by the margin for the hold, or across the line since the gate.</summary>
    private bool LeaderWent(Session session, Car? leader)
    {
        if (leader is null)
        {
            return false;
        }
        if (leader.EventLapsCompleted > _leaderLapsAtGate)
        {
            return true;
        }
        double kph = (leader.LapsPerS ?? 0) * session.TrackLengthM * 3.6;
        double pace = session.Info?.Weekend.PaceSpeedKph ?? 0;
        if (kph <= pace + MarginKph)
        {
            _fastSince = null;
            return false;
        }
        _fastSince ??= session.SessionTime;
        return session.SessionTime - _fastSince.Value >= HoldS;
    }

    /// <summary>iRacing's green starts his class: one class, the fastest class, or nothing to go by (no pace speed,
    /// track length or class lap times).</summary>
    public static bool IracingGreenIsHis(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Info is not { } info || info.Weekend.PaceSpeedKph <= 0 || session.TrackLengthM <= 0
            || info.Me is not { CarClassEstLapS: > 0 } me)
        {
            return true;
        }
        // The fastest class has the shortest estimated lap; his class is the fastest unless another is quicker.
        return !info.Drivers.Any(d => d.IsRacer && d.CarClassId != me.CarClassId && d.CarClassEstLapS > 0
            && d.CarClassEstLapS < me.CarClassEstLapS);
    }
}
