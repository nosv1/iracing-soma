namespace Soma;

/// <summary>Cold tyres (D1, his, 12-21): "Cold tyres" right before the pit exit line, where the limiter comes off; then
/// "Remember, cold tyres" at the next track spot (<see cref="EventFact.AtNextSpot"/>).</summary>
internal sealed record ColdTyresFact(bool Reminder) : EventFact
{
    public override bool AtNextSpot => Reminder;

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
/// held for the next spot. Getting in on the grid says nothing (no pit exit to come).</summary>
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

    public ColdTyresFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool newSet = _sets.Update(session);
        bool gotIn = _started && session.PlayerInCar && !_wasInCar; // the first frame only notes (Soma started mid-run)
        _wasInCar = session.PlayerInCar;
        _started = true;
        if (newSet || (gotIn && session.PlayerOnPitRoad))
        {
            _fresh = true;
            _exitSaid = false;
        }
        if (!_fresh || !session.PlayerInCar || session.PlayerCar is not { } me)
        {
            return null;
        }
        if (session.PlayerOnPitRoad)
        {
            return !_exitSaid && !session.InPitStall && NearExit(session, me) ? Said() : null;
        }
        if (!_exitSaid)
        {
            return Said(); // the reminder on the next frame
        }
        _fresh = false;
        return new ColdTyresFact(Reminder: true);
    }

    private ColdTyresFact Said()
    {
        _exitSaid = true;
        return new ColdTyresFact(Reminder: false);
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
