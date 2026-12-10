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
        // In the garage at 95.5 s (out of the car): what he's set to. He switched to wets after it.
        Assert.Equal(["Set to dry tyres, track is moderately wet"], said);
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
    [InlineData(4, 0, false)] // slicks, lightly wet
    [InlineData(3, 0, false)] // slicks, very lightly wet (12-09 race)
    [InlineData(2, 1, true)] // wets, mostly dry
    public void MismatchIsFound(int wetness, int compound, bool onWets) =>
        Assert.Equal(new TyreFact(wetness, onWets, InCar: false), TyreWatch.Mismatch(With(wetness, compound)));

    [Theory]
    [InlineData(3, 1)] // very lightly wet on wets
    [InlineData(1, 0)] // dry on slicks
    [InlineData(6, 1)] // very wet on wets
    [InlineData(0, 0)] // wetness unknown
    [InlineData(5, -1)] // compound unknown (not in the car)
    public void NoMismatch(int wetness, int compound) =>
        Assert.Null(TyreWatch.Mismatch(With(wetness, compound)));
}
