namespace Soma;

/// <summary>Tyre stints (Chris, 12-09 after Pocono: 3 sets, 3 stints). The green laps left are
/// shared evenly across the sets left: ideal = (green laps on this set + green laps left) / (sets in
/// the pit + 1). Green laps left are projected at the race's caution rate so far ("the race shrinks
/// by the caution laps"): laps left x green laps so far / laps so far. Pocono in hindsight: the
/// even split was tyres at the lap-34 and lap-57 cautions; assuming the rest green said "stay out"
/// until lap 68. Only with a set limit (PlayerCarDryTireSetLimit > 0).</summary>
internal sealed class TyreStintWatch
{
    private int _greenLapsOnSet;
    private int _setsUsed = -1;
    private int _lapsRun;
    private int _greenLapsRun;

    /// <summary>Sets he plans to use in the race, the start included (Chris, 12-09: "we were
    /// considering just using two"); 0 = every set allowed. Set on the page.</summary>
    public int SetsToUse { get; set; }

    public void Update(Session session, bool lastLapGreen)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _lapsRun = _greenLapsRun = 0;
        }
        if (session.TireSetsUsed > _setsUsed)
        {
            _greenLapsOnSet = 0; // a new set (the start counts as the first)
        }
        _setsUsed = session.TireSetsUsed;
        if (!session.IsRace || session.PlayerCar is not { NewLapDetected: true, IsPastLapOne: true })
        {
            return;
        }
        _lapsRun++;
        if (lastLapGreen)
        {
            _greenLapsRun++;
            _greenLapsOnSet++;
        }
    }

    /// <summary>Tyres or not, now; null without a set limit or laps left.</summary>
    public TyreStintFact? Advice(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.TireSetLimit <= 0 || session.LapsRemaining is not { } lapsLeft || lapsLeft < 1)
        {
            return null;
        }
        double greenShare = _lapsRun >= 3 ? (double)_greenLapsRun / _lapsRun : 1;
        int setsLeft = Math.Max(0, SetsToUse > 0 ? Math.Min(session.TireSetsAvailable, SetsToUse - session.TireSetsUsed) : session.TireSetsAvailable);
        double ideal = (_greenLapsOnSet + (lapsLeft * greenShare)) / (setsLeft + 1);
        return new TyreStintFact(setsLeft, _greenLapsOnSet, ideal);
    }
}
