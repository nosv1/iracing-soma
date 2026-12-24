namespace Soma.Tests;

/// <summary>Tyres against the track (Chris, 12-09). wet_on_slicks: 12-09 practice, track
/// moderately wet (5), declared wet; he got in on compound 0 ("Hard") at 96 s. iRacing warned him.</summary>
public class TyreTests
{
    [Fact]
    public void SlicksOnAWetTrackIsSaidInTheGarage()
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<string>();
        foreach (Frame frame in Recordings.Loader("wet_on_slicks").Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<TyreFact>().Select(f => f.ToSpeech()));
        }
        // In the garage at 95.5 s (out of the car), on drys: set wets (his words, 12-18). He switched to wets after it.
        Assert.Equal(["Consider setting to wet tyres, track is moderately wet"], said);
    }

    private static Session With(int wetness, int compound)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.TrackWetness = wetness;
        session.PlayerTireCompound = compound;
        session.WetCompounds = [1];
        return session;
    }

    [Theory]
    [InlineData(5, 0, false)] // slicks, moderately wet
    [InlineData(7, 0, false)] // slicks, extremely wet
    [InlineData(3, 1, true)] // wets, very lightly wet (his, 12-20: dries from 3)
    [InlineData(2, 1, true)] // wets, mostly dry
    public void MismatchIsFound(int wetness, int compound, bool onWets) =>
        Assert.Equal(new TyreFact(wetness, onWets, InCar: false), new TyreWatch().Mismatch(With(wetness, compound)));

    /// <summary>On track it only states the track: no "box" without proof that a stop is faster (his, 12-24). In the pits or
    /// out of the car it suggests the fix (12-18: his Tsukuba "Set to dry tyres" sounded like an order to fit drys).</summary>
    [Theory]
    [InlineData(true, false, false, "Track is moderately wet")]
    [InlineData(true, true, false, "Consider setting to wet tyres, track is moderately wet")]
    [InlineData(false, false, false, "Consider setting to wet tyres, track is moderately wet")]
    public void OnlyThePitsAndGarageSuggestTyres(bool inCar, bool inPits, bool onWets, string line) =>
        Assert.Equal(line, new TyreFact(5, onWets, inCar, inPits).ToSpeech());

    [Fact]
    public void WetsInTheGarageOnADryTrackSuggestDrys() =>
        Assert.Equal("Consider setting to dry tyres, track is mostly dry, no rain",
            new TyreFact(2, OnWets: true, InCar: false) { Rain = RainBand.None }.ToSpeech());

    [Theory]
    [InlineData(4, 0)] // lightly wet, the crossover: slicks are right (his, 12-20)
    [InlineData(4, 1)] // and so are wets
    [InlineData(3, 0)] // very lightly wet on slicks (the Glen after his stop on lap 29: called wrong 21 times)
    [InlineData(1, 0)] // dry on slicks
    [InlineData(6, 1)] // very wet on wets
    [InlineData(0, 0)] // wetness unknown
    [InlineData(5, -1)] // compound unknown (not in the car)
    public void NoMismatch(int wetness, int compound) =>
        Assert.Null(new TyreWatch().Mismatch(With(wetness, compound)));

    private const int Drys = 0, Wets = 1;
    private const double Dry = 0, Rain = 0.03;

    /// <summary>At very lightly wet the rain decides (his, 12-24): raining, wets (the Red Bull Ring 12-09, "it was wets for that
    /// f4 race"); not raining, drys (the Glen 12-20, Okayama 12-24). Drier than that, rain changes nothing.</summary>
    [Theory]
    [InlineData(3, Wets, Rain, null)]
    [InlineData(3, Drys, Rain, "Track is very lightly wet, drizzle")]
    [InlineData(3, Wets, Dry, "Track is very lightly wet, no rain")]
    [InlineData(3, Drys, Dry, null)]
    [InlineData(2, Drys, Rain, null)]
    [InlineData(2, Wets, Rain, "Track is mostly dry, drizzle")]
    [InlineData(4, Drys, Rain, null)]
    [InlineData(5, Drys, Rain, "Track is moderately wet, drizzle")]
    [InlineData(5, Drys, 0.2, "Track is moderately wet, light rain")]
    [InlineData(3, Wets, -1, "Track is very lightly wet")] // rain unknown: the level alone
    public void TheRainDecidesAtVeryLightlyWet(int wetness, int compound, double rain, string? line)
    {
        Session session = With(wetness, compound);
        (session.Precipitation, session.PlayerInCar) = (rain, true);
        Assert.Equal(line, new TyreWatch().Mismatch(session)?.ToSpeech());
    }

    /// <summary>One frame each: the time, wetness, rain and tyre; the times a line came out.</summary>
    private static List<double> SaidAt(params (double T, int Wetness, double Rain, int Compound)[] frames)
    {
        var watch = new TyreWatch();
        var said = new List<double>();
        foreach ((double t, int wetness, double rain, int compound) in frames)
        {
            Session session = With(wetness, compound);
            (session.Precipitation, session.PlayerInCar, session.SessionTime) = (rain, compound >= 0, t);
            if (watch.Update(session) is not null)
            {
                said.Add(t);
            }
        }
        return said;
    }

    /// <summary>Okayama, 12-24: on wets as it dried, said 8 times in 9 minutes. Once now, when it has held.</summary>
    [Fact]
    public void ADryingTrackIsSaidOnce() =>
        Assert.Equal([130], SaidAt((0, 4, Dry, Wets), (100, 3, Dry, Wets), (120, 3, Dry, Wets), (130, 3, Dry, Wets),
            (200, 3, Dry, Wets), (300, 3, Dry, Wets), (400, 2, Dry, Wets)));

    /// <summary>Heard in the garage, then he got in and drove off on the same tyres: he has decided (his, 12-24).</summary>
    [Fact]
    public void GettingInDoesNotSayItAgain() =>
        Assert.Equal([5], SaidAt((0, 0, Dry, -1), (5, 5, Dry, Drys), (20, 5, Dry, -1), (25, 5, Dry, Drys), (90, 5, Dry, Drys)));

    /// <summary>The crossover isn't the other answer: 3, 4 and back to 3 on wets is still the one he heard.</summary>
    [Fact]
    public void TheCrossoverAndBackIsNotNews() =>
        Assert.Equal([0], SaidAt((0, 3, Dry, Wets), (50, 4, Dry, Wets), (100, 4, Dry, Wets), (150, 3, Dry, Wets), (200, 3, Dry, Wets)));

    /// <summary>The rain comes back (wets are right again), then stops: that's a change.</summary>
    [Fact]
    public void RainThatComesAndGoesIsSaidAgain() =>
        Assert.Equal([0, 240], SaidAt((0, 3, Dry, Wets), (50, 3, Rain, Wets), (100, 3, Rain, Wets), (200, 3, Dry, Wets), (240, 3, Dry, Wets)));

    /// <summary>Rain round the edge of a drizzle for less than the hold says nothing.</summary>
    [Fact]
    public void AShortShowerSaysNothing() =>
        Assert.Empty(SaidAt((0, 3, Dry, Drys), (50, 3, Rain, Drys), (70, 3, Rain, Drys), (75, 3, Dry, Drys), (120, 3, Dry, Drys)));

    /// <summary>A new choice of tyres that's wrong too is said: back on drys in the wet.</summary>
    [Fact]
    public void ANewWrongTyreIsSaid() =>
        Assert.Equal([0, 60], SaidAt((0, 5, Dry, Drys), (30, 5, Dry, Wets), (60, 5, Dry, Drys), (90, 5, Dry, Drys)));
}
