namespace Soma.Tests;

public class CarTests
{
    private const int SessionNum = 3;

    private static Car CreateCar(int idx, int position) =>
        new(idx, position, SessionNum, sessionTime: 0, TrackSurface.OnTrack, lapDist: 0, eventLapsCompleted: 0);

    /// <summary>Laps of 90 + offset seconds, starting at session time 100.</summary>
    private static void AddLaps(Car car, int startLap, int numLaps, int lapTimeOffset)
    {
        var laps = new Dictionary<int, Lap>();
        double sessionTime = 100;
        for (int lapNumber = startLap; lapNumber < startLap + numLaps; lapNumber++)
        {
            double lapTime = 90 + lapTimeOffset;
            sessionTime += lapTime;
            laps[lapNumber] = new Lap(car.Idx, SessionNum, lapNumber, lapTime, sessionTime, sessionTime);
            car.PrevSessionLapNum = lapNumber;
        }
        car.Laps[SessionNum] = laps;
    }

    /// <summary>Adds one lap and runs the best-lap update, as a crossing would.</summary>
    private static void Cross(Car car, int session, int lapNumber, double? lapTime)
    {
        if (!car.Laps.TryGetValue(session, out var laps))
        {
            laps = [];
            car.Laps[session] = laps;
        }
        var lap = new Lap(car.Idx, session, lapNumber, lapTime, 0, 0);
        laps[lapNumber] = lap;
        car.UpdateBestLap(lap);
    }

    [Fact]
    public void GapNoLapsEitherCar()
    {
        Car one = CreateCar(1, 1);
        Car two = CreateCar(2, 2);
        Assert.Null(two.GetGapTo(one));
        Assert.Null(one.GetGapTo(two));
    }

    [Fact]
    public void GapSelfHasNoLaps()
    {
        Car one = CreateCar(1, 1);
        AddLaps(one, 1, 3, 1);
        Car two = CreateCar(2, 2);
        Assert.Null(two.GetGapTo(one));
        Assert.Null(one.GetGapTo(two));
    }

    [Fact]
    public void DeltaGapUnequalLapCounts()
    {
        Car three = CreateCar(1, 1);
        AddLaps(three, 1, 3, 1);
        Car two = CreateCar(2, 2);
        AddLaps(two, 1, 2, 2);
        Assert.Equal(-1, three.GetDeltaGapAfterLap(two));
    }

    [Fact]
    public void DeltaGapOtherMissingPreviousLap()
    {
        Car one = CreateCar(1, 1);
        AddLaps(one, 6, 4, 1);
        Car two = CreateCar(2, 2);
        AddLaps(two, 6, 4, 2);
        two.Laps[SessionNum].Remove(8);
        Assert.Null(one.GetDeltaGapAfterLap(two));
    }

    [Fact]
    public void NotInWorldFrameLeavesCarUnchanged()
    {
        Car car = CreateCar(1, 1);
        var gone = new Car(1, 1, SessionNum, sessionTime: 1, TrackSurface.NotInWorld, lapDist: 1, eventLapsCompleted: 1);
        car.UpdateCar(gone);
        Assert.Equal(0, car.LapDist);
        Assert.Equal(0, car.EventLapsCompleted);
        Assert.Equal(0, car.SessionTime);
    }

    [Fact]
    public void SessionChangeIsNotALap()
    {
        // 10-20 race, tick 50713: practice ended at 56 s, the next session's clock restarted.
        var old = new Car(1, 1, sessionNum: 0, sessionTime: 56.2, TrackSurface.OnTrack, lapDist: 0.9, eventLapsCompleted: 0);
        var now = new Car(1, 1, sessionNum: 1, sessionTime: 0.1, TrackSurface.OnTrack, lapDist: 0.3, eventLapsCompleted: 1);
        Assert.False(now.DidFinishLap(old));
        old.HandleFrame(now);
        Assert.Empty(old.Laps);
    }

    [Fact]
    public void BestLapSkipsUntimedFirstLap()
    {
        Car car = CreateCar(1, 1);
        Cross(car, SessionNum, 1, null);
        Assert.Null(car.BestLap(SessionNum));
    }

    [Fact]
    public void BestLapFirstTimedLap()
    {
        Car car = CreateCar(1, 1);
        Cross(car, SessionNum, 1, null);
        Cross(car, SessionNum, 2, 90.0);
        Assert.Equal(2, car.BestLap(SessionNum)!.LapNumber);
    }

    [Theory]
    [InlineData(90.0, 89.5, 2)] // faster replaces
    [InlineData(89.5, 90.0, 1)] // slower keeps
    [InlineData(89.5, 89.5, 1)] // tie keeps the earlier lap
    public void BestLapComparesTimes(double first, double second, int expectedBestLap)
    {
        Car car = CreateCar(1, 1);
        Cross(car, SessionNum, 1, first);
        Cross(car, SessionNum, 2, second);
        Assert.Equal(expectedBestLap, car.BestLap(SessionNum)!.LapNumber);
    }

    [Fact]
    public void BestLapPerSession()
    {
        Car car = CreateCar(1, 1);
        Cross(car, 1, 1, 85.0); // qualifying
        Cross(car, 2, 1, 90.0); // race
        Assert.Equal(90.0, car.BestLap(2)!.LapTimeS);
        Assert.Equal(85.0, car.BestLap(1)!.LapTimeS);
    }

    [Fact(Skip = "needs CarIdxBestLapTime / CarIdxBestLapNum in a fixture (20261020-112829 race end)")]
    public void BestLapMatchesOfficial()
    {
        // Expect: every car at race end -> best lap time and number match CarIdxBestLapTime / CarIdxBestLapNum
    }
}
