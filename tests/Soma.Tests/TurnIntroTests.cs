namespace Soma.Tests;

/// <summary>Turn numbers on the first out lap of practice (his, 12-19): his saved turns, each just before he reaches it,
/// from leaving pit road to the line, once a session.</summary>
public class TurnIntroTests
{
    private static readonly double[] Turns = [0.6, 0.8, 0.81, 0.95];

    private static List<(double Time, string Line)> OutLap(double[] turns, double leadS = TurnIntro.DefaultLeadS)
    {
        Session? session = null;
        var intro = new TurnIntro { LeadS = leadS };
        var said = new List<(double, string)>();
        foreach (Frame frame in Recordings.Loader("out_lap_no_position").Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            if (intro.Update(session, turns) is { } turn)
            {
                said.Add((frame.SessionTime, turn.ToSpeech()));
            }
        }
        return said;
    }

    /// <summary>out_lap_no_position (South Boston practice 12-09): out of the pits on track from 127.5 s, halfway at
    /// ~130.8 s, the line at ~139.2 s. Turns 3 and 4 a hundredth apart are one line; nothing after the line.</summary>
    [Fact]
    public void EachTurnBeforeHeReachesItOnTheOutLap()
    {
        var said = OutLap(Turns);
        Assert.Equal(["Turn 1", "Turns 2 and 3", "Turn 4"], said.Select(s => s.Line));
        Assert.True(said.Zip(said.Skip(1)).All(p => p.First.Time < p.Second.Time));
        Assert.True(said[^1].Time < 139.2);
    }

    /// <summary>No saved turns, nothing; and never in a race (the fixture is practice, so a race is the type check's job).</summary>
    [Fact]
    public void NoSavedTurnsNothing() => Assert.Empty(OutLap([]));

    [Theory]
    [InlineData(new[] { 3 }, "Turn 3")]
    [InlineData(new[] { 8, 9 }, "Turns 8 and 9")]
    [InlineData(new[] { 3, 4, 5 }, "Turns 3, 4 and 5")]
    public void Says(int[] numbers, string line) => Assert.Equal(line, new TurnFact(numbers).ToSpeech());
}
