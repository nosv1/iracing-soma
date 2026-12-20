namespace Soma;

/// <summary>"Box, box" (his, 12-13): on the lap he's coming in, after the box call, a reminder a call window or two
/// before pit entry, corners before it. Armed by a box call ("Box this lap"); said once, as he enters the
/// <see cref="WindowsBefore"/>-th call window before pit entry (one that ends before it), racing or not: a box call
/// is an emergency. No windows known: <see cref="FallbackS"/> before pit entry. Off on pit road, and for a missed entry
/// (disarmed by the caller).</summary>
internal sealed class BoxReminder
{
    /// <summary>His pick (12-13: "1 or 2 call windows before the pit entry"); set on the page.</summary>
    public const int DefaultWindowsBefore = 1;

    /// <summary>No call windows at this track yet: this long before pit entry at iRacing's lap.</summary>
    public const double FallbackS = 10;

    public int WindowsBefore { get; set; } = DefaultWindowsBefore;

    /// <summary>This track's call windows (the pipeline's, every frame).</summary>
    public IReadOnlyList<StraightWindow> Windows { get; set; } = [];

    private bool _armed;
    private PitPlan? _service;
    private double _lastDist = -1;

    public bool Armed => _armed;

    /// <summary>Armed by a box call; <paramref name="service"/> is said with it.</summary>
    public void Arm(PitPlan? service = null) => (_armed, _service) = (true, service);

    public void Disarm() => _armed = false;

    public BoxReminderFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.PlayerOnPitRoad || session.Events.OfType<SessionChanged>().Any())
        {
            _armed = false; // in (or a new session): done
            _lastDist = -1;
            return null;
        }
        if (session.PlayerCar is not { } me)
        {
            return null;
        }
        double last = _lastDist, now = me.LapDist;
        _lastDist = now;
        if (!_armed || session.PitEntryPct is not { } entry
            || !Crossed(last, now, Point(entry, Windows, WindowsBefore, session.Info?.EstLapTimeS ?? 0)))
        {
            return null;
        }
        _armed = false;
        return new BoxReminderFact(_service);
    }

    /// <summary>Where it's said: the start of the <paramref name="before"/>-th window ending before pit entry (within
    /// half a lap), the furthest there is if fewer; none: <see cref="FallbackS"/> before pit entry.</summary>
    public static double Point(double entry, IReadOnlyList<StraightWindow> windows, int before, double estLapS)
    {
        ArgumentNullException.ThrowIfNull(windows);
        List<(double Start, double Gap)> ahead = [.. windows.Where(w => w.Length < 1)
            .Select(w => (w.Start, Gap: (((entry - w.End) % 1) + 1) % 1))
            .Where(w => w.Gap < 0.5)
            .OrderBy(w => w.Gap)];
        if (ahead.Count > 0)
        {
            return ahead[Math.Clamp(before, 1, ahead.Count) - 1].Start;
        }
        double back = estLapS > 0 ? FallbackS / estLapS : 0.1;
        return (((entry - back) % 1) + 1) % 1;
    }

    /// <summary>He went past <paramref name="point"/> (a share of the lap) between two frames, driving forward.</summary>
    public static bool Crossed(double last, double now, double point)
    {
        if (last < 0 || now < 0)
        {
            return false;
        }
        double step = (((now - last) % 1) + 1) % 1;
        double ahead = (((point - last) % 1) + 1) % 1;
        return step < 0.5 && ahead > 0 && ahead <= step;
    }
}
