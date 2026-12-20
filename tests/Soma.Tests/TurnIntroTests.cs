using Soma.App;

namespace Soma.Tests;

/// <summary>Turn numbers on the first out lap of practice (his, 12-19): the track's turns, each just before he reaches it,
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

    /// <summary>No turns, nothing; and never in a race (the fixture is practice, so a race is the type check's job).</summary>
    [Fact]
    public void NoSavedTurnsNothing() => Assert.Empty(OutLap([]));

    /// <summary>The call, the Track tab and the Debrief use the same turns: his for the track, else Soma's picks (12-20, his:
    /// none heard on the Glen out lap, where he'd saved none and the page showed Soma's). All of them removed is his too.</summary>
    [Fact]
    public void HisTurnsElseSomasPicks()
    {
        TrackTurnsSaved[] saved = [new(1, [0.2, 0.4]), new(3, [])];
        double[] Picks(int id) => id == 2 ? [0.5] : [0.9];
        Assert.Equal([0.2, 0.4], TrackTurnsSaved.For(saved, 1, Picks));
        Assert.Equal([0.5], TrackTurnsSaved.For(saved, 2, Picks));
        Assert.Empty(TrackTurnsSaved.For(saved, 3, Picks));
        Assert.Empty(TrackTurnsSaved.For(saved, 2, null)); // a replay has no maps
    }

    /// <summary>Through the pipeline with nothing saved: Soma's picks are said.</summary>
    [Fact]
    public void SomasPicksAreSaid()
    {
        var said = new List<string>();
        var pipeline = new Pipeline(new Player(new PlayerConstants([])), null, (_, _) => { }, (fact, _) =>
            said.AddRange(fact is TurnFact ? [fact.ToSpeech()] : []))
        { TurnPicks = _ => Turns };
        foreach (Frame frame in Recordings.Loader("out_lap_no_position").Frames())
        {
            pipeline.Handle(frame);
        }
        Assert.Equal(["Turn 1", "Turns 2 and 3", "Turn 4"], said);
    }

    [Theory]
    [InlineData(new[] { 3 }, "Turn 3")]
    [InlineData(new[] { 8, 9 }, "Turns 8 and 9")]
    [InlineData(new[] { 3, 4, 5 }, "Turns 3, 4 and 5")]
    public void Says(int[] numbers, string line) => Assert.Equal(line, new TurnFact(numbers).ToSpeech());
}
