namespace Soma.Tests;

public class SessionFlagTests
{
    internal static Session SessionWith(
        SessionFlags flags, int sessionNum = 0, int subSessionId = 0, SessionType type = SessionType.Race) => new()
    {
        SubSessionId = subSessionId,
        SessionUid = 0,
        SessionId = 0,
        SessionNum = sessionNum,
        SessionTime = 0,
        SessionTick = 0,
        SessionType = type,
        DurationType = DurationType.Timed,
        SessionTimeTotal = 0,
        SessionTimeRemain = 0,
        SessionLapsTotal = 0,
        SessionLapsRemain = 0,
        PlayerCarIdx = 0,
        Flags = flags,
    };

    private static List<EventFact> FlagFactsFor(SessionType type, SessionFlags before, SessionFlags after)
    {
        Session session = SessionWith(before, type: type);
        session.HandleFrame(SessionWith(after, type: type));
        return Handler.HandleSessionEvents(session);
    }

    [Fact]
    public void QualifyingSaysOnlyYellows()
    {
        // Chris, 12-08: in qualifying no green, white or checkered; yellow in case of other cars.
        foreach (SessionType type in new[] { SessionType.LoneQualify, SessionType.OpenQualify })
        {
            QualifyingCase(type);
        }
    }

    private static void QualifyingCase(SessionType type)
    {
        Assert.Empty(FlagFactsFor(type, SessionFlags.None, SessionFlags.Green));
        Assert.Empty(FlagFactsFor(type, SessionFlags.Green, SessionFlags.Green | SessionFlags.White));
        Assert.Empty(FlagFactsFor(type, SessionFlags.Green, SessionFlags.Checkered));
        Assert.Equal(
            [new FlagsChangedFact(SessionFlags.Yellow)],
            FlagFactsFor(type, SessionFlags.Green, SessionFlags.Green | SessionFlags.Yellow));
        Assert.Equal(
            [new FlagsChangedFact(SessionFlags.YellowWaving)],
            FlagFactsFor(type, SessionFlags.Green, SessionFlags.Green | SessionFlags.YellowWaving));
    }

    /// <summary>Chris, 12-08: no debris call all night (iRacing raised it 20 times). irsdk:
    /// red 0x10, debris 0x40.</summary>
    [Fact]
    public void DebrisAndRedAreSpoken()
    {
        Assert.Equal(SessionFlags.Debris, SessionFlagsExtensions.FromRaw(0x40));
        Assert.Equal(SessionFlags.Red, SessionFlagsExtensions.FromRaw(0x10));
        Assert.Equal(
            [new FlagsChangedFact(SessionFlags.Debris)],
            FlagFactsFor(SessionType.Race, SessionFlags.Green, SessionFlags.Green | SessionFlags.Debris));
    }

    /// <summary>Chris, 12-08: no meatball after his oval crash (iRacing raised black at 318.1 s and
    /// repair at 328.0 s). They're about him, so every session says them, qualifying too.</summary>
    /// <summary>01-01 Motegi (his: "once per flag"): the debris flag blinked back every 10 to 45 s and "Debris" was said five
    /// times in two minutes. Back within 60 s of going off, it's the same flag: said once; after 60 s clear, a new one.</summary>
    [Fact]
    public void DebrisIsSaidOncePerFlag()
    {
        Session session = SessionWith(SessionFlags.Green);
        int said = 0;
        foreach ((double t, SessionFlags flags) in new (double, SessionFlags)[]
        {
            (10, SessionFlags.Green | SessionFlags.Debris), (14, SessionFlags.Green), (25, SessionFlags.Green | SessionFlags.Debris),
            (30, SessionFlags.Green), (70, SessionFlags.Green | SessionFlags.Debris), (75, SessionFlags.Green),
            (140, SessionFlags.Green | SessionFlags.Debris),
        })
        {
            Session next = SessionWith(flags);
            next.SessionTime = t;
            session.HandleFrame(next);
            said += Handler.HandleSessionEvents(session).Count(f => f is FlagsChangedFact { NewFlag: SessionFlags.Debris });
        }

        Assert.Equal(2, said); // 10 s, and 140 s (65 s after it last went off); not 25 s or 70 s
    }

    [Fact]
    public void BlackAndMeatballAreSpokenEverywhere()
    {
        Assert.Equal(SessionFlags.Black, SessionFlagsExtensions.FromRaw(0x10000));
        Assert.Equal(SessionFlags.Meatball, SessionFlagsExtensions.FromRaw(0x100000));
        foreach (SessionType type in new[] { SessionType.Race, SessionType.LoneQualify, SessionType.Practice })
        {
            Assert.Equal([new FlagsChangedFact(SessionFlags.Meatball)],
                FlagFactsFor(type, SessionFlags.Green, SessionFlags.Green | SessionFlags.Meatball));
            Assert.Equal(type == SessionType.Race ? [] : [new FlagsChangedFact(SessionFlags.Black)], // a race's is PenaltyWatch's (12-24)
                FlagFactsFor(type, SessionFlags.Green, SessionFlags.Green | SessionFlags.Black));
        }
    }

    [Fact]
    public void RaceSaysEveryFlagButWhite()
    {
        Assert.Equal(
            [new FlagsChangedFact(SessionFlags.Checkered)],
            FlagFactsFor(SessionType.Race, SessionFlags.Green, SessionFlags.Green | SessionFlags.Checkered));
        Assert.Empty(FlagFactsFor(SessionType.Race, SessionFlags.Green, SessionFlags.Green | SessionFlags.White)); // "Last lap" says it (his, 12-13)
    }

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
            session = Handler.OnFrame(session, frame, null).Session;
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
            FrameResult packet = Handler.OnFrame(session, frame, null);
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
        FrameResult? packet = null;
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            before = session?.Flags ?? SessionFlags.None;
            packet = Handler.OnFrame(session, frame, null);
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

    /// <summary>Chris, 12-09: one phrase per flag, not the enum name.</summary>
    [Theory]
    [InlineData((uint)SessionFlags.YellowWaving, "Yellow")]
    [InlineData((uint)SessionFlags.Yellow, "Yellow")]
    [InlineData((uint)SessionFlags.Green, "Green")]
    [InlineData((uint)SessionFlags.Meatball, "Meatball")]
    [InlineData((uint)SessionFlags.Checkered, "Checkered flag")]
    public void FlagIsSaidAsAPhrase(uint flag, string said) =>
        Assert.Equal(said, new FlagsChangedFact((SessionFlags)flag).ToSpeech());

    [Fact]
    public void EverySpokenFlagHasAPhrase()
    {
        foreach (SessionFlags flag in SessionFlagsExtensions.Known)
        {
            Assert.False(string.IsNullOrEmpty(FlagsChangedFact.Phrase(flag)));
        }
    }
}
