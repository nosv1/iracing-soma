namespace Soma.Tests;

/// <summary>
/// Multiclass (his, 12-13: "always position in class"): every place Soma says is the place within his car class.
/// BWRL at Watkins Glen runs GTP and GT3; he drives a GT3. No multiclass recording exists yet, so these cars are
/// made up: class 4029 stands for GTP, 4074 for GT3 (any two ids do). The player is car 0, a GT3.
/// </summary>
public class ClassPositionTests
{
    private const int Gtp = 4029, Gt3 = 4074;

    /// <summary>A car on lap 5 at <paramref name="lapDist"/>, of <paramref name="classId"/>.</summary>
    private static Car CarAt(int idx, int classId, double lapDist, int laps = 5) =>
        new(idx, position: 0, sessionNum: 0, sessionTime: 100, TrackSurface.OnTrack, lapDist, laps) { ClassId = classId };

    /// <summary>On track, overall: GTP 10, GTP 11, GT3 2, GT3 0 (him), GTP 12, GT3 1.</summary>
    private static Dictionary<int, Car> MixedField() => new()
    {
        [10] = CarAt(10, Gtp, 0.90),
        [11] = CarAt(11, Gtp, 0.80),
        [2] = CarAt(2, Gt3, 0.70),
        [0] = CarAt(0, Gt3, 0.60),
        [12] = CarAt(12, Gtp, 0.50),
        [1] = CarAt(1, Gt3, 0.40),
    };

    private static Dictionary<int, Car> Ranked(Dictionary<int, Car> cars)
    {
        Session.RankOnTrack(cars);
        Session.RankInClass(cars);
        return cars;
    }

    [Fact]
    public void EachClassIsRankedAmongItself()
    {
        Dictionary<int, Car> cars = Ranked(MixedField());
        Assert.Equal([1, 2, 3], new[] { cars[2].Position, cars[0].Position, cars[1].Position }); // GT3s
        Assert.Equal([1, 2, 3], new[] { cars[10].Position, cars[11].Position, cars[12].Position }); // GTPs
    }

    /// <summary>One class: nothing changes, gaps in iRacing's numbering included (every golden transcript holds).</summary>
    [Fact]
    public void OneClassIsLeftAsItWas()
    {
        var cars = new Dictionary<int, Car>
        {
            [0] = new(0, position: 1, 0, 100, TrackSurface.OnTrack, 0.5, 5) { ClassId = Gt3 },
            [1] = new(1, position: 2, 0, 100, TrackSurface.OnTrack, 0.4, 5) { ClassId = Gt3 },
            [2] = new(2, position: 4, 0, 100, TrackSurface.OnTrack, 0.3, 5) { ClassId = Gt3 },
        };
        Session.RankInClass(cars);
        Assert.Equal([1, 2, 4], new[] { cars[0].Position, cars[1].Position, cars[2].Position });
    }

    /// <summary>The pace car has a class of its own in iRacing's list; it doesn't make a session multiclass.</summary>
    [Fact]
    public void ThePaceCarIsNotAClass()
    {
        var cars = new Dictionary<int, Car>
        {
            [0] = new(0, position: 1, 0, 100, TrackSurface.OnTrack, 0.5, 5) { ClassId = Gt3 },
            [1] = new(1, position: 3, 0, 100, TrackSurface.OnTrack, 0.4, 5) { ClassId = Gt3 },
            [64] = new(64, position: 2, 0, 100, TrackSurface.OnTrack, 0.6, 5) { ClassId = Car.NoClass },
        };
        Session.RankInClass(cars);
        Assert.Equal([1, 3], new[] { cars[0].Position, cars[1].Position });
    }

    [Fact]
    public void AnUnplacedCarStaysUnplaced()
    {
        var cars = new Dictionary<int, Car>
        {
            [0] = new(0, position: 2, 0, 100, TrackSurface.OnTrack, 0.5, 5) { ClassId = Gt3 },
            [1] = new(1, position: 0, 0, 100, TrackSurface.OnTrack, 0.4, 5) { ClassId = Gt3 },
            [10] = new(10, position: 1, 0, 100, TrackSurface.OnTrack, 0.6, 5) { ClassId = Gtp },
        };
        Session.RankInClass(cars);
        Assert.Equal([1, 0, 1], new[] { cars[0].Position, cars[1].Position, cars[10].Position });
    }

    /// <summary>The positions map is his class: P1 is the GT3 leader, the car ahead of him is a GT3.</summary>
    [Fact]
    public void PositionsAreHisClass()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        Session now = SessionFlagTests.SessionWith(SessionFlags.None);
        foreach ((int idx, Car car) in Ranked(MixedField()))
        {
            now.Cars[idx] = car;
        }
        session.HandleFrame(now);
        Assert.Equal(new Dictionary<int, int> { [1] = 2, [2] = 0, [3] = 1 }, session.Positions);
    }

    /// <summary>A GTP's lap is never "Fastest lap" for him; his class's best is, named by its class place.</summary>
    [Fact]
    public void FastestLapIsHisClasss()
    {
        var watch = new BestLapWatch();
        List<string> said = [.. new[]
        {
            LapsBy(30, (2, Gt3, 1, 100.0), (10, Gtp, 1, 90.0)),
            LapsBy(130, (10, Gtp, 1, 89.0)),
            LapsBy(131, (2, Gt3, 1, 99.5)),
        }.Select(f => watch.Update(f)?.ToSpeech()).OfType<string>()];
        Assert.Equal(["Fastest lap, P1, 1:39.50"], said);
    }

    /// <summary>One frame where each listed car (idx, class, place, lap seconds) finishes a green lap; him (car 0, GT3, P2)
    /// always on track.</summary>
    private static Session LapsBy(double time, params (int Idx, int Class, int Place, double LapS)[] laps)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionTime = time;
        session.Cars[0] = new Car(0, 2, 0, time, TrackSurface.OnTrack, 0.5, 5) { ClassId = Gt3 };
        foreach ((int idx, int cls, int place, double lapS) in laps)
        {
            var car = new Car(idx, place, 0, time, TrackSurface.OnTrack, 0.01, 5) { ClassId = cls };
            car.Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(idx, 0, 5, lapS, time, time) { Green = true } };
            car.Events.Add(CarEvent.NewLap);
            session.Cars[idx] = car;
        }
        return session;
    }
}
