namespace Soma.Tests;

/// <summary>Chris, 12-08: know when the pace car starts rolling and when it enters pit lane.
/// The pace car is the YAML driver with CarIsPaceCar; its CarIdxOnPitRoad flips at both moments.
/// Fixtures from the 12-08 oval (Bugatti event folder, session 2): it leaves pit road at 139.7 s
/// (one lap to green flag up) and enters it at 251.1 s, green at 253.8 s.</summary>
public class PaceCarTests
{
    private static List<(double T, EventFact Fact)> PaceFacts(string fixture)
    {
        var said = new List<(double, EventFact)>();
        Session? session = null;
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, null);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<PaceCarFact>().Select(f => (frame.SessionTime, (EventFact)f)));
        }
        return said;
    }

    [Fact]
    public void PaceCarRollingIsSaidOnceAsItLeavesThePits()
    {
        var said = PaceFacts("pace_out");
        Assert.Single(said);
        Assert.True(said[0].Fact is PaceCarFact { Rolling: true });
        Assert.InRange(said[0].T, 139.5, 140.0);
    }

    [Fact]
    public void PaceCarInIsSaidOnceAsItEntersPitLane()
    {
        var said = PaceFacts("pace_in");
        Assert.Single(said);
        Assert.Equal(new PaceCarFact(Rolling: false), said[0].Fact);
        Assert.InRange(said[0].T, 250.9, 251.3);
    }

    [Fact]
    public void TheYamlNamesThePaceCar() =>
        Assert.Equal(64, Recordings.Frames("pace_in")[0].Info.PaceCarIdx);
}
