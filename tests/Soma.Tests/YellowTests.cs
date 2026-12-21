namespace Soma.Tests;

/// <summary>Yellows (Chris, 12-09): who caused the one he's driving into, and when it clears.
/// yellow_cause: 12-08 race at 19:03, lap 1; his local yellow on at 276.4 s with a car at 4 m/s
/// about 170 m ahead (iRacing's lagging CarIdxPosition said P4; on track it's P20), off at 280.6 s.</summary>
public class YellowTests
{
    [Fact]
    public void YellowNamesTheCarAheadInTroubleThenClears()
    {
        Session? session = null;
        var said = new List<string>();
        foreach (Frame frame in Recordings.Loader("yellow_cause").Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, null);
            session = packet.Session;
            said.AddRange(packet.EventFacts.Where(f => f is FlagsChangedFact or YellowClearedFact).Select(f => f.ToSpeech()));
        }
        Assert.Equal(["Yellow. P20 caused it", "Debris", "Yellow cleared"], said); // debris is real, 278 s
    }

    [Fact]
    public void NoCarInTroubleNoCause() =>
        Assert.Equal("Yellow", new FlagsChangedFact(SessionFlags.YellowWaving).ToSpeech());

    [Fact]
    public void LappedCauseIsSaid() =>
        Assert.Equal("Yellow. P22 caused it, lapped car",
            new FlagsChangedFact(SessionFlags.YellowWaving, new YellowCause(22, Lapped: true)).ToSpeech());

    /// <summary>His, 12-20: how many cars are in it, when it's more than one.</summary>
    [Fact]
    public void MoreThanOneCarIsCounted() =>
        Assert.Equal("Yellow, 3 cars. P8 caused it", new FlagsChangedFact(SessionFlags.Yellow, new YellowCause(8, false) { Cars = 3 }).ToSpeech());
}
