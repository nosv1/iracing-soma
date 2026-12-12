namespace Soma.Tests;

/// <summary>Qualifying calls (Chris, 12-09; per lap and the wrap-up 12-11).
/// quali_laps: 12-11 Langley lone qualifying, timed on Soma's clock, his laps 17.373 (P5) and 17.239 (still P6 after a drop, 0.38 off pole's 16.856); iRacing's
/// checkered came halfway through his second lap. quali_cooldown: the same session cooling down, P7.
/// quali_wrap: 12-09 lone qualifying cooling down, P7; its frames lack the official lap times.</summary>
public class QualifyingTests
{
    private static List<string> Said(string fixture)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<string>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<QualifyingFact>().Select(f => f.ToSpeech()));
        }
        return said;
    }

    /// <summary>His flag (12-11): the second lap was silent. Each lap is said now, improved or not. The drop to P6
    /// posted 4 s before his second lap ended, inside the 5 s wait, so the lap call carries it.</summary>
    [Fact]
    public void EveryLapIsSaid() =>
        Assert.Equal(["P5, 0.5 off P1", "P6, 0.4 off P1"], Said("quali_laps"));

    [Fact]
    public void WrapUpWhenItCoolsDown() =>
        Assert.Equal(["Qualified P7, 0.4 off P1"], Said("quali_cooldown"));

    [Fact]
    public void WrapUpWithoutOfficialLapTimes() =>
        Assert.Equal(["Qualified P7, 3.5 off P1"], Said("quali_wrap"));

    [Theory]
    [InlineData(20, 2.4, 15, 0.5, "FirstLap", null, "P20, 2.4 off P1, 0.5 off P15 for iRating")]
    [InlineData(1, 0.7, null, null, "FirstLap", null, "P1, 0.7 clear of P2")]
    [InlineData(6, 0.2, null, null, "Improved", 6, "Still P6, now 0.2 off P1")]
    [InlineData(4, 0.2, null, null, "Improved", 6, "Up to P4, 0.2 off P1")]
    [InlineData(6, 0.4, null, null, "NoImprovement", 6, "No improvement, still P6")]
    [InlineData(7, null, null, null, "Dropped", 6, "Down to P7")]
    [InlineData(7, 0.4, 6, 0.1, "Final", null, "Qualified P7, 0.4 off P1, 0.1 off P6 for iRating")]
    [InlineData(8, 1.7, 7, 0.04, "Final", null, "Qualified P8, 1.7 off P1, on pace with P7 for iRating")]
    public void Wording(int position, double? gap, int? line, double? toLine, string call, int? before, string said) =>
        Assert.Equal(said, new QualifyingFact(position, gap, line, toLine, Enum.Parse<QualifyingCall>(call)) { Before = before }.ToSpeech());
}
