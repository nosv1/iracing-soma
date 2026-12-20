namespace Soma;

/// <summary>Turn numbers on the first out lap of practice (his, 12-19: proof that Soma knows where he is, and teaching
/// which turn is which). Each of the track's turns (his, else Soma's picks, 12-20) is said <see cref="LeadS"/> before he reaches it, from leaving pit road
/// to his first crossing of the line; once a session (a test drive counts as practice). Turns close enough to be reached
/// within the lead of each other are one line ("Turns 8 and 9"). A track without turns (no map yet, none saved) says nothing.</summary>
internal sealed class TurnIntro
{
    /// <summary>Claude's default (12-19): a turn's number this long before he reaches it; set on the page.</summary>
    public const double DefaultLeadS = 1.5;

    /// <summary>Rule 3: turns on one track (as <see cref="Corners.Max"/>).</summary>
    public const int MaxTurns = Corners.Max;

    public double LeadS { get; set; } = DefaultLeadS;

    private bool _done;
    private bool _outLap;
    private int _next;
    private double? _prevLapDist;

    public TurnFact? Update(Session session, IReadOnlyList<double> turnPcts)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(turnPcts);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            (_done, _outLap, _next, _prevLapDist) = (false, false, 0, null);
        }
        Car? me = session.PlayerCar;
        if (_done || turnPcts.Count == 0 || session.SessionType is not (SessionType.Practice or SessionType.Unknown)
            || !session.PlayerInCar || me is null || me.LapDist < 0)
        {
            _prevLapDist = null;
            return null;
        }
        double now = me.LapDist;
        double? prev = _prevLapDist;
        _prevLapDist = now;
        if (!_outLap)
        {
            StartOutLap(me, now, turnPcts);
            return null;
        }
        if (prev is { } before && now < before - 0.5)
        {
            _done = true; // across the line: the out lap is over
            return null;
        }
        return Due(me, now, turnPcts);
    }

    /// <summary>The out lap starts as he leaves pit road: the next turn is the first ahead of him.</summary>
    private void StartOutLap(Car me, double now, IReadOnlyList<double> turnPcts)
    {
        if (me.OnPitRoad || me.TrackSurface != TrackSurface.OnTrack)
        {
            return;
        }
        _outLap = true;
        _next = 0;
        while (_next < Math.Min(turnPcts.Count, MaxTurns) && turnPcts[_next] <= now)
        {
            _next++;
        }
    }

    /// <summary>The next turns once he's within the lead of the first of them, as one line.</summary>
    private TurnFact? Due(Car me, double now, IReadOnlyList<double> turnPcts)
    {
        int count = Math.Min(turnPcts.Count, MaxTurns);
        if (_next >= count || me.LapsPerS is not { } speed || speed <= 0)
        {
            return null;
        }
        double lead = speed * LeadS;
        if (turnPcts[_next] - now > lead)
        {
            return null;
        }
        var numbers = new List<int>(2);
        double first = turnPcts[_next];
        while (_next < count && turnPcts[_next] - first <= lead && numbers.Count < 3)
        {
            numbers.Add(++_next);
        }
        return new TurnFact(numbers);
    }
}
