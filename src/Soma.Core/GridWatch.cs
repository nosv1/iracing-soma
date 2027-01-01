namespace Soma;

/// <summary>Gridding in a race: the countdown in a lap race, and the grid alarm (Chris, 12-12, after missing the grid
/// at Charlotte on 12-11: "if we get to sub 10 seconds and I've still not gridded, we need some kind of alarm to play,
/// I've likely spaced out and am ignoring the calls"). A timed race counts gridding down on iRacing's clock
/// (SessionTimeRemain; <see cref="Session"/> says its marks). A lap race has no clock there (604800, its total) and
/// nothing else counts down (12-12, every variable checked), so gridding is taken as <see cref="LengthS"/> from the
/// session's start: 33 recorded races never ran past 120 s, though a session can set it shorter (his: assume 120).
/// The alarm sounds from gridding's first second out of the car (his, 01-01, after the Nordschleife grid closed at 60 s
/// with him out: "if we don't know the time, then we need to get in as soon as possible. But even on the timed ones,
/// you don't know"): gridding ends once the last car is in, so no clock says when it will.</summary>
internal sealed class GridWatch
{
    /// <summary>His number (12-12), set on the page.</summary>
    public const double DefaultLengthS = 120;

    /// <summary>A lap race's gridding, assumed (seconds): the spoken countdown's clock.</summary>
    public double LengthS { get; set; } = DefaultLengthS;

    /// <summary>Gridding left last frame; null when not gridding.</summary>
    private double? _leftS;

    /// <summary>This frame's lap-race countdown mark and alarm; null most frames.</summary>
    public (TimeLeftFact? Mark, GridAlarmFact? Alarm) Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        double? before = _leftS;
        _leftS = LeftS(session, LengthS);
        if (_leftS is not { } left || before is not { } was || left >= was)
        {
            return (null, null);
        }
        TimeLeftFact? mark = null;
        if (!HasClock(session)
            && Session.GriddingMarksS.Where(m => was > m && left <= m).Select(m => (int?)m).Min() is { } passed)
        {
            mark = new TimeLeftFact(passed, session.SessionType, Gridding: true);
        }
        // Every whole second out of the car, from gridding's start and on past the assumed end while gridding still runs.
        GridAlarmFact? alarm = !session.PlayerInCar && Math.Floor(left) < Math.Floor(was)
            ? new GridAlarmFact((int)Math.Max(0, Math.Ceiling(left)))
            : null;
        return (alarm is null ? mark : null, alarm); // the alarm instead of the spoken countdown
    }

    /// <summary>Seconds of gridding left: iRacing's clock in a timed race, else <paramref name="lengthS"/> less the
    /// session's time so far (negative past it). Null when not gridding, or the clock reads -1 (a session's first frames).</summary>
    public static double? LeftS(Session session, double lengthS)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.State != SessionState.GetInCar || session.SessionTimeRemain < 0)
        {
            return null;
        }
        return HasClock(session) ? session.SessionTimeRemain : lengthS - session.SessionTime;
    }

    /// <summary>A timed race counts gridding down; a lap race holds its total (604800).</summary>
    private static bool HasClock(Session session) => session.SessionTimeRemain < session.SessionTimeTotal;
}
