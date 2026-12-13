namespace Soma;

/// <summary>Best laps as they happen, races and practice (Chris, 12-12: "overall session best, and personal session
/// best when they happen"): the session's fastest lap when anyone beats it, and his own best when he beats it. The first
/// timed lap after lap 1 only sets the mark. Lap times are Soma's own at the line (within 0.003 s of iRacing's, notes 12-11).</summary>
internal sealed class BestLapWatch
{
    /// <summary>A lap under this share of iRacing's estimated lap isn't a real lap (a tow or reset across the line).</summary>
    public const double MinShareOfEstimate = 0.8;

    private string _session = "";
    private double? _fieldBestS;
    private double? _myBestS;

    /// <summary>Claude's default (12-12); set on the page.</summary>
    public const double DefaultSettleS = 2;

    /// <summary>A best is said once no newer one has come for this long: cars in a draft improve together (12-12
    /// goldens: "Fastest lap" three times in 0.3 s), and only the newest is said.</summary>
    public double SettleS { get; set; } = DefaultSettleS;

    private BestLapFact? _pending;
    private double _pendingAt;

    public BestLapFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace && session.SessionType != SessionType.Practice)
        {
            return null;
        }
        string key = $"{session.SubSessionId}:{session.SessionNum}";
        if (key != _session)
        {
            (_session, _fieldBestS, _myBestS, _pending) = (key, null, null, null);
        }
        foreach (Car car in session.Cars.Values)
        {
            if (car.Events.Contains(CarEvent.NewLap) && car.InFrame(session) && NewLapS(session, car) is { } lapS
                && NewBest(session, car, lapS) is { } best && (_pending is not { SessionBest: true } || best.SessionBest))
            {
                (_pending, _pendingAt) = (best, session.SessionTime); // the newest wins; a session best over his own
            }
        }
        if (_pending is not { } said || session.SessionTime - _pendingAt < SettleS)
        {
            return null;
        }
        _pending = null;
        return said;
    }

    /// <summary>Records the lap against the marks; the best it set, if one is said (the first lap only sets the mark).</summary>
    private BestLapFact? NewBest(Session session, Car car, double lapS)
    {
        bool mine = car.Idx == session.PlayerCarIdx;
        BestLapFact? best = null;
        if (_fieldBestS is { } field && lapS < field)
        {
            int position = session.IsRace ? car.Position : car.OfficialPosition; // practice: iRacing's, by best lap
            best = new BestLapFact(lapS, position > 0 ? position : null, mine, SessionBest: true);
        }
        else if (mine && _myBestS is { } mark && lapS < mark)
        {
            best = new BestLapFact(lapS, null, Mine: true, SessionBest: false);
        }
        _fieldBestS = Math.Min(_fieldBestS ?? lapS, lapS);
        if (mine)
        {
            _myBestS = Math.Min(_myBestS ?? lapS, lapS);
        }
        return best;
    }

    /// <summary>The lap this car just finished, when it's a timed green lap and plausible.</summary>
    private static double? NewLapS(Session session, Car car)
    {
        // Green laps only: no pit road or caution in it, and not a lap iRacing took back (Car: 45.25 against a 52.49 best).
        if (!car.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) || laps.Count == 0
            || laps[laps.Keys.Max()] is not { Green: true, LapTimeS: { } lapS, LapNumber: >= 2 } || lapS <= 0) // after lap 1 (his, 12-12)
        {
            return null;
        }
        double estimate = session.Info?.EstLapTimeS ?? 0;
        return estimate > 0 && lapS < estimate * MinShareOfEstimate ? null : lapS;
    }
}
