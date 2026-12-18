namespace Soma;

/// <summary>Tyres against the track (Chris, 12-09, a priority after practice on slicks in the wet):
/// said when a mismatch starts, when he gets in the car with one, and once a lap at the line until
/// it's fixed. Slicks from "very lightly wet" (3) up (12-09: the race went to 3 and he switched to
/// wets, unwarned); wets at "mostly dry" (2) or drier (Claude's).</summary>
internal sealed class TyreWatch
{
    public const int SlicksWetFrom = 3;
    public const int WetsDryUpTo = 2;

    private TyreFact? _last;
    private bool _wasInCar;

    public TyreFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        TyreFact? now = Mismatch(session);
        bool gotIn = session.PlayerInCar && !_wasInCar;
        bool crossing = session.PlayerCar is { NewLapDetected: true } && session.PlayerInCar;
        bool started = now is not null && _last is null; // getting out of the car is no news
        _wasInCar = session.PlayerInCar;
        _last = now;
        return now is not null && (started || gotIn || crossing) ? now : null;
    }

    /// <summary>On pit road or in the stall: the fix is the pit menu, not a stop (his, 12-18).</summary>
    private static bool InPits(Session session) => session.PlayerOnPitRoad || session.InPitStall;

    /// <summary>The mismatch now, or null (matched, unknown wetness or compound).</summary>
    public static TyreFact? Mismatch(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.TrackWetness <= 0 || session.PlayerTireCompound < 0 || session.WetCompounds.Count == 0)
        {
            return null;
        }
        bool onWets = session.WetCompounds.Contains(session.PlayerTireCompound);
        return (onWets, session.TrackWetness) switch
        {
            (false, >= SlicksWetFrom) => new TyreFact(session.TrackWetness, OnWets: false, session.PlayerInCar, InPits(session)),
            (true, <= WetsDryUpTo) => new TyreFact(session.TrackWetness, OnWets: true, session.PlayerInCar, InPits(session)),
            _ => null,
        };
    }
}
