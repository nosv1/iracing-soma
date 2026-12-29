using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>Minimum speeds in practice (his, 12-28): each turn's slowest speed against his best green lap's, said on the way out.</summary>
public class MinSpeedTests(ITestOutputHelper output)
{
    /// <summary>A full recording with the track's turns (tests/turns.json), every line printed; empty when it isn't on this PC.</summary>
    private List<(double Time, string Line)> Said(string name, MinSpeedWatch watch)
    {
        if (!Recordings.Full().TryGetValue(name, out string? dir))
        {
            return [];
        }
        Func<int, double[]> turns = Recordings.Turns();
        Session? session = null;
        var said = new List<(double, string)>();
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            if (watch.Update(session, turns(frame.Info.Weekend.TrackId)) is { } fact)
            {
                said.Add((frame.SessionTime, fact.ToSpeech()));
                output.WriteLine($"{frame.SessionTime,8:0.0}  {fact.ToSpeech()}");
            }
        }
        return said;
    }

    /// <summary>12-25 practice (`20261225-091150`, 11 turns): out lap to 264.4 s, first green lap 112.7 s to 377.1, then four more
    /// laps to the pits at 849.3. Nothing until the first green lap is done; then the turns 3 km/h or more off his best lap so far,
    /// the best moving to each faster lap (111.1, 110.9, 109.7 s). Read by Claude 12-28: about 5 to 7 lines a lap at 3 km/h.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void PracticeLapsAgainstTheBest()
    {
        var said = Said("20261225-091150", new MinSpeedWatch());
        if (said.Count == 0)
        {
            return; // the recording is on his PC only
        }
        Assert.True(said[0].Time > 377.1);
        Assert.Equal(["Turn 1, 3 slower", "Turn 3, 6 slower", "Turn 5, 12 faster", "Turn 6, 4 faster", "Turn 8, 5 slower", "Turn 10, 21 faster"],
            said.Where(s => s.Time < 488.2).Select(s => s.Line));
        Assert.Equal(24, said.Count); // 6, 5, 7 and 6 a lap
        Assert.True(said[^1].Time < 849.3); // not into the pits
    }

    /// <summary>The same laps with a wider "from": fewer lines, every one at least that far off.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void FromSetsHowChatty()
    {
        var wide = Said("20261225-091150", new MinSpeedWatch { FromKph = 8 });
        Assert.True(wide.Count < 24);
        Assert.All(wide, s => Assert.True(int.Parse(s.Line.Split(", ")[1].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture) >= 8));
    }

    /// <summary>Races and qualifying say nothing (the 12-15 race: 50 green laps).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void NotInARace() => Assert.Empty(Said("20261215-193922", new MinSpeedWatch()));

    [Theory]
    [InlineData(5, -4, "Turn 5, 4 slower")]
    [InlineData(8, 3, "Turn 8, 3 faster")]
    public void Says(int turn, int diffKph, string line) => Assert.Equal(line, new MinSpeedFact(turn, diffKph).ToSpeech());
}
