namespace Soma;

/// <summary>How hard it's raining, by iRacing's Precipitation (0 to 1). The bands are Claude's (12-20): his wettest race so
/// far, the Glen IMSA, peaked at 0.17.</summary>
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
    /// <summary>Band edges, Precipitation: drizzle above 0, light from 0.05, moderate from 0.15, heavy from 0.3.</summary>
    public const double DrizzleFrom = 0.005, LightFrom = 0.05, ModerateFrom = 0.15, HeavyFrom = 0.3;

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
