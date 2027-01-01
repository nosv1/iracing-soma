using Soma.App;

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

    /// <summary>Two of the nine were cars that had gone off past the yellow range (12-10): those gains are
    /// one "Up to" call, not overtakes. Five more were places gained with the same car (car 20, or 5) still ahead, cars dropping
    /// back past them both through the wreck: no pass since 12-30 (his, Motegi 12-29: no new car-ahead call when the car ahead
    /// didn't switch).</summary>
    [Fact]
    public void WithoutTheTimerEveryPassIsSaid()
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        player.Passes.SettleS = 0;
        int passes = 0, offGains = 0;
        foreach (Frame frame in Recordings.Loader("daytona_lap1_passes").Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            passes += packet.EventFacts.OfType<PassFact>().Count();
            offGains += packet.EventFacts.OfType<OffGainFact>().Count();
        }
        Assert.Equal((2, 1), (passes, offGains)); // the two off cars, passed 3.4 s apart: one call
    }

    /// <summary>lanier_rolling_start: 12-10 Lanier race, 95-200 s. Parade laps (state 3) until the green at
    /// 163 s; iRacing gives everyone position 0 then, so Soma's own order shuffled as the field lined up and
    /// "Gap to P1 is 0.3 seconds, plus 96 iRating available" was said at about 127 s, under the pace car.</summary>
    [Fact]
    public void NoPassIsSaidBeforeTheGreen()
    {
        List<(double Time, PassFact Fact)> said = SaidOver("lanier_rolling_start", PassWatch.DefaultSettleS);
        Assert.DoesNotContain(said, s => s.Time < 163.1);
    }

    /// <summary>Same start: 23 s after the green, "Gap to the P1 to P2 group is 0.6 seconds" right behind them.
    /// A gap he can see (within 3 s) isn't said (12-10).</summary>
    [Fact]
    public void AGapHeCanSeeIsNotSaid()
    {
        (double time, PassFact fact) = Assert.Single(SaidOver("lanier_rolling_start", PassWatch.DefaultSettleS));
        Assert.True(time > 163.1);
        Assert.Null(fact.GapS);
    }

    [Fact]
    public void ARunOfPassesIsOneCall()
    {
        List<(double Time, PassFact Fact)> said = SaidOver("daytona_lap1_passes", PassWatch.DefaultSettleS);
        Assert.InRange(said.Count, 1, 4);
        Assert.All(said.Zip(said.Skip(1)), pair => Assert.True(pair.Second.Time - pair.First.Time >= PassWatch.DefaultSettleS));
    }

    /// <summary>Ricard 12-22 (league, GTP and GT3; debrief E) and the Glen 12-15 (backlog Bugs): after the leader's checkered
    /// the cars that finish drive off to the garage and leave the track. Ranked on track they dropped behind him, each a place
    /// gained: "Gap to the P6 to P7 group ahead" at 5852 s, then P5 to P6, P4 to P5, while he finished P9 in class. After
    /// the flag a finished car keeps its place (iRacing's order: at 5875 s 16 cars had left the track, all still placed)
    /// and nothing calls a pass.</summary>
    [Fact]
    public void FinishedCarsAreNoPlacesGained()
    {
        List<string> said = Transcript.Of(Path.Combine(Recordings.Root, "ricard_after_flag"), Program.Constants);
        // No place gained of any kind (12-23 sweep: the went-off watch had no flag guard either): passes, gains, tows.
        Assert.DoesNotContain(said, line => line.Contains("Gap to", StringComparison.Ordinal)
            || line.Contains("Up to P", StringComparison.Ordinal) || line.Contains("towed", StringComparison.Ordinal));
        Session? session = null;
        var player = new Player(Program.Constants);
        foreach (Frame frame in Recordings.Loader("ricard_after_flag").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
        }
        Assert.Equal(9, session?.PlayerCar?.Position);
    }
}
