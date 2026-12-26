namespace Soma.Tests;

/// <summary>A car lapping him, counted in (Chris, 12-09). Player car 0, 5.5 laps in; the lapper
/// (car 1) is a lap up and laps in 90 s, so 0.01 lap behind him is 0.9 s.</summary>
public class BlueFlagTests
{
    private static Session At(double time, double lapperBehindLaps, int lapperLapsUp = 1)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionTime = time;
        var me = new Car(0, 9, 0, time, TrackSurface.OnTrack, 0.5, 5);
        double lapperDist = 0.5 - lapperBehindLaps;
        var lapper = new Car(1, 1, 0, time, TrackSurface.OnTrack, lapperDist, 5 + lapperLapsUp);
        lapper.Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(1, 0, 5, 90.0, 0, 0) };
        session.Cars[0] = me;
        session.Cars[1] = lapper;
        return session;
    }

    private static List<string> Said(BlueFlagWatch watch, params (double Time, double Behind)[] steps) =>
        steps.Select(s => watch.Update(At(s.Time, s.Behind))?.ToSpeech()).OfType<string>().ToList();

    [Fact]
    public void CountsTheLapperIn() =>
        Assert.Equal(["P1 lapping you, 5 seconds back", "3 seconds", "1 second"],
            Said(new BlueFlagWatch(), (-1, 0.1), (0, 0.07), (1, 0.055), (2, 0.03), (3, 0.01)));

    [Fact]
    public void HoveringAtAMarkSaysItOnce() =>
        Assert.Equal(["P1 lapping you, 5 seconds back", "1 second"],
            Said(new BlueFlagWatch(), (-1, 0.1), (0, 0.07), (1, 0.05), (2, 0.009), (3, 0.013), (4, 0.008)));

    [Fact]
    public void SameCarIsQuietForAMinute()
    {
        var watch = new BlueFlagWatch();
        Assert.Equal(["P1 lapping you, 5 seconds back"], Said(watch, (-1, 0.1), (0, 0.07), (1, 0.05)));
        Assert.Empty(Said(watch, (10, 0.2), (20, 0.07), (21, 0.05))); // gone past, back within 60 s
        Assert.Equal(["P1 lapping you, 5 seconds back"], Said(watch, (80, 0.2), (90, 0.07), (91, 0.05)));
    }

    /// <summary>Two races in one event: counted in 1,500 s into the first, coming again 90 s into the second. The clock
    /// started over, so the 60 s of quiet (12-25) isn't 1,470 more.</summary>
    [Fact]
    public void CountedInTheLastRaceIsNoQuietInTheNext()
    {
        var watch = new BlueFlagWatch();
        Assert.Equal(["P1 lapping you, 5 seconds back"], Said(watch, (1499, 0.1), (1500, 0.07), (1501, 0.05)));
        Session[] next = [At(80, 0.2), At(90, 0.07), At(91, 0.05)];
        Array.ForEach(next, s => s.SubSessionId++);
        Assert.Equal(["P1 lapping you, 5 seconds back"], [.. next.Select(s => watch.Update(s)?.ToSpeech()).OfType<string>()]);
    }

    private static readonly double[] Closing = [0.07, 0.05, 0.03, 0.01];

    [Fact]
    public void CarOnTheSameLapIsNotLappingHim()
    {
        var watch = new BlueFlagWatch();
        Assert.Empty(Closing.Select((b, i) => watch.Update(At(i, b, lapperLapsUp: 0))).OfType<BlueFact>());
    }

    /// <summary>12-12 Michigan, live only (a replay starts fresh): a car from an earlier race, missing from every frame,
    /// held frozen a lap "up" behind him; said every other lap. A car not in this frame isn't counted in.</summary>
    [Fact]
    public void ACarMissingFromTheFrameIsNotLappingHim()
    {
        // The steps of CountsTheLapperIn (three calls there), but the lapper's last report is 100 s old each frame.
        static Session Ghost(double time, double behind)
        {
            Session session = At(time, behind);
            session.SessionTime = time + 100;
            session.Cars[0] = new Car(0, 9, 0, time + 100, TrackSurface.OnTrack, 0.5, 5);
            return session;
        }
        var watch = new BlueFlagWatch();
        (double Time, double Behind)[] steps = [(-1, 0.1), (0, 0.07), (1, 0.055), (2, 0.03), (3, 0.01)];
        Assert.Empty(steps.Select(s => watch.Update(Ghost(s.Time, s.Behind))).OfType<BlueFact>());
    }

    /// <summary>12-09 Pocono: restarting beside the leaders, each car already a second back was
    /// counted in, 41 times. A car first seen inside the window is ignored until it drops back out.</summary>
    [Fact]
    public void FirstSeenInsideTheWindowIsNotCountedUntilItDropsOut()
    {
        var watch = new BlueFlagWatch();
        Assert.Empty(Said(watch, (0, 0.03), (1, 0.01), (2, 0.005)));          // restart: right behind
        Assert.Equal(["P1 lapping you, 5 seconds back"], Said(watch, (10, 0.12), (11, 0.05))); // dropped out, came back
    }
}
