namespace Soma;

/// <summary>The tyre the track asks for.</summary>
internal enum RightTyre
{
    /// <summary>The crossover: neither is wrong.</summary>
    Either,
    Dry,
    Wet,
}

/// <summary>Tyres against the track (Chris, 12-09, a priority after practice on slicks in the wet). His levels (12-20, the
/// SDK's wetness table): slicks are wrong from "moderately wet" (5), wets at "very lightly wet" (3) or drier; at "lightly
/// wet" (4) either is right. At very lightly wet the rain decides (his, 12-24): raining, wets; not raining, drys. Checked
/// on his recordings: the Glen 12-20 and Okayama 12-24 dried through 3 with no rain (drys), the Red Bull Ring 12-09 was 3
/// with rain ("it was wets for that f4 race").
/// <para>Said once (his, 12-24: "I only need to hear it when it changes. Until we have proof that coming in would be faster
/// than staying out"): again only after the track has asked for the tyre he's on and then changed back, after he changes
/// tyres, or in a new session. Not each lap, nor again on getting in.</para></summary>
internal sealed class TyreWatch
{
    public const int DefaultSlicksWetFrom = 5;
    public const int DefaultWetsDryUpTo = 3;

    /// <summary>A change in what the track asks for must hold this long: rain comes and goes round the edge of a drizzle (the
    /// Glen, four times in 10 minutes).</summary>
    public const double HoldS = RainWatch.HoldS;

    /// <summary>Slicks are the wrong tyre from this wetness up; set on the page.</summary>
    public int SlicksWetFrom { get; set; } = DefaultSlicksWetFrom;

    /// <summary>Wets are the wrong tyre at this wetness or drier (at this wetness itself, only without rain); set on the page.</summary>
    public int WetsDryUpTo { get; set; } = DefaultWetsDryUpTo;

    private RightTyre? _right;
    private (RightTyre Right, double Since)? _pending;
    private int _compound = -1;
    private bool _said;

    public TyreFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            (_right, _pending, _said) = (null, null, false);
        }
        if (!Known(session))
        {
            return null; // out of the car, or the first seconds of a session: what was said still stands
        }
        if (session.PlayerTireCompound != _compound)
        {
            (_compound, _said) = (session.PlayerTireCompound, false);
        }
        RightTyre right = Settled(session);
        bool onWets = OnWets(session);
        if (right == (onWets ? RightTyre.Wet : RightTyre.Dry))
        {
            _said = false; // he's on the right one: the next change is news
        }
        if (_said || !Wrong(right, onWets))
        {
            return null;
        }
        _said = true;
        return Fact(session, onWets);
    }

    /// <summary>The mismatch now, said or not; null when matched, or the wetness or compound is unknown.</summary>
    public TyreFact? Mismatch(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return Known(session) && Wrong(Asks(session), OnWets(session)) ? Fact(session, OnWets(session)) : null;
    }

    /// <summary>What the track asks for, once a change has held <see cref="HoldS"/>; the first answer counts at once.</summary>
    private RightTyre Settled(Session session)
    {
        RightTyre now = Asks(session);
        if (_right is not { } right || now == right)
        {
            (_right, _pending) = (now, null);
            return now;
        }
        if (_pending is not { } pending || pending.Right != now)
        {
            _pending = (now, session.SessionTime);
            return right;
        }
        if (session.SessionTime - pending.Since < HoldS)
        {
            return right;
        }
        (_right, _pending) = (now, null);
        return now;
    }

    private RightTyre Asks(Session session)
    {
        if (session.TrackWetness >= SlicksWetFrom || (session.TrackWetness == WetsDryUpTo && Raining(session)))
        {
            return RightTyre.Wet;
        }
        return session.TrackWetness <= WetsDryUpTo ? RightTyre.Dry : RightTyre.Either;
    }

    private static bool Wrong(RightTyre right, bool onWets) => right == (onWets ? RightTyre.Dry : RightTyre.Wet);

    /// <summary>Unknown rain (old recordings) counts as none: the level alone decides.</summary>
    private static bool Raining(Session session) => RainWatch.BandOf(session.Precipitation) != RainBand.None;

    private static bool Known(Session session) =>
        session.TrackWetness > 0 && session.PlayerTireCompound >= 0 && session.WetCompounds.Count > 0;

    private static bool OnWets(Session session) => session.WetCompounds.Contains(session.PlayerTireCompound);

    /// <summary>On pit road or in the stall the fix is the pit menu, not a stop (his, 12-18). The rain is said when it's what
    /// makes it wets.</summary>
    private TyreFact Fact(Session session, bool onWets)
    {
        bool inPits = session.PlayerOnPitRoad || session.InPitStall;
        bool rain = !onWets && session.TrackWetness < SlicksWetFrom && Raining(session);
        return new TyreFact(session.TrackWetness, onWets, session.PlayerInCar, inPits) { Rain = rain };
    }
}
