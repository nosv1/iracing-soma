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
    private const string Why = "the 60.9 s / 7.4 s calls in 20261020-112829: cause not found yet";

    [Fact(Skip = Why)] public void NoCatchOf60Seconds() { }
    [Fact(Skip = Why)] public void NoCatchOf7Seconds() { }
}

public class RecorderTests
{
    [Fact(Skip = "C# recorder not written yet (comes with the live loop)")]
    public void EveryYamlTickIsAFrameTick() { }
}
