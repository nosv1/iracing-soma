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

    /// <summary>His flag (12-11 Charlotte trucks): Soma said "Up to P1" for a lap iRacing threw out; he was P4. Lap 1
    /// 30.566 at 103.0 s, P2 behind 30.441 (0.125 off). 30.543 posts at 103.5 s: P3, said at the next spot. 30.425 posts at
    /// 121.5 s: P4, past the last spot before the line, so the lap call carries it (12-25, his: drops on track wait for a spot). Lap 2: four wheels off at 131.7 s, his incident count 0 to 1 at 131.9 s, the line at
    /// 133.3 s; iRacing's last lap time reads -1 two seconds later. A lap with an incident isn't a time: still P4.</summary>
    [Fact]
    public void OffTrackLapDoesNotCount() =>
        Assert.Equal(["P2, 0.1 off P1", "Down to P3", "Invalid lap, down to P4"], Said("quali_off_track"));

    /// <summary>Found by the golden diff (12-13): an off on the out lap (65.6 s, 0 to 1) marked his first timed lap
    /// invalid. The out lap ends at 92.9 s (iRacing's lap count -1 to 0); the timed lap from there to 155.9 s had no
    /// incident and iRacing kept it (63.021).</summary>
    [Fact]
    public void OutLapOffDoesNotTaintTheFirstLap() =>
        Assert.Equal(["P2, 1.9 off P1"], Said("quali_out_lap_off"));

    /// <summary>His, 12-25 Langley: he touched the wall on his second lap. No incident, so at the line (105.4 s) it looks like a lap:
    /// 16.985, P7. iRacing's last lap time reads -1 1.5 s later: the 17.518 stands, P8. Soma went on with P7 and said "Qualified P11"
    /// when he started P13. Since 12-26 the lap call waits for iRacing's time (his), so it's one call, not "Up to P7" taken back.</summary>
    [Fact]
    public void ALapIracingThrowsOutIsInvalidOnceItPosts() =>
        Assert.Equal(["P8, 1.0 off P1, 0.2 off P7 for iRating", "Invalid lap, still P8"], Said("quali_wall_lap"));

    /// <summary>His flag, 12-26 Michigan ARCA lone qualifying (`20261226-174651`): Soma said "Qualified P12"; iRacing had him
    /// P10 on 38.084, the list 38.081, 38.084 (his), 38.090, 38.097. Soma's own clock had his lap about 0.02 s slower, behind
    /// two of them. iRacing posts his time 1.4 s after the line (172.6 s, 174.0 s); the lap call waits for it (his, 12-26).</summary>
    [Fact]
    public void HisPlaceIsByIracingsTimeForHim() =>
        Assert.Equal(["Up to P10, 0.2 off P1", "Qualified P10, 0.2 off P1"], Said("quali_posted_time").TakeLast(2));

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
    [InlineData(4, 0.1, null, null, "Invalid", 4, "Invalid lap, still P4")]
    [InlineData(5, 0.1, null, null, "Invalid", 4, "Invalid lap, down to P5")]
    [InlineData(0, null, null, null, "Invalid", null, "Invalid lap")]
    [InlineData(7, 0.4, 6, 0.1, "Final", null, "Qualified P7, 0.4 off P1, 0.1 off P6 for iRating")]
    [InlineData(8, 1.7, 7, 0.04, "Final", null, "Qualified P8, 1.7 off P1, on pace with P7 for iRating")]
    public void Wording(int position, double? gap, int? line, double? toLine, string call, int? before, string said) =>
        Assert.Equal(said, new QualifyingFact(position, gap, line, toLine, Enum.Parse<QualifyingCall>(call)) { Before = before }.ToSpeech());
}
