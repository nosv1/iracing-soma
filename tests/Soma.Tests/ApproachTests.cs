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

    /// <summary>"Blue flag" in a race of two classes: only with a car of his class, a lap up, close behind.</summary>
    [Theory]
    [InlineData(Gtp, 6, 2, false)]
    [InlineData(Gt3, 6, 2, true)]
    [InlineData(Gt3, 5, 2, false)] // his class, racing him
    [InlineData(Gt3, 6, 8, false)] // a lap up, but not who it's for
    public void BlueFlagIsForHisClass(int classId, int lap, double backS, bool said) =>
        Assert.Equal(said, BlueFlagWatch.IsOwnClassFlag(At(0, SessionType.Race, new Behind(1, backS, 95, classId, lap), new Behind(2, 4, 90, Gtp, 6))));
}
