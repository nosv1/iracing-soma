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

    /// <summary>Every fact says the fix (his rule, 10-11; 12-18: his Tsukuba "Set to dry tyres" sounded like an order
    /// to fit drys). On track: box. In the pits or out of the car: set them.</summary>
    [Theory]
    [InlineData(true, false, false, "Track is moderately wet, box for wet tyres")]
    [InlineData(true, true, false, "Consider setting to wet tyres, track is moderately wet")]
    [InlineData(false, false, false, "Consider setting to wet tyres, track is moderately wet")]
    public void SlicksInTheWetSayTheFix(bool inCar, bool inPits, bool onWets, string line) =>
        Assert.Equal(line, new TyreFact(5, onWets, inCar, inPits).ToSpeech());

    [Fact]
    public void WetsInTheDrySayBoxForDrys() =>
        Assert.Equal("Track is mostly dry, box for dry tyres", new TyreFact(2, OnWets: true).ToSpeech());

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
}
