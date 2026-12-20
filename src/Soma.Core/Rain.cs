namespace Soma;

/// <summary>How hard it's raining, by iRacing's Precipitation (0 to 1), in the overlays' tiers (his source, 12-20; see
/// <see cref="RainWatch.DrizzleFrom"/>).</summary>
internal enum RainBand
{
    None,
    Drizzle,
    Light,
    Moderate,
    Heavy,
}

/// <summary>Rain starting, stopping, getting heavier or easing (his, 12-20: "I want to know when rain starts and stops to give
/// me a hint of where the wetness could go ... let's be specific. I know we don't have a forecast"). With the track as it is
/// and which way it's headed. Placeholder wording.</summary>
internal sealed record RainFact(RainBand Band, RainBand Was, int Wetness) : EventFact
{
    public override string ToSpeech()
    {
        string track = Wetness > 0 ? $"Track is {TyreFact.Wet(Wetness)}" : "Track";
        return (Was, Band) switch
        {
            (RainBand.None, _) => $"Rain starting, {Word(Band)}. {track}, it'll get wetter",
            (_, RainBand.None) => $"Rain stopped. {track}, it'll start drying",
            _ when Band > Was => $"Rain getting heavier, now {Word(Band)}. {track}, it'll get wetter",
            _ => $"Rain easing, now {Word(Band)}",
        };
    }

    private static string Word(RainBand band) => band.ToString().ToLowerInvariant();
}

/// <summary>Watches the rain while he's in the car. A change must hold <see cref="HoldS"/> before it's said (the rain moves
/// smoothly: at the Glen it went 0.002 to 0 over 10 s); what it is when he gets in isn't news.</summary>
internal sealed class RainWatch
{
    /// <summary>Band edges, Precipitation (his source, 12-20: the tiers overlays such as SimHub and RaceLab use): drizzle
    /// 0.01 to 0.15, light 0.16 to 0.35, moderate 0.36 to 0.65, heavy from 0.66. The Glen's wettest, 0.168, is light; the
    /// most in any of his recordings is 0.174.</summary>
    public const double DrizzleFrom = 0.01, LightFrom = 0.16, ModerateFrom = 0.36, HeavyFrom = 0.66;

    public const double HoldS = 30;

    private RainBand? _said;
    private (RainBand Band, double Since)? _pending;

    public static RainBand BandOf(double precipitation) => precipitation switch
    {
        >= HeavyFrom => RainBand.Heavy,
        >= ModerateFrom => RainBand.Moderate,
        >= LightFrom => RainBand.Light,
        >= DrizzleFrom => RainBand.Drizzle,
        _ => RainBand.None,
    };

    public RainFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Precipitation < 0 || !session.PlayerInCar || session.Events.OfType<SessionChanged>().Any())
        {
            (_said, _pending) = (null, null);
            return null;
        }
        RainBand band = BandOf(session.Precipitation);
        if (_said is not { } said || band == said)
        {
            (_said, _pending) = (band, null);
            return null;
        }
        if (_pending is not { } pending || pending.Band != band)
        {
            _pending = (band, session.SessionTime);
            return null;
        }
        if (session.SessionTime - pending.Since < HoldS)
        {
            return null;
        }
        (_said, _pending) = (band, null);
        return new RainFact(band, said, session.TrackWetness);
    }
}
