namespace Soma;

/// <summary>Cold tyres (D1, his, 12-21): "Cold tyres" right before the pit exit line, where the limiter comes off; then
/// "Remember, cold tyres" at the next track spot (<see cref="EventFact.AtNextSpot"/>). <paramref name="AtStart"/>: out
/// of the pits before a race's green, the reminder goes with the start cue instead (his, 12-21).</summary>
internal sealed record ColdTyresFact(bool Reminder, bool AtStart = false) : EventFact
{
    public override bool AtNextSpot => Reminder && !AtStart;

    public override string ToSpeech() => Reminder ? "Remember, cold tyres" : "Cold tyres";
}

/// <summary>A new set on his car (12-14, 12-15): iRacing's set count changing, or the last ticked tyre clearing in the
/// box (the Glen: the count stayed at 1 through a 4-tyre stop, each tyre's tick cleared as it was done).</summary>
internal sealed class TyreSetWatch
{
    private int _setsUsed = -1;
    private bool _ticked;

    /// <summary>True on the frame a new set goes on; the first frame only notes the count.</summary>
    public bool Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool ticked = (session.PitService & PitService.Tyres) != 0;
        bool cleared = session.InPitStall && _ticked && !ticked;
        _ticked = ticked;
        bool counted = _setsUsed >= 0 && session.TireSetsUsed != _setsUsed;
        _setsUsed = session.TireSetsUsed;
        return cleared || counted;
    }
}

/// <summary>The cold tyres call (D1, his, 12-21): after new tyres, or getting in the car in the pits (out of the garage).
/// The Glen IMSA race (12-20): all three pit exits were followed by an off within two minutes. iRacing gives no live
/// tyre temperatures on track for his car, so it goes by the place: said once he's this many seconds from the pit exit
/// line (where pit road ends), or as he leaves pit road when the exit isn't known yet; the reminder as he leaves it,
/// held for the next spot. A race spawns him on the grid on a new set (the Glen 12-20: set count 0 to 1 as he appears):
/// only the reminder, with the start (his, 12-21). Not yet placed in the world (12-09: in the car, surface
/// -1 for a frame) waits. Out of the pits, or onto the grid, before a race's
/// green (his, 12-21: "gridding has ended", "remember, cold tyres"; "pace car in the pits", "remember, cold tyres" on
/// road courses; 12-21 again: no pace car, when gridding ends), the reminder waits for the start cue: the pace car into
/// the pits on a road course it leads, else gridding ending; the green if the cue had gone by.</summary>
internal sealed class ColdTyresWatch
{
    /// <summary>His place (12-21: "right before I get off limiter"); the seconds are Claude's pick, a setting.</summary>
    public const double DefaultBeforeExitS = 3;

    public double BeforeExitS { get; set; } = DefaultBeforeExitS;

    private readonly TyreSetWatch _sets = new();
    private bool _started;
    private bool _wasInCar;
    private bool _fresh;
    private bool _exitSaid;
    private bool _forStart;
    private bool _pitRoadSeen;

    public ColdTyresFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool newSet = _sets.Update(session);
        bool gotIn = _started && session.PlayerInCar && !_wasInCar; // the first frame only notes (Soma started mid-run)
        _wasInCar = session.PlayerInCar;
        _started = true;
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _fresh = false;
        }
        // iRacing counts the set he got in on half a second later (Talladega 12-25): the same tyres, not said again.
        bool gotInOnIt = newSet && _fresh && !gotIn && !session.InPitStall;
        if ((newSet && !gotInOnIt && (gotIn || !OutOnTrack(session))) || (gotIn && session.PlayerOnPitRoad))
        {
            _fresh = true;
            _exitSaid = false;
            _pitRoadSeen = false;
        }
        if (!_fresh || !session.PlayerInCar || session.PlayerCar is not { TrackSurface: not TrackSurface.NotInWorld } me)
        {
            return null;
        }
        if (session.PlayerOnPitRoad)
        {
            _pitRoadSeen = true;
            return !_exitSaid && !session.InPitStall && NearExit(session, me) ? Said(session) : null;
        }
        return OffPitRoad(session);
    }

    /// <summary>Off pit road with the tyres cold: the first line if pit road didn't say it (the reminder the next frame),
    /// then the reminder. Onto the grid without pit road (a race's spawn), only the reminder, with the start (his, 12-21:
    /// no "Cold tyres" on clicking to the grid).</summary>
    private ColdTyresFact? OffPitRoad(Session session)
    {
        if (!_exitSaid && !_pitRoadSeen && PreGreen(session))
        {
            _exitSaid = true;
            _forStart = true;
        }
        if (!_exitSaid)
        {
            return Said(session);
        }
        if (_forStart && !StartCue(session))
        {
            return null;
        }
        _fresh = false;
        return new ColdTyresFact(Reminder: true, AtStart: _forStart);
    }

    private ColdTyresFact Said(Session session)
    {
        _exitSaid = true;
        _forStart = PreGreen(session);
        return new ColdTyresFact(Reminder: false);
    }

    private static bool PreGreen(Session session) =>
        session.IsRace && session.State is SessionState.GetInCar or SessionState.Warmup or SessionState.ParadeLaps;

    /// <summary>On the racing surface, off pit road: a set count changing there, unless he's just got in (a race puts him
    /// straight on the grid, the Glen 12-20), is bookkeeping.</summary>
    private static bool OutOnTrack(Session session) =>
        !session.PlayerOnPitRoad && session.PlayerCar?.TrackSurface is TrackSurface.OnTrack or TrackSurface.OffTrack;

    /// <summary>The race about to start (his, 12-21): on a road course led by the pace car, it into the pits; else
    /// gridding ending; the green if that's gone by. Led by the pace car: out on track as gridding ends (rolling starts at
    /// the Glen, 12-15, 12-18 sat ahead of the grid); a standing start keeps it on pit road (10-14, 12-09), and iRacing's
    /// StandingStart option read 1 at the Glen too.</summary>
    private static bool StartCue(Session session)
    {
        bool road = session.Info?.Weekend.IsOval == false;
        bool paceLeads = road && session.PaceCarOnPitRoad == false;
        return session.State == SessionState.Racing
            || (road && session.Events.OfType<PaceCarMoved>().Any(p => !p.Rolling))
            || (!paceLeads && session.Events.OfType<GriddingClosed>().Any());
    }

    /// <summary>Within <see cref="BeforeExitS"/> of the pit exit line at the pit speed limit (as the box countdown); false
    /// when the exit or the limit isn't known (then it's said as he leaves pit road).</summary>
    private bool NearExit(Session session, Car me)
    {
        if (session.PitExitPct is not { } exit || me.LapDist < 0 || session.TrackLengthM <= 0
            || session.Info is not { } info || info.Weekend.PitSpeedLimitKph <= 0)
        {
            return false;
        }
        double toExitM = ((((exit - me.LapDist) % 1) + 1) % 1) * session.TrackLengthM;
        return toExitM / (info.Weekend.PitSpeedLimitKph / 3.6) <= BeforeExitS;
    }
}
