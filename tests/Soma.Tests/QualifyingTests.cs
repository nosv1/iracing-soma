namespace Soma.Tests;

/// <summary>Qualifying wrap-up (Chris, 12-09). quali_wrap: 12-09 lone qualifying, his checkered at
/// 419.4 s, his result (P6, 105.817 against P1's 102.345) in the YAML about 13 s later, then a later
/// runner drops him to P7.</summary>
public class QualifyingTests
{
    [Fact]
    public void WrapUpThenDrops()
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<string>();
        foreach (Frame frame in Recordings.Loader("quali_wrap").Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<QualifyingFact>().Select(f => f.ToSpeech()));
        }
        Assert.Equal(["P6, 3.5 off P1", "Down to P7"], said);
    }

    [Theory]
    [InlineData(20, 2.4, 15, 0.5, "P20, 2.4 off P1, 0.5 off P15 for iRating")]
    [InlineData(1, 0.7, null, null, "P1, 0.7 clear of P2")]
    public void WrapUpWording(int position, double gap, int? line, double? toLine, string said) =>
        Assert.Equal(said, new QualifyingFact(position, gap, line, toLine, Dropped: false).ToSpeech());
}
