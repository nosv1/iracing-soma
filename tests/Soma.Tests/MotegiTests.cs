namespace Soma.Tests;

/// <summary>His Motegi AI weekend of 12-25 (`20261225-091150`, this PC only: 15 min practice, 15 min qualifying, a 20 min race, 25 %
/// tanks; his plan: qualifying window ends at 5:00) and the four things he flagged in it.</summary>
public class MotegiTests
{
    private const string Name = "20261225-091150";
    private const double WindowEndS = 300;

    private sealed record Heard(List<string> Drops, List<(double LeftS, int Mark)> Marks, List<double> Fills);

    private static Heard? Replay()
    {
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            return null; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        player.BoxAhead.Prior = new StopPrior(22.9, 2.60); // races.db that day, from the log
        player.Fuel.PriorLitresPerLap = 3.248;
        Session? session = null;
        var heard = new Heard([], [], []);
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            if (session is not null)
            {
                (session.QualiWindowEndS, session.PriorPitEntryPct, session.PriorPitExitPct) = (WindowEndS, 0.939, 0.005);
            }
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            heard.Drops.AddRange(packet.EventFacts.OfType<QualifyingFact>().Where(f => f.Call == QualifyingCall.Dropped)
                .Select(f => $"{session.PlayerCar?.LapDist:F1} {f.ToSpeech()}"));
            heard.Marks.AddRange(packet.EventFacts.OfType<TimeLeftFact>().Where(f => f.Type == SessionType.OpenQualify)
                .Select(f => (Math.Round(frame.SessionTimeRemain), f.Seconds)));
            if (player.NewBoxAhead?.Service is { } service)
            {
                heard.Fills.Add(service.Litres);
            }
        }
        return heard;
    }

    /// <summary>12 "Down to P…" on one lap as others posted (09:33:30 to 09:36:05): now one at each spot he passes. The time left is to
    /// 5:00 on the clock: "10 minutes" would be at 15:00, the start, so 5 minutes at 10:00 and 1 at 6:00. The box call's fill
    /// was 16 L and he finished with 6.26 L, 1.9 laps, against 1.1 meant: the leader's own stop shortens the race a lap, 13 L; without a
    /// lap in the reserve that couldn't come (12-25), 11 L, 1.2 L at the flag.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void WhatHeFlagged()
    {
        if (Replay() is not { } heard)
        {
            return;
        }
        Assert.True(heard.Drops.Count <= 4, string.Join(" | ", heard.Drops));
        Assert.Equal([(600, 300), (360, 60)], heard.Marks);
        Assert.Equal([11], heard.Fills);
    }

    /// <summary>The leader's time still to spend in the pits. Motegi at 862 s: 6 laps left, 8 in a tank, 6 used, 2 still in, so 4 short:
    /// one stop, 22.9 + 4 × 3.19 ÷ 2.60 = 27.8 s. Fuel to the end, none. Ten laps short on an 8-lap tank, two stops.</summary>
    [Theory]
    [InlineData(6, 8, 6, 27.8)]
    [InlineData(2, 8, 6, 0)]
    [InlineData(4, 8, 0, 0)]
    [InlineData(12, 8, 6, 58.1)]
    [InlineData(5, 8, 11, 29.0)]
    public void TheLeadersStops(int laps, int tankLaps, int used, double seconds) =>
        Assert.Equal(seconds, CarPitsWatch.StopsS(laps, tankLaps, used, new FuelStop(22.9, 3.19 / 2.60)), 1);
}
