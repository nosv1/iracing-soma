namespace Soma;

/// <summary>"Box, box" (his, 12-13): on the lap he's coming in, after the box call, a reminder a call window or two
/// before pit entry, corners before it. Armed by a box call ("Box this lap"); said once, as he enters the
/// <see cref="WindowsBefore"/>-th call window before pit entry (one that ends before it), racing or not: a box call
/// is an emergency. No windows known: <see cref="FallbackS"/> before pit entry. Off on pit road, and for a missed entry
/// (disarmed by the caller). On an oval, at spot 2 instead (01-01, his, after Chicagoland 12-30: "i missed the bloody pit
/// entry, box call came too late compared to when i needed to brake for pit entry"; he braked from 59 % of the lap, the
/// window before pit entry started at 56 %; his: "make the box call on ovals at spot 2", his to place per track). Races,
/// practice and test drives (01-02, the practice box call; his 12-19 suite: "Box, box" after it).</summary>
internal sealed class BoxReminder
{
    /// <summary>His pick (12-13: "1 or 2 call windows before the pit entry"); set on the page.</summary>
    public const int DefaultWindowsBefore = 1;

    /// <summary>No call windows at this track yet: this long before pit entry at iRacing's lap.</summary>
    public const double FallbackS = 10;

    public int WindowsBefore { get; set; } = DefaultWindowsBefore;

    /// <summary>This track's call windows (the pipeline's, every frame).</summary>
    public IReadOnlyList<StraightWindow> Windows { get; set; } = [];

    /// <summary>This track's spots (the pipeline's, every frame): an oval's "Box, box" is at spot 2.</summary>
    public TrackSpots Spots { get; set; } = new();

    /// <summary>On an oval, at spot 2 (his default, 01-01); false: the call window, as on a road course. Set on the page.</summary>
    public bool OvalAtSpot2 { get; set; } = true;

    private bool _armed;
    private double _lastDist = -1;

    public bool Armed => _armed;

    public void Arm() => _armed = true;

    public void Disarm() => _armed = false;

    public BoxReminderFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!(session.IsRace || session.SessionType.IsPractice()) || session.PlayerOnPitRoad || session.Events.OfType<SessionChanged>().Any())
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
        double? at = OvalAtSpot2 && session.Info?.Weekend.IsOval == true ? Spots.Spot2
            : session.PitEntryPct is { } entry ? Point(entry, Windows, WindowsBefore, session.Info?.EstLapTimeS ?? 0) : null;
        if (!_armed || at is not { } point || !Crossed(last, now, point))
        {
            return null;
        }
        _armed = false;
        return new BoxReminderFact();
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
