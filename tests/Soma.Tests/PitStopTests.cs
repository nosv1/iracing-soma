namespace Soma.Tests;

/// <summary>Repairs in the stall (Chris, 12-09; his meatball stop: 393 s required, 132 s optional).</summary>
public class PitStopTests
{
    private static Session At(bool inStall, double required, double optional)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.InPitStall = inStall;
        session.PitRepairLeftS = required;
        session.PitOptRepairLeftS = optional;
        return session;
    }

    /// <summary>Feeds the steps through one watch; returns what was said.</summary>
    private static List<string> Said(params (bool InStall, double Required, double Optional)[] steps)
    {
        var watch = new PitStopWatch();
        return steps.Select(s => watch.Update(At(s.InStall, s.Required, s.Optional))?.ToSpeech()).OfType<string>().ToList();
    }

    [Fact]
    public void StoppingSaysBothTimes() =>
        Assert.Equal(["Repairs 6 minutes 33, optional 2 minutes 12"], Said((false, 0, 0), (true, 393, 132)));

    [Fact]
    public void RequiredCountsDown() =>
        Assert.Equal(["Repairs 1 minute 1, optional 2 minutes 12", "1 minute", "30 seconds", "3", "Required repairs done, optional 2 minutes 12 left"],
            Said((false, 0, 0), (true, 61, 132), (true, 59.9, 132), (true, 29.5, 132), (true, 2.9, 132), (true, 0, 132)));

    [Fact]
    public void OptionalCountsDownIfHeStays() =>
        Assert.Equal(["Optional repairs 1 minute 1", "1 minute", "Optional repairs done"],
            Said((false, 0, 0), (true, 0, 61), (true, 0, 59.5), (true, 0, 0)));

    [Fact]
    public void NoRepairsNothingSaid() =>
        Assert.Empty(Said((false, 0, 0), (true, 0, 0), (true, 0, 0), (false, 0, 0)));

    [Fact]
    public void LeavingEndsTheCountdown() =>
        Assert.Equal(["Repairs 1 minute 1"], Said((false, 0, 0), (true, 61, 0), (false, 0, 0), (false, 0, 0)));

    [Theory]
    [InlineData(393, "6 minutes 33")]
    [InlineData(120, "2 minutes")]
    [InlineData(30, "30 seconds")]
    [InlineData(59.2, "1 minute")]
    public void SpanIsSaidInMinutesAndSeconds(double seconds, string said) =>
        Assert.Equal(said, PitFact.Span(seconds));

    private static List<string> SaidOver(string fixture)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<string>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<PitFact>().Select(f => f.ToSpeech()));
        }
        return said;
    }

    /// <summary>pit_stop_in: 12-09 race, his meatball stop; in the stall at 267.9 s.</summary>
    [Fact]
    public void RealStopSaysBothTimes() =>
        Assert.Equal(["Repairs 6 minutes 33, optional 2 minutes 13"], SaidOver("pit_stop_in"));

    /// <summary>pit_repairs_done: required repairs reach 0 at 664.2 s, optional 132 s left. The
    /// fixture opens in the stall, so its first frame reads as stopping.</summary>
    [Fact]
    public void RealRequiredRepairsDone() =>
        Assert.Equal("Required repairs done, optional 2 minutes 13 left", SaidOver("pit_repairs_done")[^1]);
}
