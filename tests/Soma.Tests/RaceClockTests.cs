using Soma.App;

namespace Soma.Tests;

/// <summary>His lap and what's left, beside each call in What Soma said (Chris, 12-09).</summary>
public class RaceClockTests
{
    private static Session With(DurationType type, double timeLeftS, int lapsLeft, int lapsDone)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.DurationType = type;
        session.SessionTimeRemain = timeLeftS;
        session.SessionLapsRemain = lapsLeft;
        session.Cars[0] = new Car(0, 5, 0, 0, TrackSurface.OnTrack, 0.5, lapsDone);
        return session;
    }

    [Fact]
    public void TimedRaceSaysLapAndTimeLeft() =>
        Assert.Equal("Lap 5 · 12:34 left", RaceClock.Of(With(DurationType.Timed, 754.6, 32767, 4)).Label());

    [Fact]
    public void LapRaceSaysLapsLeft() =>
        Assert.Equal("Lap 13 · 8 laps left", RaceClock.Of(With(DurationType.Laps, 604800, 8, 12)).Label());

    /// <summary>Before the green (no lap yet) and iRacing's week-long "no limit".</summary>
    [Fact]
    public void UnknownPartsAreLeftOut()
    {
        Assert.Equal("4:00 left", RaceClock.Of(With(DurationType.Timed, 240, 32767, -1)).Label());
        Assert.Equal("Lap 1", RaceClock.Of(With(DurationType.Timed, 604800, 32767, 0)).Label());
    }

    [Fact]
    public void CallLogKeepsTheClock()
    {
        var log = new CallLog();
        log.Add("engineer", "Green", 252.9, new RaceClock(1, 1200, null));
        Assert.Equal("Lap 1 · 20:00 left", Assert.Single(log.Recent()).Clock);
    }
}
