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

    /// <summary>12-27 Road America, laps 45 to 46: "Ruiz lapping you, 5 seconds back" three times in two minutes as Ruiz hovered
    /// about 5 s back. His rule (12-28): "once per car, until that number changes"; the approach ends only when it drops out of
    /// the window.</summary>
    [Fact]
    public void HoveringByAMarkForMinutesSaysItOnce() =>
        Assert.Equal(["P1 lapping you, 5 seconds back"],
            Said(new BlueFlagWatch(), (-1, 0.1), (0, 0.05), (70, 0.07), (71, 0.05), (140, 0.075), (141, 0.05)));

    /// <summary>A second lapper, car 2, farther back: it waits until it's the nearest (12-28).</summary>
    private static Session WithFarther(double time, double nearBehind, double farBehind)
    {
        Session session = At(time, nearBehind);
        var far = new Car(2, 2, 0, time, TrackSurface.OnTrack, 0.5 - farBehind, 6);
        far.Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(2, 0, 5, 90.0, 0, 0) };
        session.Cars[2] = far;
        return session;
    }

    /// <summary>A restart with car 1 right behind him (not counted until it drops out); car 2 comes from beyond the window. 12-28
    /// Road America: a lapper 5 s back was named with two closer ones between, "I thought would be lapping me before him".</summary>
    [Fact]
    public void AFartherLapperWaitsForTheNearestOne()
    {
        var watch = new BlueFlagWatch();
        (double Time, double Near, double Far)[] steps = [(0, 0.01, 0.12), (1, 0.01, 0.05), (2, 0.008, 0.03), (3, 0.009, 0.015)];
        Assert.Empty(steps.Select(s => watch.Update(WithFarther(s.Time, s.Near, s.Far))).OfType<BlueFact>());
    }

    /// <summary>Quiet while the rejoin call runs (12-28, his: "I'm in a don't get killed by rejoin state"); back up to speed, a
    /// lapper already close is counted at once, at its gap now (2.25 s: "2 seconds", not the 3 s mark above it).</summary>
    [Fact]
    public void QuietWhileRejoiningThenCountedAtOnce()
    {
        var watch = new BlueFlagWatch();
        Assert.Null(watch.Update(At(0, 0.1), rejoining: true));
        Assert.Null(watch.Update(At(1, 0.03), rejoining: true));
        Assert.Equal(["P1 lapping you, 2 seconds back", "1 second"],
            new[] { At(2, 0.025), At(3, 0.02), At(4, 0.01) }.Select(s => watch.Update(s)?.ToSpeech()).OfType<string>());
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

    /// <summary>road_america_lappers_rejoin: 12-27 Road America 180 min race (Merc GT3), 6040-6110 s, every 2nd frame. Off pit
    /// road at 6060 s after the lap-43 stop, with lappers already close: cars 40 and 1 (0.3 s apart) 3 s back, both by him at
    /// 6066 s; car 10 then 1 to 2 s behind him for the rest of it, and on for minutes after. Nothing was said: first seen inside
    /// the window, they were never counted, and farther lappers were named instead, as if next (his, 12-28: "I saw 2 other
    /// cars that I thought would be lapping me before him"). His rule: the nearest lappers are counted, a bunch of them one
    /// call, as faster cars are.</summary>
    [Fact]
    public void LappersAlreadyCloseOffPitRoadAreCounted()
    {
        List<string> said = [.. SaidIn("road_america_lappers_rejoin").Select(s => $"{s.Time:F1} car {s.Fact.CarIdx}: {s.Fact.ToSpeech()}")];

        Assert.Equal([
            "6060.2 car 40: P5 and 1 more lapping you, 3 seconds back",
            "6063.6 car 40: 1 second",
            "6065.8 car 10: P6 lapping you, 4 seconds back",
            "6066.8 car 10: 3 seconds",
            "6099.2 car 10: 1 second",
        ], said);
    }

    private static List<(double Time, BlueFact Fact)> SaidIn(string fixture)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<(double, BlueFact)>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<BlueFact>().Select(f => (frame.SessionTime, f)));
        }
        return said;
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
