namespace Soma.Tests;

/// <summary>"Safe by" in timed qualifying (his, the Ricard debrief C1, 12-23).</summary>
public class QualiSafeTests
{
    private static readonly QualiSafePlan League = new(WindowEndS: 600, Run: 6, LastLapFinishes: true, LapS: 102.6);

    /// <summary>His worked example (12-23, his OK): lap 1:42.6, window end 10:00, crossing the line to start timed lap 3 of 5
    /// (run lap 4 of 6, the out lap counted) at 14:00: laps 4 and 5 before the last, 14:00 − 3:25.2 − 10:00 = 34.8 s.</summary>
    [Fact]
    public void HisWorkedExample() => Assert.Equal(34.8, QualiSafeWatch.SafeS(840, League, 4, 0, 102.6)!.Value, 6);

    /// <summary>Official (the last lap must finish before the end): one lap more to run, 34.8 − 102.6.</summary>
    [Fact]
    public void OfficialCountsTheLastLapToo() =>
        Assert.Equal(-67.8, QualiSafeWatch.SafeS(840, League with { LastLapFinishes = false }, 4, 0, 102.6)!.Value, 6);

    /// <summary>Halfway round run lap 4: half a lap less to the line, the same laps after it: 34.8 + 51.3 − 51.3 time passed
    /// on the clock is the same spare (the clock and the lap run down together).</summary>
    [Fact]
    public void MidLapTheSpareHolds() => Assert.Equal(34.8, QualiSafeWatch.SafeS(840 - 51.3, League, 4, 0.5, 102.6)!.Value, 6);

    /// <summary>Once the last lap has started there's nothing to give away: silent.</summary>
    [Fact]
    public void SilentOnTheLastLap() => Assert.Null(QualiSafeWatch.SafeS(700, League, 6, 0.1, 102.6));

    /// <summary>His words (12-23); rounded down, so never time he doesn't have.</summary>
    [Theory]
    [InlineData(34, 0, "Safe by 34 seconds")]
    [InlineData(150, 0, "Safe by 2 minutes")]
    [InlineData(0, 1, "One lap short: push, or drop a lap")]
    [InlineData(0, 2, "2 laps short: drop 2 laps")]
    public void Words(int seconds, int lapsShort, string said) => Assert.Equal(said, new QualiSafeFact(seconds, lapsShort).ToSpeech());

    /// <summary>The 12-15 BWRL Glen qualifying (this PC only) with his plan that day: Minutes 20, Ends at 10:00, Run 6,
    /// last lap finishes; 1:42.6 the plan's lap (he had none of his own yet). Worked: pit exit at 71.6 s, 1128.4 left, 0.041
    /// round: 1128.4 − 600 − 98.4 (the rest of the out lap) − 4 laps (410.4) = 19.6. Spot 2 (0.5) at 116.2 s: 1083.8 − 600
    /// − 51.3 − 410.4 = 22.1. The out lap's end at 182.8 s, 1017.2 left: − 600 − 102.6 − 3 laps (307.8) = 6.8: the off at
    /// 165-170 s cost him 16 s. The next line, 286.2 s: 6.0, moved under 5 s, so nothing.</summary>
    [Fact]
    public void GlenQualifying()
    {
        if (!Recordings.Full().TryGetValue("20261215-193922", out string? dir))
        {
            return; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        player.QualiSafe.Plan = League;
        Session? session = null;
        var said = new List<string>();
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
            if (player.QualiSafe.Update(session, new TrackSpots()) is { } fact)
            {
                said.Add($"{frame.SessionTime:F1} {fact.ToSpeech()}");
            }
        }
        Assert.Equal(["71.6 Safe by 19 seconds", "116.2 Safe by 22 seconds", "182.8 Safe by 6 seconds"], said);
    }
}
