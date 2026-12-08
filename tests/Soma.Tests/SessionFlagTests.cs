namespace Soma.Tests;

public class SessionFlagTests
{
    internal static Session SessionWith(SessionFlags flags, int sessionNum = 0, int subSessionId = 0) => new()
    {
        SubSessionId = subSessionId,
        SessionUid = 0,
        SessionId = 0,
        SessionNum = sessionNum,
        SessionTime = 0,
        SessionTick = 0,
        SessionType = SessionType.Race,
        DurationType = DurationType.Timed,
        SessionTimeTotal = 0,
        SessionTimeRemain = 0,
        SessionLapsTotal = 0,
        SessionLapsRemain = 0,
        PlayerCarIdx = 0,
        Flags = flags,
    };

    [Fact]
    public void RawFlagsKeepOnlyNamedOnes()
    {
        Assert.Equal(SessionFlags.Green, SessionFlagsExtensions.FromRaw(0x10040004));
    }

    [Fact]
    public void NoEventWhenFlagsUnchanged()
    {
        // rolling_start: no flag change 70.0-74.8 s
        Session? session = null;
        int frames = 0;
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            session = Handler.DoStuff(session, frame, null).Session;
            if (session.SessionTime > 74.8)
            {
                break;
            }
            frames++;
            Assert.DoesNotContain(session.Events, e => e is FlagsChanged);
        }
        Assert.Equal(49, frames);
    }

    [Fact]
    public void GreenAtStartSpokenOnce()
    {
        // rolling_start: green + start_go at 83.88 s
        Session? session = null;
        int greens = 0;
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            StuffPacket packet = Handler.DoStuff(session, frame, null);
            session = packet.Session;
            greens += packet.EventFacts.Count(f => f is FlagsChangedFact { NewFlag: SessionFlags.Green });
        }
        Assert.Equal(1, greens);
    }

    [Fact]
    public void FlagTurningOffNotSpoken()
    {
        // rolling_start: green off at 112.48 s
        Session? session = null;
        SessionFlags before = SessionFlags.None;
        StuffPacket? packet = null;
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            before = session?.Flags ?? SessionFlags.None;
            packet = Handler.DoStuff(session, frame, null);
            session = packet.Session;
            if (session.SessionTime >= 112.48)
            {
                break;
            }
        }
        Assert.NotNull(packet);
        Assert.True(before.HasFlag(SessionFlags.Green));
        Assert.False(packet.Session.Flags.HasFlag(SessionFlags.Green));
        Assert.DoesNotContain(packet.EventFacts, f => f is FlagsChangedFact);
    }

    [Fact]
    public void OnlyNewlyOnFlagsSpoken()
    {
        Session session = SessionWith(SessionFlags.Green);
        session.HandleFrame(SessionWith(SessionFlags.Green | SessionFlags.Yellow));
        List<EventFact> facts = Handler.HandleSessionEvents(session);
        Assert.Equal([new FlagsChangedFact(SessionFlags.Yellow)], facts);
    }

    [Fact]
    public void UnknownSessionType()
    {
        Assert.Equal(SessionType.Unknown, SessionTypes.Parse("TEST_UNKNOWN"));
    }
}
