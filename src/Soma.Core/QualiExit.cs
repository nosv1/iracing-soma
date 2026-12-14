namespace Soma;

/// <summary>Leave the pits in qualifying (Chris, 12-14: his sheet's "optimal box exit", as an alarm "similar to gridding
/// ending"). In timed qualifying, in the garage or sitting in the box: counts down to the leave-by time the briefing
/// worked out for this track and car (session clock, seconds left), then "Go now". Once a session.</summary>
internal sealed class QualiExitWatch
{
    /// <summary>Seconds before leave-by to count at (Claude's, 12-14); set on the page.</summary>
    public static readonly IReadOnlyList<int> DefaultMarksS = [60, 30, 10];

    public IReadOnlyList<int> MarksS { get; set; } = DefaultMarksS;

    /// <summary>The leave-by time on the session clock (seconds left); null = no plan for this track and car.</summary>
    public double? LeaveByS { get; set; }

    private double? _leftS;
    private int _lowestSaid = int.MaxValue;
    private int _sessionNum = -1;

    public QualiExitFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.SessionNum != _sessionNum)
        {
            _sessionNum = session.SessionNum;
            _lowestSaid = int.MaxValue;
            _leftS = null;
        }
        bool waiting = !session.PlayerInCar || session.InPitStall;
        if (LeaveByS is not { } by || session.SessionType != SessionType.OpenQualify || !waiting || session.SessionTimeRemain < 0)
        {
            _leftS = null;
            return null;
        }
        double? before = _leftS;
        double now = session.SessionTimeRemain - by;
        _leftS = now;
        if (before is not { } was || now >= was)
        {
            return null;
        }
        if (was > 0 && now <= 0 && _lowestSaid > 0)
        {
            _lowestSaid = 0;
            return new QualiExitFact(0, First: false);
        }
        int? mark = MarksS.Where(m => was > m && now <= m && m > 0).Select(m => (int?)m).Min();
        if (mark is not { } passed || passed >= _lowestSaid)
        {
            return null;
        }
        bool first = _lowestSaid == int.MaxValue;
        _lowestSaid = passed;
        return new QualiExitFact(passed, first);
    }
}
