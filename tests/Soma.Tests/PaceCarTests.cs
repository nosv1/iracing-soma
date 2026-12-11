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

    /// <summary>pace_car_parked: 12-10 Charlotte race, 170-260 s. Green at 185 s; the pace car went into pit road at
    /// 181 s and at 203 s iRacing showed it off pit road but parked at pit exit (surface "approaching pits", 0.08 of
    /// the lap) for the rest of the race. Soma called it rolling and the race a caution: no lap, pass or fuel call.</summary>
    [Fact]
    public void APaceCarParkedAtPitExitIsNotRolling()
    {
        Session? session = null;
        var said = new List<(double T, EventFact Fact)>();
        foreach (Frame frame in Recordings.Loader("pace_car_parked").Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            said.AddRange(Handler.HandleSessionEvents(session).OfType<PaceCarFact>().Select(f => (frame.SessionTime, (EventFact)f)));
        }
        Assert.DoesNotContain(said, s => s.Fact is PaceCarFact { Rolling: true } && s.T > 185);
        Assert.False(session!.CautionOut);
    }

    [Fact]
    public void PaceCarRollingIsSaidOnceAsItLeavesThePits()
    {
        var said = PaceFacts("pace_out");
        Assert.Single(said);
        Assert.True(said[0].Fact is PaceCarFact { Rolling: true });
        Assert.InRange(said[0].T, 140.8, 141.0); // onto the track itself (12-10: off pit road isn't enough)
    }

    [Fact]
    public void PaceCarInIsSaidOnceAsItEntersPitLane()
    {
        var said = PaceFacts("pace_in");
        Assert.Single(said);
        Assert.Equal(new PaceCarFact(Rolling: false), said[0].Fact);
        Assert.InRange(said[0].T, 246.8, 247.1); // off the racing surface toward the pits (12-10), 4 s before pit road
    }

    [Fact]
    public void TheYamlNamesThePaceCar() =>
        Assert.Equal(64, Recordings.Frames("pace_in")[0].Info.PaceCarIdx);
}
