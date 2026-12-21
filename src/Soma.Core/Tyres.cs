namespace Soma;

/// <summary>Tyres against the track (Chris, 12-09, a priority after practice on slicks in the wet):
/// said when a mismatch starts, when he gets in the car with one, and once a lap at the line until
/// it's fixed. His levels (12-20, after the Glen, where 3 on drys was called wrong 21 times; the SDK's wetness table):
/// "very lightly wet and below should be dries, lightly wet could be a crossover". Slicks are wrong from "moderately wet"
/// (5), wets at "very lightly wet" (3) or drier; at "lightly wet" (4) either is right.</summary>
internal sealed class TyreWatch
{
    public const int DefaultSlicksWetFrom = 5;
    public const int DefaultWetsDryUpTo = 3;

    /// <summary>Slicks are the wrong tyre from this wetness up; set on the page.</summary>
    public int SlicksWetFrom { get; set; } = DefaultSlicksWetFrom;

    /// <summary>Wets are the wrong tyre at this wetness or drier; set on the page.</summary>
    public int WetsDryUpTo { get; set; } = DefaultWetsDryUpTo;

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
    public TyreFact? Mismatch(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.TrackWetness <= 0 || session.PlayerTireCompound < 0 || session.WetCompounds.Count == 0)
        {
            return null;
        }
        bool onWets = session.WetCompounds.Contains(session.PlayerTireCompound);
        bool wrong = onWets ? session.TrackWetness <= WetsDryUpTo : session.TrackWetness >= SlicksWetFrom;
        return wrong ? new TyreFact(session.TrackWetness, onWets, session.PlayerInCar, InPits(session)) : null;
    }
}
