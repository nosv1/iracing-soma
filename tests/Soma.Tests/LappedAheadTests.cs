namespace Soma.Tests;

/// <summary>Catching a car he's lapping (Chris, 12-12). Player car 0, 5.5 laps in, laps in 90 s, so 0.01 lap ahead
/// is 0.9 s: 0.04 lap is 3.6 s (before the 3 s mark), 0.03 lap is 2.7 s (past it). Lapped cars are on lap 4.</summary>
public class LappedAheadTests
{
    /// <summary>Other cars as (lap ahead of him on the road, laps completed).</summary>
    private static Session At(double time, params (double Ahead, int Laps)[] cars)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionTime = time;
        session.State = SessionState.Racing;
        var me = new Car(0, 9, 0, time, TrackSurface.OnTrack, 0.5, 5);
        me.Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(0, 0, 5, 90.0, 0, 0) };
        session.Cars[0] = me;
        for (int i = 0; i < cars.Length; i++)
        {
            session.Cars[i + 1] = new Car(i + 1, 10 + i, 0, time, TrackSurface.OnTrack, 0.5 + cars[i].Ahead, cars[i].Laps);
        }
        return session;
    }

    private static List<string> Said(LappedAheadWatch watch, params Session[] frames) =>
        frames.Select(f => watch.Update(f)?.ToSpeech()).OfType<string>().ToList();

    [Fact]
    public void SaidOnceAsHeClosesPastTheMark() =>
        Assert.Equal(["Blue flag car ahead, 3 seconds"], Said(new LappedAheadWatch(),
            At(0, (0.05, 4)), At(1, (0.04, 4)), At(2, (0.03, 4)), At(3, (0.02, 4)), At(4, (0.01, 4))));

    /// <summary>Out of the pits with a lapped car already 2.7 s ahead (inside the 3 s mark): said at once (12-28, his: "I need
    /// that call so that I know that I'm approaching a lapped car"). After a restart it isn't (the next test's first frame).</summary>
    [Fact]
    public void ALappedCarCloseOffPitRoadIsSaid()
    {
        Session inLane = At(0, (0.03, 4));
        inLane.PlayerCar!.OnPitRoad = true;
        Assert.Equal(["Blue flag car ahead, 3 seconds"], Said(new LappedAheadWatch(), inLane, At(1, (0.03, 4)), At(2, (0.02, 4))));
    }

    /// <summary>The sweep after Motegi 01-01 (faster cars out of the pits behind him, never said): a lapped car that comes out of
    /// the pits 2.7 s ahead of him, inside the 3 s mark, is said at once; before, only his own pit exit counted.</summary>
    [Fact]
    public void ALappedCarOutOfThePitsAheadIsSaid()
    {
        Session first = At(0, (0.03, 4));
        Car lapped = first.Cars[1];
        var inLane = new Car(1, 10, 0, 0, TrackSurface.OnTrack, 0.53, 4) { OnPitRoad = true };
        lapped.HandleFrame(inLane);
        lapped.HandleFrame(new Car(1, 10, 0, 0.5, TrackSurface.OnTrack, 0.53, 4));
        Session next = At(1, (0.025, 4));
        next.Cars[1] = lapped;
        lapped.HandleFrame(new Car(1, 10, 0, 1, TrackSurface.OnTrack, 0.525, 4));

        Assert.Equal(0.5, lapped.LeftPitRoadAtS);
        Assert.Equal(["Blue flag car ahead, 3 seconds"], Said(new LappedAheadWatch(), next));
    }

    [Fact]
    public void ALappedCarFirstSeenInsideTheMarkIsNotSaid() =>
        Assert.Empty(Said(new LappedAheadWatch(), At(0, (0.03, 4)), At(1, (0.02, 4))));

    /// <summary>Two races in one event: said 1,500 s into the first, caught again 90 s into the second. The clock started
    /// over, so the 60 s of quiet (12-25) isn't 1,470 more.</summary>
    [Fact]
    public void SaidInTheLastRaceIsNoQuietInTheNext()
    {
        var watch = new LappedAheadWatch();
        Assert.Equal(["Blue flag car ahead, 3 seconds"], Said(watch, At(1500, (0.04, 4)), At(1501, (0.03, 4))));
        Session[] next = [At(90, (0.04, 4)), At(91, (0.03, 4))];
        Array.ForEach(next, s => s.SubSessionId++);
        Assert.Equal(["Blue flag car ahead, 3 seconds"], Said(watch, next));
    }

    /// <summary>Three lapped cars 0.9 s and 0.45 s apart (under the 1 s group gap): one call.</summary>
    [Fact]
    public void AClumpIsOneCall() =>
        Assert.Equal(["Next 3 cars are blue flags, 3 seconds"], Said(new LappedAheadWatch(),
            At(0, (0.04, 4), (0.05, 4), (0.055, 4)), At(1, (0.03, 4), (0.04, 4), (0.045, 4))));

    /// <summary>The second car is on his lap, racing him (P11), behind the third (lapped): it may be held up, so it's
    /// named (his call, 12-12).</summary>
    [Fact]
    public void ACarRacingHimBehindABlueFlagIsNamed() =>
        Assert.Equal(["2 blue flags ahead of P11, 3 seconds"], Said(new LappedAheadWatch(),
            At(0, (0.04, 4), (0.05, 5), (0.055, 4)), At(1, (0.03, 4), (0.04, 5), (0.045, 4))));

    /// <summary>A car racing him already past the lapped car (0.9 s up the road from it) isn't held up by it: not named.</summary>
    [Fact]
    public void ACarRacingHimPastTheBlueFlagIsNotNamed() =>
        Assert.Equal(["Blue flag car ahead, 3 seconds"], Said(new LappedAheadWatch(),
            At(0, (0.04, 4), (0.05, 5)), At(1, (0.03, 4), (0.04, 5))));

    /// <summary>12-12 Charlotte (20261212-170158, 1538.8 s), him P2 on a 30 s lap: the leader 0.0917 lap ahead, side by
    /// side with P19 (0.0928, a lap down), then P18 (0.1146) and P17 (0.1191). Said "Next 3 cars are blue flags", the
    /// leader left out. Here 0.01 lap further first (3.08 s to P19), then as recorded (2.78 s).</summary>
    [Fact]
    public void TheLeaderBesideALappedCarIsNamed()
    {
        static Session Charlotte(double time, double extra)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None);
            session.SessionTime = time;
            session.State = SessionState.Racing;
            var me = new Car(0, 2, 0, time, TrackSurface.OnTrack, 0.5, 31);
            me.Laps[0] = new Dictionary<int, Lap> { [31] = new Lap(0, 0, 31, 30.0, 0, 0) };
            session.Cars[0] = me;
            session.Cars[1] = new Car(1, 1, 0, time, TrackSurface.OnTrack, 0.5 + 0.0917 + extra, 31);
            session.Cars[16] = new Car(16, 19, 0, time, TrackSurface.OnTrack, 0.5 + 0.0928 + extra, 30);
            session.Cars[5] = new Car(5, 18, 0, time, TrackSurface.OnTrack, 0.5 + 0.1146 + extra, 30);
            session.Cars[11] = new Car(11, 17, 0, time, TrackSurface.OnTrack, 0.5 + 0.1191 + extra, 30);
            return session;
        }
        Assert.Equal(["3 blue flags ahead of P1, 3 seconds"], Said(new LappedAheadWatch(), Charlotte(0, 0.01), Charlotte(1, 0)));
    }

    /// <summary>A car racing him well ahead of the lapped car's clump (0.01 lap = 0.9 s up the road from him, the lapped car
    /// 1.8 s further on: past the group gap) is still between him and it, so it's named (his, 12-13).</summary>
    [Fact]
    public void EveryCarRacingHimBetweenHimAndTheBlueFlagIsNamed() =>
        Assert.Equal(["Blue flag ahead of P10, 3 seconds"], Said(new LappedAheadWatch(),
            At(0, (0.02, 5), (0.04, 4)), At(1, (0.01, 5), (0.03, 4))));

    /// <summary>blue_behind_p1: 12-13 Southern National race, 612-653 s, him P2 (car 5). At 651.2 s P1 (car 7) ran 1.9 s up
    /// the road and car 12 (P16, 27 laps down) 1.05 s beyond it: just past the 1 s group gap, so live it said "Blue flag car
    /// ahead" as if the lapped car were next; P1 was (his flag: "I'm pretty sure P1 is ahead of me").</summary>
    [Fact]
    public void P1BetweenHimAndTheLappedCarAtSouthernNational()
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<string>();
        foreach (Frame frame in Recordings.Loader("blue_behind_p1").Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.OfType<LappedAheadFact>().Select(f => f.ToSpeech()));
        }
        Assert.Equal(["Blue flag ahead of P1, 3 seconds"], said);
    }

    [Fact]
    public void CarOnHisLapIsNotSaid() =>
        Assert.Empty(Said(new LappedAheadWatch(), At(0, (0.04, 5)), At(1, (0.03, 5)), At(2, (0.02, 5))));

    /// <summary>Out of the pits 1.8 s behind a lapped car: he can see it.</summary>
    [Fact]
    public void FirstSeenInsideTheMarkIsNotSaid() =>
        Assert.Empty(Said(new LappedAheadWatch(), At(0, (0.02, 4)), At(1, (0.015, 4)), At(2, (0.01, 4))));

    /// <summary>Drops back past the mark and closes again inside a minute: quiet; after it, said again.</summary>
    [Fact]
    public void SameCarIsQuietForAMinute()
    {
        var watch = new LappedAheadWatch();
        Assert.Single(Said(watch, At(0, (0.04, 4)), At(1, (0.03, 4))));
        Assert.Empty(Said(watch, At(20, (0.04, 4)), At(21, (0.03, 4))));
        Assert.Single(Said(watch, At(70, (0.04, 4)), At(71, (0.03, 4))));
    }

    [Fact]
    public void QuietUnderCaution()
    {
        Session closing = At(1, (0.03, 4));
        closing.UnderCaution = true;
        Assert.Empty(Said(new LappedAheadWatch(), At(0, (0.04, 4)), closing));
    }
}
