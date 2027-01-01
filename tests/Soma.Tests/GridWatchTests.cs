namespace Soma.Tests;

/// <summary>The grid alarm and a lap race's countdown (Chris, 12-12). A lap race holds 604800 (its total) on the clock;
/// gridding is taken as 120 s from the session start, so session time 59.5 is 60.5 s left.</summary>
public class GridWatchTests
{
    private const double LapRace = 604800;

    private static Session Gridding(double sessionTime, double remain, double total, bool inCar = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.State = SessionState.GetInCar;
        session.SessionTime = sessionTime;
        session.SessionTimeRemain = remain;
        session.SessionTimeTotal = total;
        session.PlayerInCar = inCar;
        return session;
    }

    private static Session LapRaceAt(double sessionTime, bool inCar = false) => Gridding(sessionTime, LapRace, LapRace, inCar);

    private static Session TimedAt(double remain, bool inCar = false) => Gridding(120 - remain, remain, 1200, inCar);

    private static List<string> Said(GridWatch watch, params Session[] frames)
    {
        var said = new List<string>();
        foreach (Session frame in frames)
        {
            (TimeLeftFact? mark, GridAlarmFact? alarm) = watch.Update(frame);
            said.AddRange(new EventFact?[] { mark, alarm }.OfType<EventFact>().Select(f => f.ToSpeech()));
        }
        return said;
    }

    [Fact]
    public void LapRaceCountsDownFromTheAssumedLength() =>
        Assert.Equal(["1 minute until gridding closes"], Said(new GridWatch(), LapRaceAt(59.5, inCar: true), LapRaceAt(60.5, inCar: true)));

    /// <summary>A timed race's marks come from the session (<see cref="SessionTimingTests"/>), not twice.</summary>
    [Fact]
    public void TimedRaceLeavesTheCountdownToTheSession() =>
        Assert.Empty(Said(new GridWatch(), TimedAt(60.4, inCar: true), TimedAt(59.9, inCar: true)));

    /// <summary>The Nordschleife 01-01 (20270101-080148): a lap race whose grid closed at 60 s, 2 s after "1 minute until
    /// gridding closes", with him out of the car. Gridding ends once the last car is in, so the alarm sounds from its first
    /// second (his: "we need to get in as soon as possible"), in a timed race too.</summary>
    [Fact]
    public void AlarmFromGriddingsFirstSecond()
    {
        Assert.Equal(["Grid alarm, 119 seconds"], Said(new GridWatch(), LapRaceAt(0.5), LapRaceAt(1.5)));
        Assert.Equal(["Grid alarm, 119 seconds"], Said(new GridWatch(), TimedAt(119.5), TimedAt(118.5)));
    }

    [Fact]
    public void AlarmEverySecondOutOfTheCar() =>
        Assert.Equal(["Grid alarm, 10 seconds", "Grid alarm, 9 seconds"],
            Said(new GridWatch(), TimedAt(10.05), TimedAt(9.95), TimedAt(9.5), TimedAt(8.95)));

    [Fact]
    public void NoAlarmInTheCar() =>
        Assert.Empty(Said(new GridWatch(), TimedAt(10.05, inCar: true), TimedAt(9.95, inCar: true), TimedAt(8.95, inCar: true)));

    /// <summary>12-11 Charlotte (20261211-230419): a lap race, out of the car all 120 s. Session time 110.5 is 9.5 s left.</summary>
    [Fact]
    public void LapRaceAlarmsOutOfTheCar() =>
        Assert.Equal(["Grid alarm, 10 seconds", "Grid alarm, 9 seconds"],
            Said(new GridWatch(), LapRaceAt(109.5), LapRaceAt(110.5), LapRaceAt(111.5)));

    /// <summary>Gridding still open past the assumed 120 s: the alarm keeps going.</summary>
    [Fact]
    public void PastTheAssumedEndStillAlarms() =>
        Assert.Equal(["Grid alarm, 0 seconds"], Said(new GridWatch(), LapRaceAt(120.5), LapRaceAt(121.5)));

    /// <summary>A session set to a 60 s grid: session time 51.5 is 8.5 s left.</summary>
    [Fact]
    public void ShorterGridLength() =>
        Assert.Equal(["Grid alarm, 9 seconds"], Said(new GridWatch { LengthS = 60 }, LapRaceAt(50.5), LapRaceAt(51.5)));

    [Fact]
    public void NothingOutsideGridding()
    {
        Session racing = TimedAt(9.5);
        racing.State = SessionState.Racing;
        Assert.Empty(Said(new GridWatch(), TimedAt(10.05), racing));
    }
}
