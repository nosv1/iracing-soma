namespace Soma.Tests;

/// <summary>A car ahead went off (Chris, 12-10): said once it's back up to speed, through the call
/// windows; passing it first is the gain, not an overtake.</summary>
public class WentOffTests
{
    private static List<(double Time, EventFact Fact)> Facts(string fixture)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<(double, EventFact)>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.Select(f => (frame.SessionTime, f)));
        }
        return said;
    }

    /// <summary>went_off: 10-20 race, 300-420 s. P6 (car 6) went off at 384.1 s about 380 m ahead of
    /// him (P10), inside the yellow call's 600 m: the yellow says it, so no went-off call.</summary>
    [Fact]
    public void AnOffTheYellowCoversIsNotAWentOffCall()
    {
        List<(double Time, EventFact Fact)> facts = Facts("went_off");
        Assert.Contains(facts, f => f.Fact is FlagsChangedFact { Cause: not null });
        Assert.DoesNotContain(facts, f => f.Fact is WentOffFact);
    }

    [Theory]
    [InlineData(5.8, 0.9, false, "P6 went off, lost 6 seconds, now 0.9 ahead")]
    [InlineData(6.1, 2.4, true, "P6 went off with damage, lost 6 seconds, now 2.4 ahead")]
    [InlineData(0.3, 3.0, false, "P6 went off, now 3.0 ahead")]
    public void ItSaysWhoTheLossAndTheGap(double lost, double gap, bool damage, string said) =>
        Assert.Equal(said, new WentOffFact(6, 0, lost, gap, damage).ToSpeech());

    [Fact]
    public void PassingAWreckIsYourPlaceATowIsWhoWasTowed()
    {
        Assert.Equal("Up to P13", new OffGainFact(13).ToSpeech());
        Assert.Equal("P9 towed", new TowedFact(9, 0).ToSpeech());
    }

    [Fact]
    public void TheWindowLeftIsFromWhereHeIsToItsEnd()
    {
        StraightWindow[] windows = [new(0.2, 0.3), new(0.9, 0.05)];
        Assert.Equal(5, WindowQueue.TimeLeftS(windows, 0.25, 100), 9);   // halfway along the first
        Assert.Equal(10, WindowQueue.TimeLeftS(windows, 0.95, 100), 9);  // across the line
        Assert.Equal(0, WindowQueue.TimeLeftS(windows, 0.5, 100));       // between windows
        Assert.Equal(0, WindowQueue.TimeLeftS(windows, 0.25, null));     // no lap time yet
    }

    /// <summary>Daytona at 14 °/s is one window round the whole lap (12-10): just before the line a call still
    /// fits, instead of waiting for the line and landing on spot 1's lap call.</summary>
    [Fact]
    public void AWholeLapWindowAlwaysHasALapLeft()
    {
        StraightWindow[] wholeLap = [new(0, 1)];
        Assert.Equal(49, WindowQueue.TimeLeftS(wholeLap, 0.95, 49), 9);
        Assert.Equal(49, WindowQueue.TimeLeftS(wholeLap, 0.0, 49), 9);
    }

    [Fact]
    public void ACallIsTimedByItsWords()
    {
        var fact = new WentOffFact(6, 0, 5.8, 0.9, false); // "P6 went off, lost 6 seconds, now 0.9 ahead": 9 words
        Assert.Equal(9 * WindowQueue.SecondsPerWord, WindowQueue.LengthS(fact), 9);
    }
}
