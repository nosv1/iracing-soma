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

    [Fact]
    public void OneSessionNoSessionChange()
    {
        Session? session = null;
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            session = Handler.DoStuff(session, frame, null).Session;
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
}
