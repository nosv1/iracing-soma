namespace Soma.Tests;

/// <summary>Faster cars approaching (his, 12-20, after the Glen IMSA race). Him: car 0, GT3, 100 s laps, half a lap in. Prototypes
/// lap in 90 s, so each gains 10 s a lap.</summary>
public class ApproachTests
{
    private const int Gt3 = 1, Gtp = 2;

    /// <summary>A car <paramref name="BackS"/> behind him at its <paramref name="LapS"/>.</summary>
    private sealed record Behind(int Idx, double BackS, double LapS = 90, int ClassId = Gtp, int Lap = 5);

    private static Session At(double time, SessionType type, params Behind[] cars)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2, type: type);
        (session.SessionTime, session.State) = (time, SessionState.Racing);
        session.Info = new SessionInfo(new WeekendInfo(0, 0), [],
            [.. cars.Select(c => new DriverEntry(c.Idx, $"Car {c.Idx}", CarClassId: c.ClassId, CarClassName: c.ClassId == Gtp ? "GTP" : "GT3 Class"))], DriverCarIdx: 0);
        session.Cars[0] = Car(0, 100, Gt3, 0.5, 5, time);
        foreach (Behind c in cars)
        {
            session.Cars[c.Idx] = Car(c.Idx, c.LapS, c.ClassId, 0.5 - (c.BackS / c.LapS), c.Lap, time);
        }
        return session;
    }

    private static Car Car(int idx, double lapS, int classId, double lapDist, int lap, double time)
    {
        Car car = PaceWindowTests.WithLaps(idx, lapS, lapS, lapS);
        (car.ClassId, car.LapDist, car.EventLapsCompleted, car.SessionTime, car.SessionNum) = (classId, lapDist, lap, time, 2);
        return car;
    }

    private static List<string> Said(ApproachWatch watch, SessionType type, params Behind[][] frames) =>
        [.. frames.Select((cars, i) => watch.Update(At(i, type, cars))?.ToSpeech()).OfType<string>()];

    private static Behind[][] Closing(double lapS, int classId, int lap = 5) =>
        [.. new[] { 10.0, 6, 4.9, 2.9, 0.9 }.Select(back => new[] { new Behind(1, back, lapS, classId, lap) })];

    [Theory]
    [InlineData(5)] // on his lap
    [InlineData(6)] // lapping him
    public void AFasterClassIsApproachingLappingOrNot(int lap) =>
        Assert.Equal(["Prototype approaching, 5 seconds", "3 seconds", "1 second"], Said(new ApproachWatch(), SessionType.Race, Closing(90, Gtp, lap)));

    [Fact]
    public void ASlowerClassIsNot() => Assert.Empty(Said(new ApproachWatch(), SessionType.Race, Closing(110, Gtp)));

    /// <summary>In a race his own class is the lapping car call's.</summary>
    [Fact]
    public void HisClassOnlyInPractice()
    {
        Assert.Empty(Said(new ApproachWatch(), SessionType.Race, Closing(90, Gt3)));
        Assert.Equal(["Faster car approaching, 5 seconds", "3 seconds", "1 second"], Said(new ApproachWatch(), SessionType.Practice, Closing(90, Gt3)));
    }

    /// <summary>Gaining 1 s a lap it isn't here within a lap until it's 1 s back.</summary>
    [Fact]
    public void ACarBarelyFasterWaitsUntilItsClose() =>
        Assert.Equal(["Faster car approaching, 1 second"], Said(new ApproachWatch(), SessionType.Practice, Closing(99, Gt3)));

    /// <summary>Three prototypes each within 2 s of the next are one call; the fourth, 3.1 s further back, its own, once they're by.</summary>
    [Fact]
    public void AStringIsOneCall()
    {
        Behind[] String(double firstS) => [.. new[] { 0, 1.5, 3.4, 6.5 }.Select((s, i) => new Behind(i + 1, firstS + s)).Where(c => c.BackS > 0)];
        Assert.Equal(["3 prototypes approaching, 5 seconds", "3 seconds", "1 second", "Prototype approaching, 3 seconds", "1 second"],
            Said(new ApproachWatch(), SessionType.Race, [.. new[] { 10, 4.9, 2.9, 0.9, -0.5, -1.6, -2.5, -3.5, -3.6, -5.6 }.Select(String)]));
    }

    /// <summary>Counted in at 1,500 s of practice, coming again 100 s into the race: the clock started over, so the 60 s of quiet
    /// (12-25) isn't 1,460 more.</summary>
    [Fact]
    public void CountedInPracticeIsNoQuietInTheRace()
    {
        var watch = new ApproachWatch();
        _ = new[] { 10, 4.9 }.Select((back, i) => watch.Update(At(1500 + i, SessionType.Practice, new Behind(1, back)))).ToList();
        Session[] race = [.. new[] { 10, 4.9 }.Select((back, i) => At(100 + i, SessionType.Race, new Behind(1, back)))];
        Array.ForEach(race, s => s.SubSessionId++);
        race[0].Events.Add(new SessionChanged(0, 0));
        Assert.Null(watch.Update(race[0]));
        race[0].Events.Clear();
        Assert.Equal(["Prototype approaching, 5 seconds"], [.. race.Select(s => watch.Update(s)?.ToSpeech()).OfType<string>()]);
    }

    /// <summary>First seen inside the window (a start, off pit road): not counted in, as the lapping car call.</summary>
    [Fact]
    public void FirstSeenCloseIsNotCounted() =>
        Assert.Empty(Said(new ApproachWatch(), SessionType.Race, [new Behind(1, 6)], [new Behind(1, 4.9)], [new Behind(1, 2.9)]));

    [Theory]
    [InlineData(1, "3 seconds to approaching prototype")]
    [InlineData(3, "3 seconds to approaching prototypes")]
    internal void ACountAnotherCallCameInOnSaysWhat(int cars, string said) =>
        Assert.Equal(said, Handler.NamedIfInterrupted(new ApproachFact(3, First: false, 1, cars, "prototype"), last: null).ToSpeech());

    [Fact]
    public void AnUninterruptedCountIsBare()
    {
        var first = new ApproachFact(5, First: true, 1, 1, "prototype");
        Assert.Equal("3 seconds", Handler.NamedIfInterrupted(new ApproachFact(3, First: false, 1, 1, "prototype"), first).ToSpeech());
        Assert.Equal("P1 lapping you, 3 seconds back", Handler.NamedIfInterrupted(new BlueFact(1, 3, First: false, 2), first).ToSpeech());
        Assert.Equal("Hot lap behind, 3 seconds", Handler.NamedIfInterrupted(new HotLapFact(3, First: false, 2), null).ToSpeech());
    }

    /// <summary>iRacing's "Blue flag" isn't said (his, 12-28: "we're already tracking blue flags"; the lapping count says who and
    /// how far).</summary>
    [Fact]
    public void TheBlueFlagIsNotSaid() => Assert.False(Handler.IsSpokenIn(SessionType.Race, SessionFlags.Blue));
}

/// <summary>Motegi 01-01 (`20270101-145834`, his: "no faster cars approaching came through. Very disappointed"): two prototypes
/// came out of the pits just behind him, car 4 at 2.2 s (447 s) and car 3 at 0.5 s (556 s), sat there and passed at 568 s and
/// 604 s with no call: the count took only cars first seen outside its window, a rule meant for restarts. Each is called now
/// before it gets by.</summary>
public class ApproachOutOfThePitsTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    [Trait("Category", "Golden")]
    public void PrototypesOutOfThePitsBehindHimAreCalled()
    {
        if (!Recordings.Full().TryGetValue("20270101-145834", out string? dir))
        {
            output.WriteLine("full recording not on this machine, not checked");
            return;
        }
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        var firstCall = new Dictionary<int, double>();
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
            if (player.NewApproach is { First: true } call)
            {
                firstCall.TryAdd(call.CarIdx, session.SessionTime);
                output.WriteLine($"{session.SessionTime:0.0} {call.ToSpeech()} (car {call.CarIdx})");
            }
        }

        Assert.InRange(firstCall.GetValueOrDefault(4, double.MaxValue), 447, 568);
        Assert.InRange(firstCall.GetValueOrDefault(3, double.MaxValue), 556, 604);
    }
}
