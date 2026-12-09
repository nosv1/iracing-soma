namespace Soma.Tests;

/// <summary>After a pass (Chris, 12-09): every pass restarts a timer; the call waits for it to run
/// out and for him to be clear of the car he passed.</summary>
public class PassTests
{
    /// <summary>daytona_lap1_passes: 12-09 Daytona oval race, 255-345 s, the green at 252.9 s and
    /// lap 1 through a wreck; with no timer (as raced) the call came nine times in 75 s.</summary>
    private static List<(double Time, PassFact Fact)> SaidOver(string fixture, double settleS)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        player.Passes.SettleS = settleS;
        var said = new List<(double, PassFact)>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<PassFact>().Select(f => (frame.SessionTime, f)));
        }
        return said;
    }

    [Fact]
    public void WithoutTheTimerEveryPassIsSaid() =>
        Assert.Equal(9, SaidOver("daytona_lap1_passes", settleS: 0).Count);

    [Fact]
    public void ARunOfPassesIsOneCall()
    {
        List<(double Time, PassFact Fact)> said = SaidOver("daytona_lap1_passes", PassWatch.DefaultSettleS);
        Assert.InRange(said.Count, 1, 4);
        Assert.All(said.Zip(said.Skip(1)), pair => Assert.True(pair.Second.Time - pair.First.Time >= PassWatch.DefaultSettleS));
    }
}
