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
