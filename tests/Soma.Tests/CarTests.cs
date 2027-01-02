using Xunit.Abstractions;

namespace Soma.Tests;

public class CarTests(ITestOutputHelper output)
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

    /// <summary>The Ricard practice 12-22 (`20261222-191902`, found 01-02): a car driving in reads "approaching pits" at 0.930 as the
    /// pit road flag comes on; a car appearing in its stall (getting in or reset: from not in the world; everyone placed in their
    /// stalls at the new session: from off track) isn't a drive-in, though its last place was a step back along the lap. A car out
    /// of the world for a frame, then on pit road approaching it, is (the 12-18 race, P4 at 1753 s).</summary>
    [Theory]
    [InlineData(TrackSurface.ApproachingPits, 0.929, TrackSurface.ApproachingPits, 0.930, true)]
    [InlineData(TrackSurface.NotInWorld, 0.981, TrackSurface.ApproachingPits, 0.985, true)] // the 12-18 race: a frame's blip, then in
    [InlineData(TrackSurface.NotInWorld, 0.990, TrackSurface.InPitStall, 0.992, false)]
    [InlineData(TrackSurface.OffTrack, 0.036, TrackSurface.InPitStall, 0.040, false)]
    internal void APitEntryIsDrivenIn(TrackSurface was, double wasAt, TrackSurface now, double at, bool entered)
    {
        var car = new Car(1, 1, SessionNum, 0, was, wasAt, 3);
        car.HandleFrame(new Car(1, 1, SessionNum, 0.1, now, at, 3) { OnPitRoad = true });
        Assert.Equal(entered, car.Events.Contains(CarEvent.EnteredPitRoad));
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

    /// <summary>Soma times laps from its own line crossings; iRacing's official best, as last given for each car in the race (a car that left
    /// has none at the end), is the same lap within 0.005 s. Car 3 is known: it flickers across the line on
    /// its lap 8, its best, which stays untimed (parked, <see cref="LapsTests"/>).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void BestLapMatchesOfficial()
    {
        if (!Recordings.Full().TryGetValue("20261020-112829", out string? dir))
        {
            output.WriteLine("20261020-112829 not on this machine, not checked");
            return;
        }
        var official = new SortedDictionary<int, (double TimeS, int Lap)>();
        foreach (RawFrame frame in new RecordingLoader(dir).RawFrames().Where(f => f.Root.GetProperty("SessionNum").GetInt32() == 2))
        {
            System.Text.Json.JsonElement times = frame.Root.GetProperty("CarIdxBestLapTime"), laps = frame.Root.GetProperty("CarIdxBestLapNum");
            for (int i = 0; i < times.GetArrayLength(); i++)
            {
                if (times[i].GetDouble() is > 0 and var t)
                {
                    official[i] = (t, laps[i].GetInt32());
                }
            }
        }
        Session session = new RecordingLoader(dir).Frames().Aggregate((Session?)null, (s, f) => Handler.OnFrame(s, f, null).Session)!;
        List<string> off = [];
        foreach ((int idx, (double timeS, int lap)) in official)
        {
            Lap? mine = session.Cars.GetValueOrDefault(idx)?.BestLap(2);
            output.WriteLine($"car {idx}: iRacing lap {lap} {timeS:F3}, Soma lap {mine?.LapNumber} {mine?.LapTimeS:F3}");
            if (mine?.LapNumber != lap || !(Math.Abs(mine.LapTimeS!.Value - timeS) < 0.005))
            {
                off.Add($"car {idx}");
            }
        }
        Assert.NotEmpty(official);
        Assert.Equal(["car 3"], off);
    }
}
