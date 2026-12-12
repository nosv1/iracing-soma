namespace Soma.Tests;

/// <summary>Session timing (Chris, 12-09): grid up, gridding closing, minutes left in practice and
/// qualifying. The golden transcripts cover the real sessions; these cover the edges.</summary>
public class SessionTimingTests
{
    private static Session At(SessionType type, SessionState state, double remain, double total = 1200, bool inCar = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        session.State = state;
        session.SessionTimeRemain = remain;
        session.SessionTimeTotal = total;
        session.PlayerInCar = inCar;
        return session;
    }

    private static List<string> Said(Session before, Session after)
    {
        before.HandleFrame(after);
        return Handler.HandleSessionEvents(before).Select(fact => fact.ToSpeech()).ToList();
    }

    [Fact]
    public void GriddingOpensOutOfTheCar() =>
        Assert.Equal(["Gridding has started"], Said(
            At(SessionType.Race, SessionState.CoolDown, -1), At(SessionType.Race, SessionState.GetInCar, 119)));

    [Fact]
    public void AlreadyInTheCarNoGridCall() =>
        Assert.Empty(Said(
            At(SessionType.Race, SessionState.CoolDown, -1), At(SessionType.Race, SessionState.GetInCar, 119, inCar: true)));

    [Fact]
    public void GriddingClosingInATimedRace() =>
        Assert.Equal(["1 minute until gridding closes"], Said(
            At(SessionType.Race, SessionState.GetInCar, 60.4), At(SessionType.Race, SessionState.GetInCar, 59.9)));

    [Theory]
    [InlineData(30.2, 29.9, "30 seconds")]
    [InlineData(5.05, 4.95, "5 seconds")]
    [InlineData(3.1, 2.95, "3")]
    [InlineData(1.05, 0.98, "1")]
    [InlineData(16.0, 9.0, "10 seconds")] // a stall past 15 and 10: only the current one
    public void GriddingCountsDown(double before, double after, string said) =>
        Assert.Equal([said], Said(
            At(SessionType.Race, SessionState.GetInCar, before), At(SessionType.Race, SessionState.GetInCar, after)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GriddingEndedIsSaidInOrOutOfTheCar(bool inCar) =>
        Assert.Equal(["Gridding has ended"], Said(
            At(SessionType.Race, SessionState.GetInCar, 0.5, inCar: inCar), At(SessionType.Race, SessionState.Warmup, -1, inCar: inCar)));

    /// <summary>12-10, his: the countdown in the car on the grid too (it used to be out of the car only).</summary>
    [Fact]
    public void GriddingClosingIsSaidInTheCarToo() =>
        Assert.Single(Said(
            At(SessionType.Race, SessionState.GetInCar, 60.4, inCar: true),
            At(SessionType.Race, SessionState.GetInCar, 59.9, inCar: true)));

    /// <summary>A lap race holds 604800 (its total) through gridding: the session has no countdown to say; the
    /// player's <see cref="GridWatch"/> counts it from an assumed 120 s (12-12).</summary>
    [Fact]
    public void LapRaceGriddingHasNoCountdown() =>
        Assert.Empty(Said(
            At(SessionType.Race, SessionState.GetInCar, 604800, total: 604800),
            At(SessionType.Race, SessionState.GetInCar, 604800, total: 604800)));

    [Theory]
    [InlineData(600.2, 599.9, "10 minutes left in practice")]
    [InlineData(60.1, 59.95, "1 minute left in practice")]
    public void PracticeMinuteMarks(double before, double after, string said) =>
        Assert.Equal([said], Said(
            At(SessionType.Practice, SessionState.Racing, before), At(SessionType.Practice, SessionState.Racing, after)));

    [Fact]
    public void QualifyingMinuteMark() =>
        Assert.Equal(["5 minutes left in qualifying"], Said(
            At(SessionType.LoneQualify, SessionState.Racing, 300.1), At(SessionType.LoneQualify, SessionState.Racing, 299.9)));

    /// <summary>-1 is iRacing's "no time" for a frame at a session start: not a mark passed.</summary>
    [Fact]
    public void NoTimeIsNotAMark() =>
        Assert.Empty(Said(
            At(SessionType.Practice, SessionState.Racing, 120), At(SessionType.Practice, SessionState.Racing, -1)));

    [Fact]
    public void RaceClockIsNotSessionTiming() =>
        Assert.Empty(Said(
            At(SessionType.Race, SessionState.Racing, 300.1), At(SessionType.Race, SessionState.Racing, 299.9)));
}
