namespace Soma.Tests;

// Stubs carried over from the Python suite. Each names what it waits on.

public class LapsLeftTests
{
    private const string Design = "laps left: his design (extrapolate from the leader's last crossing; finish rule unmeasured)";

    [Fact]
    public void TimedRaceDetected()
    {
        Session session = Recordings.Replay("rolling_start");
        Assert.Equal(DurationType.Timed, session.DurationType);
    }

    [Fact]
    public void LapRaceDetected() => Assert.Equal(DurationType.Laps, DurationTypes.Parse("15"));

    [Fact]
    public void UnknownDurationIsUnknown() => Assert.Equal(DurationType.Unknown, DurationTypes.Parse("lots"));

    [Fact]
    public void LapsLeftNoneWithoutP1() => Assert.Null(SessionFlagTests.SessionWith(SessionFlags.None).EstimateLapsLeft());

    [Fact(Skip = Design)] public void TwoToGoSpokenOnce() { }
    [Fact(Skip = Design)] public void OneToGoOnWhite() { }
    [Fact(Skip = Design)] public void TimeRunsOutWithLeaderAtLine() { }
    [Fact(Skip = Design)] public void LapsLeftFromLastCrossing() { }
    [Fact(Skip = Design)] public void LapsLeftSteadyThroughTheLap() { }
    [Fact(Skip = Design)] public void LapsLeftLastLapWhenTimeRunsOutMidLap() { }
    [Fact(Skip = Design)] public void LapsLeftNoneBeforeBestLap() { }
    [Fact(Skip = Design)] public void LapsLeftNoneWithoutLapsThisSession() { }
}

public class CaughtOutlierTests
{
    // 10-20 race (20261020-112829). The 60.9 s call was a session change counted as a lap:
    // fixed, CarTests.SessionChangeIsNotALap. The 7.4 s call was right: P9 (car 6) went off
    // track for 4.8 s; official laps 68.577 vs 61.146 s.
    [Fact(Skip = "his call: a gain from the other car's off (P9 went off) said differently?")]
    public void GainFromAnOffIsCalledAsAnOff() { }
}

public class RecorderTests
{
    [Fact(Skip = "C# recorder not written yet (comes with the live loop)")]
    public void EveryYamlTickIsAFrameTick() { }
}
