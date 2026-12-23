namespace Soma.Tests;

public class SessionTests
{
    [Fact]
    public void NewSessionNumIsSessionChange()
    {
        // P -> Q on one server: SessionNum 0 -> 1, same SubSessionID
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 0, subSessionId: 7);
        session.HandleFrame(SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 1, subSessionId: 7));
        Assert.Single(session.Events.OfType<SessionChanged>());
    }

    [Fact]
    public void NewSubSessionIdIsSessionChange()
    {
        // Server switch (20261019-175649): SessionNum stays 0, SubSessionID 89493421 -> 89494186
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 0, subSessionId: 89493421);
        session.HandleFrame(SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 0, subSessionId: 89494186));
        Assert.Single(session.Events.OfType<SessionChanged>());
    }

    /// <summary>Practice, qualifying and the race of one event keep the cars' laps: the race opens on qualifying pace
    /// (12-14). Another event starts Soma fresh (Pipeline.StartEvent, 12-20).</summary>
    [Fact]
    public void SameSubSessionKeepsTheCars()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 1, subSessionId: 7);
        session.Cars[12] = PaceWindowTests.WithLaps(12, 48.7, 49.1, 48.9);
        Session race = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2, subSessionId: 7);
        race.Cars[12] = new Car(12, 16, 2, 0, TrackSurface.OnTrack, 0.5, 0);
        session.HandleFrame(race);
        Assert.Equal(3, session.Cars[12].Laps[2].Count);
    }

    [Fact]
    public void SessionChangeFiresOnce()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 0);
        int changes = 0;
        for (int i = 0; i < 4; i++)
        {
            session.HandleFrame(SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 1));
            changes += session.Events.OfType<SessionChanged>().Count();
        }
        Assert.Equal(1, changes);
    }

    /// <summary>12-09 Daytona: four "session changed" live while his car loaded, none in the
    /// recording. A frame naming another session that flips straight back is skipped, not a change.</summary>
    [Fact]
    public void OneFrameGlitchIsNoSessionChange()
    {
        Session? session = null;
        int changes = 0;
        foreach ((Frame frame, int i) in Recordings.Loader("rolling_start").Frames().Take(40).Select((f, i) => (f, i)))
        {
            Frame seen = i == 20 ? frame with { SessionNum = frame.SessionNum + 1 } : frame;
            session = Handler.OnFrame(session, seen, null).Session;
            changes += session.Events.OfType<SessionChanged>().Count();
        }
        Assert.Equal(0, changes);
    }

    /// <summary>A real switch (another server here) counts once it has held for a second.</summary>
    [Fact]
    public void SwitchCountsOnceHeld()
    {
        Session? session = null;
        var changedAt = new List<int>();
        int? firstTick = null;
        foreach ((Frame frame, int i) in Recordings.Loader("rolling_start").Frames().Take(60).Select((f, i) => (f, i)))
        {
            Frame seen = i >= 20 ? frame with { Info = frame.Info with { Weekend = frame.Info.Weekend with { SubSessionId = 5 } } } : frame;
            firstTick ??= i == 20 ? frame.SessionTick : null;
            session = Handler.OnFrame(session, seen, null).Session;
            if (session.Events.OfType<SessionChanged>().Any())
            {
                changedAt.Add(frame.SessionTick);
            }
        }
        int at = Assert.Single(changedAt);
        Assert.InRange(at - firstTick!.Value, Session.SwitchHoldTicks, Session.SwitchHoldTicks + 12);
        Assert.Equal(5, session!.SubSessionId);
    }

    [Fact]
    public void OneSessionNoSessionChange()
    {
        Session? session = null;
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            Assert.DoesNotContain(session.Events, e => e is SessionChanged);
        }
    }

    [Fact]
    public void PlayerCarIdxFollowsServerSwitch()
    {
        // 20261019-175649: PlayerCarIdx 35 -> 18 on the race server. Built in code; the
        // real recording spans two servers and has no fixture yet.
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.PlayerCarIdx = 35;
        Session raceServer = SessionFlagTests.SessionWith(SessionFlags.None, subSessionId: 1);
        raceServer.PlayerCarIdx = 18;
        session.HandleFrame(raceServer);
        Assert.Equal(18, session.PlayerCarIdx);
    }

    /// <summary>The Ricard pit test 12-22 (his flag: "on the grid, it didn't say the plan"): one Soma, an AI race restarted.
    /// An AI race is sub-session 0 and session 0 every time, so nothing started fresh and the first run's plan and stops
    /// carried over; only the clock going back tells (259.5 s, then 69.3). A jitter isn't a restart, and a hosted race
    /// (a real sub-session id) keeps its state through a rejoin. Replays can't show the plan itself: it comes from his saved
    /// plan and races.db, which a replay doesn't have.</summary>
    [Theory]
    [InlineData(0, 259.5, 69.3, true)]
    [InlineData(0, 259.5, 256.0, false)]
    [InlineData(0, 259.5, 260.0, false)]
    [InlineData(89493421, 259.5, 69.3, false)]
    public void ARestartedAiRaceIsTheClockGoingBack(int subSession, double wasS, double nowS, bool restarted)
    {
        Frame first = Recordings.Loader("rolling_start").Frames().First();
        Frame At(double t) => first with { SessionTime = t, Info = first.Info with { Weekend = first.Info.Weekend with { SubSessionId = subSession } } };
        Assert.Equal(restarted, Session.FromFrame(At(wasS)).Restarted(At(nowS)));
    }
}
