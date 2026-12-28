namespace Soma;

/// <summary>Tyre stints (Chris, 12-09 after Pocono: 3 sets, 3 stints). The green laps left are shared evenly across the sets
/// left: ideal = (green laps on this set + green laps left) / (sets in the pit + 1). Green laps left are the laps left less the
/// laps the caution that's out still has to run (his, 12-28: "we're deducting the current caution's laps from the remaining
/// green flag laps. We're not going to assume a probability of cautions later in the race"; until then the race was shrunk by
/// its caution share so far). A caution runs the same at a track (12-09 Pocono: 13 cautions, 336 s each, 3 of his crossings
/// under each): the race's last caution says how long, its first goes by <see cref="CautionLaps"/>. Only with a set limit
/// (PlayerCarDryTireSetLimit > 0).</summary>
internal sealed class TyreStintWatch
{
    /// <summary>His line crossings under a caution (12-09 Pocono: 3), for the race's first; set on the page.</summary>
    public const int DefaultCautionLaps = 3;

    private int _greenLapsOnSet;
    private int _setsUsed = -1;
    /// <summary>His crossings under the caution that's out; the last caution's this race, null before one.</summary>
    private int _cautionCrossings;
    private int? _lastCautionCrossings;
    private bool _inCaution;

    /// <summary>Sets he plans to use in the race, the start included (Chris, 12-09: "we were
    /// considering just using two"); 0 = every set allowed. Set on the page.</summary>
    public int SetsToUse { get; set; }

    /// <summary>His crossings under a caution until the race has had one.</summary>
    public int CautionLaps { get; set; } = DefaultCautionLaps;

    public void Update(Session session, bool lastLapGreen)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            (_cautionCrossings, _lastCautionCrossings, _inCaution) = (0, null, false);
        }
        if (session.TireSetsUsed > _setsUsed)
        {
            _greenLapsOnSet = 0; // a new set (the start counts as the first)
        }
        _setsUsed = session.TireSetsUsed;
        bool caution = session.IsRace && session.CautionOut;
        if (_inCaution && !caution)
        {
            (_lastCautionCrossings, _cautionCrossings) = (_cautionCrossings, 0); // green: this caution's length
        }
        _inCaution = caution;
        if (!session.IsRace || session.PlayerCar is not { NewLapDetected: true } me)
        {
            return;
        }
        _cautionCrossings += caution ? 1 : 0; // from lap 1 on: a lap-1 caution is common on an oval
        _greenLapsOnSet += lastLapGreen && me.IsPastLapOne ? 1 : 0;
    }

    /// <summary>Laps from the one he's on that the caution out still runs, none under green: a caution's crossings and the lap
    /// it came out on, less the crossings so far (Pocono at the caution: laps 7 to 10; at his first line: 8 to 10).</summary>
    public int CautionLapsLeft => _inCaution ? Math.Max(0, (_lastCautionCrossings ?? CautionLaps) + 1 - _cautionCrossings) : 0;

    /// <summary>Tyres or not, now; null without a set limit or laps left.</summary>
    public TyreStintFact? Advice(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.TireSetLimit <= 0 || session.LapsRemaining is not { } lapsLeft || lapsLeft < 1)
        {
            return null;
        }
        int setsLeft = Math.Max(0, SetsToUse > 0 ? Math.Min(session.TireSetsAvailable, SetsToUse - session.TireSetsUsed) : session.TireSetsAvailable);
        int greenLapsLeft = Math.Max(0, lapsLeft - CautionLapsLeft);
        double ideal = (_greenLapsOnSet + greenLapsLeft) / (double)(setsLeft + 1);
        return new TyreStintFact(setsLeft, _greenLapsOnSet, ideal);
    }
}
