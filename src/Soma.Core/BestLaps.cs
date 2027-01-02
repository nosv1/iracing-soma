namespace Soma;

/// <summary>Best laps as they happen, races and practice (Chris, 12-12: "overall session best, and personal session
/// best when they happen"): the session's fastest lap when anyone beats it, and his own best when he beats it. The first
/// timed lap after lap 1 only sets the mark. Lap times are Soma's own at the line (iRacing's to 0.001 s on most laps, a 60 Hz tick off, 0.017 s, on some; 12-26).</summary>
internal sealed class BestLapWatch
{
    /// <summary>A lap under this share of iRacing's estimated lap isn't a real lap (a tow or reset across the line).</summary>
    public const double MinShareOfEstimate = 0.8;

    private string _session = "";
    private double? _fieldBestS;
    private double? _myBestS;

    /// <summary>A chunk of cars crossing the line (his rule, 12-12): cars within this of the line, or of each other, are
    /// one chunk, and a best is said once the chunk is across: "1 through 5 go through, they trade fastest laps, but once
    /// the chunk goes through, we can say that fastest lap". Shared with the pass call's group gap.</summary>
    public double GroupGapS { get; set; } = PassWatch.DefaultGroupGapS;

    private BestLapFact? _pending;
    private bool _othersSeen;

    public BestLapFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace && !session.SessionType.IsPractice())
        {
            return null;
        }
        string key = $"{session.SubSessionId}:{session.SessionNum}";
        if (key != _session)
        {
            (_session, _fieldBestS, _myBestS, _pending, _othersSeen) = (key, null, null, null, false);
        }
        Car? me = session.PlayerCar;
        // Another car of his class this session; none (his, 01-02: a test drive said "Fastest lap of the session" for every best):
        // his best is a personal best, nothing more.
        _othersSeen = _othersSeen || session.Cars.Values.Any(c => c.Idx != session.PlayerCarIdx && (me is null || c.SameClass(me)));
        foreach (Car car in session.Cars.Values)
        {
            // His class only (12-13): another class's laps aren't his session's best.
            if (car.Events.Contains(CarEvent.NewLap) && car.InFrame(session) && (me is null || car.SameClass(me)) && GreenLapS(session, car) is { } lapS
                && NewBest(session, car, lapS) is { } best && (_pending is not { SessionBest: true } || best.SessionBest))
            {
                _pending = best; // the newest wins; a session best over his own
            }
        }
        if (_pending is not { } said || ChunkCrossing(session))
        {
            return null;
        }
        _pending = null;
        return said;
    }

    /// <summary>Another car of the chunk is about to cross: one within the group gap of the line.</summary>
    private bool ChunkCrossing(Session session)
    {
        double? estimate = session.Info?.EstLapTimeS;
        foreach (Car car in session.Cars.Values)
        {
            if (!car.InFrame(session) || car.OnPitRoad || car.LapDist < 0
                || car.TrackSurface is not (TrackSurface.OnTrack or TrackSurface.OffTrack)
                || (estimate is > 0 ? estimate : BlueFlagWatch.Pace(session, car)) is not { } lapS)
            {
                continue;
            }
            if ((1 - car.LapDist) * lapS <= GroupGapS)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Records the lap against the marks; the best it set, if one is said (the first lap only sets the mark).</summary>
    private BestLapFact? NewBest(Session session, Car car, double lapS)
    {
        bool mine = car.Idx == session.PlayerCarIdx;
        BestLapFact? best = null;
        if (_fieldBestS is { } field && lapS < field)
        {
            int position = car.Position; // practice: iRacing's, by best lap (in his class when multiclass, 12-13)
            best = new BestLapFact(lapS, position > 0 ? position : null, mine, SessionBest: !(mine && !_othersSeen));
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

    /// <summary>The lap a car just finished, when it counts: green, after lap 1, not taken back (also the minimum speeds' best lap).</summary>
    public static double? GreenLapS(Session session, Car car)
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
