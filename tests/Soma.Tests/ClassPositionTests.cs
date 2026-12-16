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
    // Other classes: awareness only (12-13, his: "a blue flag vibe ... not race relevant").

    private static SessionInfo Classes() => new(new WeekendInfo(0, 0), [],
    [
        new DriverEntry(0, "Chris", CarClassId: Gt3, CarClassName: "GT3 Class"),
        new DriverEntry(1, "GT3 driver", CarClassId: Gt3, CarClassName: "GT3 Class"),
        new DriverEntry(10, "GTP driver", CarClassId: Gtp, CarClassName: "GTP"),
        new DriverEntry(11, "LMP2 driver", CarClassId: 99, CarClassName: "LMP2"),
        new DriverEntry(12, "Unnamed", CarClassId: 98),
    ], DriverCarIdx: 0);

    [Theory]
    [InlineData(10, "a prototype")] // 12-15: "GTP" sounds like "GT3"
    [InlineData(1, "a GT3")] // "GT3 Class" without "Class"
    [InlineData(11, "an LMP2")]
    [InlineData(12, "a car from another class")]
    public void AClassIsSaidByItsName(int carIdx, string said)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.Info = Classes();
        Assert.Equal(said, session.ClassNameOf(carIdx));
    }

    /// <summary>A GTP lapping him: its class, never its place (laps in 90 s, so 0.01 lap is 0.9 s).</summary>
    [Fact]
    public void AnotherClassLappingHimIsSaidByClass()
    {
        var watch = new BlueFlagWatch();
        List<string> said = [.. new[] { (-1.0, 0.1), (0, 0.07), (1, 0.055) }.Select(s =>
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None);
            session.Info = Classes();
            session.SessionTime = s.Item1;
            session.Cars[0] = new Car(0, 3, 0, s.Item1, TrackSurface.OnTrack, 0.5, 5) { ClassId = Gt3 };
            var gtp = new Car(10, 1, 0, s.Item1, TrackSurface.OnTrack, 0.5 - s.Item2, 6) { ClassId = Gtp };
            gtp.Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(10, 0, 5, 90.0, 0, 0) };
            session.Cars[10] = gtp;
            return watch.Update(session)?.ToSpeech();
        }).OfType<string>()];
        Assert.Equal(["A prototype is lapping you, 5 seconds back"], said);
    }

    /// <summary>A car of another class ahead, closing past the 3 s mark, is said only when he's really catching it (12-15,
    /// his): its laps are slower than his 90 s. 20261215-164751, 17:23:33: a GTP that had just lapped him was held up
    /// passing the GT3 ahead, the gap fell back inside 3 s, and it was "Next car is a GTP". 0.04 lap is 3.6 s.</summary>
    [Theory]
    [InlineData(78.0, false)] // a healthy GTP
    [InlineData(95.0, true)]  // a damaged one
    [InlineData(null, false)] // no lap yet, and no class times to go by
    public void AnotherClassIsSaidOnlyWhenSlower(double? itsLapS, bool said) =>
        Assert.Equal(said ? ["Next car is a prototype"] : [], AheadSaid(itsLapS, (0, 0.05), (1, 0.04), (2, 0.03), (3, 0.02)));

    [Fact]
    public void AGtpThatJustWentByIsNotSaid() =>
        Assert.Empty(AheadSaid(78, (0, 0.01), (5, 0.03), (10, 0.041), (13, 0.034), (14, 0.031), (90, 0.05), (91, 0.03)));

    /// <summary>Pulling away from him (a GTP after it passed): nothing said.</summary>
    [Fact]
    public void AnotherClassPullingAwayIsNotSaid() =>
        Assert.Empty(AheadSaid(95, (0, 0.02), (1, 0.03), (2, 0.04), (3, 0.05)));

    /// <summary>A GTP ahead on the road, frames of (time, lap ahead of him); him car 0, a GT3, on lap 5.</summary>
    private static List<string> AheadSaid(double? itsLapS, params (double Time, double Ahead)[] steps)
    {
        var watch = new LappedAheadWatch();
        return [.. steps.Select(s =>
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None);
            session.Info = Classes();
            session.SessionTime = s.Time;
            session.State = SessionState.Racing;
            var me = new Car(0, 3, 0, s.Time, TrackSurface.OnTrack, 0.5, 5) { ClassId = Gt3 };
            me.Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(0, 0, 5, 90.0, 0, 0) };
            session.Cars[0] = me;
            session.Cars[10] = new Car(10, 1, 0, s.Time, TrackSurface.OnTrack, 0.5 + s.Ahead, 5) { ClassId = Gtp };
            if (itsLapS is { } its)
            {
                session.Cars[10].Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(10, 0, 5, its, 0, 0) };
            }
            return watch.Update(session)?.ToSpeech();
        }).OfType<string>()];
    }

    /// <summary>A yellow caused by another class's car names its class, not a place.</summary>
    [Fact]
    public void AYellowFromAnotherClassNamesTheClass()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.Info = Classes();
        session.TrackLengthM = 5000;
        session.Cars[0] = new Car(0, 3, 0, 100, TrackSurface.OnTrack, 0.50, 5) { ClassId = Gt3 };
        session.Cars[10] = new Car(10, 1, 0, 100, TrackSurface.OffTrack, 0.52, 6) { ClassId = Gtp };
        YellowCause? cause = Yellows.Find(session);
        Assert.NotNull(cause);
        Assert.Equal("Yellow. A prototype caused it", new FlagsChangedFact(SessionFlags.Yellow, cause).ToSpeech());
    }

    /// <summary>Laps left in a timed race come from the overall leader (12-13, his): the GTP leader on 60 s laps, 10 laps
    /// done, at the line; the GT3 leader on 66 s laps; him a GT3 half a lap behind it. 600 s left: the GTP leader runs
    /// 600 / 60 + 1 = 11 more laps, 660 s, in which he does 10 from half way round this one, and finishes the 11th. (Laps
    /// he's down don't come off, 12-15: he drives until the leader's done.)</summary>
    [Fact]
    public void LapsLeftComeFromTheOverallLeader()
    {
        static Car WithLaps(Car car, double lapS)
        {
            car.Laps[0] = Enumerable.Range(1, 5).ToDictionary(n => n, n => new Lap(car.Idx, 0, n, lapS, n * lapS, n * lapS) { Green = true });
            return car;
        }
        var cars = new Dictionary<int, Car>
        {
            [10] = WithLaps(CarAt(10, Gtp, 0.0, laps: 10), 60),
            [1] = WithLaps(CarAt(1, Gt3, 0.9, laps: 9), 66),
            [0] = WithLaps(CarAt(0, Gt3, 0.5, laps: 9), 66),
        };
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        Session now = SessionFlagTests.SessionWith(SessionFlags.None);
        foreach ((int idx, Car car) in Ranked(cars))
        {
            session.Cars[idx] = car;
            now.Cars[idx] = car;
        }
        session.HandleFrame(now);
        session.SessionTimeRemain = 600;
        Assert.Equal(1, session.Positions.Keys.Min()); // P1 of his class is the GT3 leader
        Assert.Equal(1, session.Positions[1]);
        Assert.Equal(11, session.EstimateLapsLeft());
    }

    /// <summary>12-15 at the Glen (20261215-164751), lap 3, 2431 s left: the GTP leader on 90.3 s laps, 3 laps done but for
    /// a few seconds, him on 103.0 s at his line. The leader ends it 27 laps on, about 2440 s; he does 24 in that. Soma
    /// said "Short 16 laps on fuel, more than one stop" from 28 laps left: the laps he'd still lose weren't counted.</summary>
    [Theory]
    [InlineData(2431, 90.3, 103.0, 0, 24)]
    [InlineData(2431, 103.0, 103.0, 0, 24)] // the same pace: the leader's laps
    [InlineData(5400, 90.3, 103.0, 0, 53)]  // 90 minutes: 60 for the leader
    [InlineData(1824, 90.3, 103.0, 6, 19)]  // the same race out of the pits, laps down: they don't shorten his race
    [InlineData(2431, 103.0, 103.0, 6, 24)]
    [InlineData(2431, 103.0, 102.9, 0, 24)] // a hair quicker than the leader: never more laps than it
    public void LapsLeftAreHisUntilTheLeaderIsDone(double clockS, double leaderLapS, double hisLapS, int down, int lapsLeft)
    {
        static Car WithLaps(Car car, double lapS)
        {
            car.Laps[0] = Enumerable.Range(1, 5).ToDictionary(n => n, n => new Lap(car.Idx, 0, n, lapS, n * lapS, n * lapS) { Green = true });
            return car;
        }
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        Session now = SessionFlagTests.SessionWith(SessionFlags.None);
        foreach ((int idx, Car car) in Ranked(new Dictionary<int, Car>
        {
            [10] = WithLaps(CarAt(10, Gtp, 0.0, laps: 2 + down), leaderLapS),
            [0] = WithLaps(CarAt(0, Gt3, 0.0, laps: 2), hisLapS),
        }))
        {
            session.Cars[idx] = car;
            now.Cars[idx] = car;
        }
        session.HandleFrame(now);
        session.SessionTimeRemain = clockS;
        Assert.Equal(lapsLeft, session.EstimateLapsLeft());
    }
}
