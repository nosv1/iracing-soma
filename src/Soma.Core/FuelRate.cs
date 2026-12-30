namespace Soma;

/// <summary>His burn on the lap just done, said after the line (his, 12-29: "setup a call to announce burn rate per min, after i
/// cross the line", for his lift-and-coast test before Motegi's Save a stop): litres a minute, then litres a lap, as a minute's
/// rate also falls with a slower lap that burnt the same. Any session; not a lap that touched pit road or put fuel in.</summary>
internal sealed class FuelRateWatch
{
    /// <summary>A lap's burn past this many litres isn't one lap's (a reset, a tow).</summary>
    public const double MaxLapLitres = 20;

    private double? _fuelAtLine;
    private bool _clean;

    public FuelRateFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PlayerCar is not { } me || session.FuelLevelL < 0)
        {
            return null;
        }
        if (session.PlayerOnPitRoad)
        {
            _clean = false;
        }
        if (!me.NewLapDetected)
        {
            return null;
        }
        (double? before, bool clean) = (_fuelAtLine, _clean);
        (_fuelAtLine, _clean) = (session.FuelLevelL, !session.PlayerOnPitRoad);
        double burnt = (before ?? 0) - session.FuelLevelL;
        return clean && before is not null && burnt is > 0 and < MaxLapLitres && FuelWatch.LastLapS(session, me) is > 0 and { } lapS
            ? new FuelRateFact(burnt / lapS * 60, burnt)
            : null;
    }
}
