namespace Soma.Tests;

/// <summary>Best laps as they happen (Chris, 12-12), races and practice. Player car 0; car 1 another driver.</summary>
public class BestLapTests
{
    /// <summary>One frame: the cars in <paramref name="laps"/> finish a lap of that time (car, seconds).</summary>
    private static Session Frame(double time, SessionType type, params (int Car, double LapS)[] laps) =>
        Frame(time, type, green: true, 5, laps);

    private static Session Frame(double time, SessionType type, bool green, params (int Car, double LapS)[] laps) =>
        Frame(time, type, green, 5, laps);

    private static Session Frame(double time, SessionType type, int lapNumber, params (int Car, double LapS)[] laps) =>
        Frame(time, type, green: true, lapNumber, laps);

    private static Session Frame(double time, SessionType type, bool green, int lapNumber, params (int Car, double LapS)[] laps)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        session.SessionTime = time;
        foreach ((int idx, double lapS) in laps)
        {
            var car = new Car(idx, idx + 3, 0, time, TrackSurface.OnTrack, 0.01, 5) { OfficialPosition = idx + 3 };
            car.Laps[0] = new Dictionary<int, Lap> { [lapNumber] = new Lap(idx, 0, lapNumber, lapS, time, time) { Green = green } };
            car.Events.Add(CarEvent.NewLap);
            session.Cars[idx] = car;
        }
        return session;
    }

    private static List<string> Said(BestLapWatch watch, params Session[] frames) =>
        frames.Select(f => watch.Update(f)?.ToSpeech()).OfType<string>().ToList();

    [Fact]
    public void TheFirstLapOnlySetsTheMark() =>
        Assert.Empty(Said(new BestLapWatch(), Frame(30, SessionType.Race, (0, 30.40))));

    /// <summary>Lap 1 never counts (his, 12-12: "allow the best lap calls after lap 1").</summary>
    [Fact]
    public void LapOneNeverCounts() =>
        Assert.Empty(Said(new BestLapWatch(), Frame(30, SessionType.Race, lapNumber: 1, (0, 30.40)), Frame(60, SessionType.Race, lapNumber: 1, (1, 30.10))));

    [Fact]
    public void HisPersonalBest() =>
        Assert.Equal(["Personal best, 30.35"], Said(new BestLapWatch(),
            Frame(30, SessionType.Race, (1, 30.10)), Frame(31, SessionType.Race, (0, 30.40)), Frame(61, SessionType.Race, (0, 30.35))));

    /// <summary>His lap beats everyone's: the session's fastest, which says it all (no personal best too).</summary>
    [Fact]
    public void HisFastestLapOfTheSession() =>
        Assert.Equal(["Fastest lap of the session, 30.05"], Said(new BestLapWatch(),
            Frame(30, SessionType.Race, (1, 30.10), (0, 30.40)), Frame(61, SessionType.Race, (0, 30.05))));

    /// <summary>Another car, P4 (car 1 here): named by position.</summary>
    [Fact]
    public void AnotherCarsFastestLap() =>
        Assert.Equal(["Fastest lap, P4, 29.98"], Said(new BestLapWatch(),
            Frame(30, SessionType.Practice, (1, 30.10)), Frame(61, SessionType.Practice, (1, 29.98))));

    [Fact]
    public void OverAMinuteIsMinutesAndSeconds() =>
        Assert.Equal("Personal best, 1:02.45", new BestLapFact(62.45, null, Mine: true, SessionBest: false).ToSpeech());

    /// <summary>His voice note in the Motegi test drive (12-28, `20261228-170539`): "No new PB call?". iRacing names a test drive
    /// "Offline Testing", which read Unknown, and the call took practice and races only.</summary>
    [Fact]
    public void HisPersonalBestInATestDrive()
    {
        SessionType testDrive = SessionTypes.Parse("Offline Testing");
        Assert.Equal(["Personal best, 30.35"], Said(new BestLapWatch(),
            Frame(30, testDrive, (1, 30.10)), Frame(31, testDrive, (0, 30.40)), Frame(61, testDrive, (0, 30.35))));
    }

    /// <summary>Alone (his, 01-02: the Motegi test drive said "Fastest lap of the session" seven times): a personal best.</summary>
    [Fact]
    public void AloneItsAPersonalBest() =>
        Assert.Equal(["Personal best, 30.35"], Said(new BestLapWatch(),
            Frame(30, SessionType.Testing, (0, 30.40)), Frame(61, SessionType.Testing, (0, 30.35))));

    [Fact]
    public void NotInQualifying() =>
        Assert.Empty(Said(new BestLapWatch(),
            Frame(30, SessionType.LoneQualify, (0, 30.40)), Frame(60, SessionType.LoneQualify, (0, 30.10))));

    /// <summary>His rule (12-12): a chunk crossing the line trades fastest laps; said once the chunk is across. Car 1
    /// crosses at 61 with car 2 0.3 s from the line (0.01 lap of 30 s): held. Car 2 crosses with 30.10, nobody near: said.</summary>
    [Fact]
    public void AChunkCrossingIsOneCall()
    {
        Session crossing = Frame(61, SessionType.Race, (1, 30.20));
        var approaching = new Car(2, 5, 0, 61, TrackSurface.OnTrack, 0.99, 4);
        approaching.Laps[0] = new Dictionary<int, Lap> { [4] = new Lap(2, 0, 4, 30.0, 31, 31) };
        crossing.Cars[2] = approaching;
        Assert.Equal(["Fastest lap, P5, 30.10"], Said(new BestLapWatch(),
            Frame(30, SessionType.Race, (1, 30.40)), crossing, Frame(61.3, SessionType.Race, (2, 30.10))));
    }

    /// <summary>12-09 goldens: iRacing's lap count for the leader went 87, 88, back to 87, and the next lap was timed from
    /// the wrong crossing (45.25 against a 52.49 best). The lap after a lap taken back isn't green.</summary>
    [Fact]
    public void ALapAfterALapTakenBackIsNotGreen()
    {
        var car = new Car(1, 1, 0, 7316.9, TrackSurface.OnTrack, 0.999, 87);
        car.HandleFrame(new Car(1, 1, 0, 7317.0, TrackSurface.OnTrack, 0.0, 88)); // the line
        car.HandleFrame(new Car(1, 1, 0, 7322.0, TrackSurface.OnTrack, 0.02, 87)); // taken back
        car.HandleFrame(new Car(1, 1, 0, 7364.3, TrackSurface.OnTrack, 0.999, 87));
        car.HandleFrame(new Car(1, 1, 0, 7364.4, TrackSurface.OnTrack, 0.0, 88)); // the line again
        Assert.False(car.Laps[0][88].Green);
    }

    /// <summary>A lap with pit road or a caution in it isn't a best (12-12 goldens: 45.25 against a 52.49 best).</summary>
    [Fact]
    public void OnlyGreenLapsCount() =>
        Assert.Empty(Said(new BestLapWatch(),
            Frame(30, SessionType.Race, (1, 52.49)), Frame(90, SessionType.Race, green: false, (1, 45.25))));
}
