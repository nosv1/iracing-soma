namespace Soma.Tests;

/// <summary>The fuel math under the calls (12-28, mutation testing's holes): which laps count for his burn, the burn's median
/// lap and its error bars, and the plan's laps of fuel, tank and stops.</summary>
public class FuelMathTests
{
    /// <summary>His car crossing the line in a 26-lap race with <paramref name="fuelL"/>, the lap just done <paramref name="lapS"/>
    /// (the one before it 200 s, so the wrong lap shows); off the line (<paramref name="newLap"/> false) halfway round, under a
    /// caution or on pit road.</summary>
    private static Session Line(double fuelL, double lapS = 100, bool newLap = true, bool caution = false, bool pitRoad = false,
        SessionType type = SessionType.Race)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2, type: type);
        (session.DurationType, session.SessionLapsRemain, session.FuelLevelL) = (DurationType.Laps, 26, fuelL);
        (session.UnderCaution, session.PlayerOnPitRoad) = (caution, pitRoad);
        var me = new Car(0, 1, 2, 0, TrackSurface.OnTrack, newLap ? 0 : 0.5, 2) { Position = 1 };
        me.Laps[2] = new Dictionary<int, Lap> { [1] = new Lap(0, 2, 1, 200, 0, 0), [2] = new Lap(0, 2, 2, lapS, 200, 200) };
        if (newLap)
        {
            me.Events.Add(CarEvent.NewLap);
        }
        (session.Cars[0], session.Positions[1]) = (me, 0);
        return session;
    }

    /// <summary>A watch that has seen the line with 100 L, then each lap's litres and seconds.</summary>
    private static FuelWatch Fed(double[] used, double[] lapS, SessionType type = SessionType.Race)
    {
        var watch = new FuelWatch();
        double fuelL = 100;
        Assert.Null(watch.Update(Line(fuelL, type: type)));
        for (int i = 0; i < used.Length; i++)
        {
            fuelL -= used[i];
            FuelFact? said = watch.Update(Line(fuelL, lapS[i], type: type));
            Assert.True(type.IsRace() || said is null, "nothing is said outside a race");
        }
        return watch;
    }

    /// <summary>Practice and test drives keep his burn for the practice box call (01-02), and say nothing.</summary>
    [Theory]
    [InlineData(SessionType.Practice)]
    [InlineData(SessionType.Testing)]
    internal void PracticeKeepsTheBurn(SessionType type) =>
        Assert.Equal(1.2, Fed([2, 2], [100, 100], type).LitresPerMinute!.Value, 9);

    /// <summary>Practice burns stay in practice (his, 01-02: pooling them into stint 1 is parked): the race's first line starts its
    /// own; qualifying in between keeps nothing either.</summary>
    [Fact]
    public void ARaceStartsItsOwnBurn()
    {
        FuelWatch watch = Fed([2, 2], [100, 100], SessionType.Practice);
        _ = watch.Update(Line(90, type: SessionType.LoneQualify));
        Assert.NotNull(watch.LitresPerMinute);
        _ = watch.Update(Line(90));
        Assert.Null(watch.LitresPerMinute);
    }

    /// <summary>Litres a minute over the laps just done: 4 L in 200 s is 1.2 (the lap before them, 200 s, isn't one).</summary>
    [Fact]
    public void TheBurnTakesTheLapJustDone() =>
        Assert.Equal(1.2, Fed([2, 2], [100, 100]).LitresPerMinute!.Value, 9);

    /// <summary>Litres a lap at his median lap (12-09, tied to lap time): 2 L every lap is 2 L a lap whatever the order of the
    /// laps; an odd count takes the middle lap (100 s, not 95), an even one the two middle laps' mean (105 s, not 110).</summary>
    [Theory]
    [InlineData(new[] { 110.0, 90, 100 })]
    [InlineData(new[] { 120.0, 90, 110, 100 })]
    public void TheBurnALapIsAtHisMedianLap(double[] lapS)
    {
        ArgumentNullException.ThrowIfNull(lapS);
        Assert.Equal(2, Fed([.. lapS.Select(_ => 2.0)], lapS).LitresPerLap!.Value, 9);
    }

    /// <summary>Only his last <see cref="FuelWatch.GreenLapsKept"/> laps count: a 10 L lap six laps back is gone.</summary>
    [Fact]
    public void OnlyTheLastFiveLapsCount()
    {
        FuelWatch watch = Fed([10, 2, 2, 2, 2, 2], [100, 100, 100, 100, 100, 100]);
        Assert.Equal((2, 2), watch.BurnRange);
        Assert.Equal(1.2, watch.LitresPerMinute!.Value, 9);
    }

    /// <summary>The error bars (his, 12-20): the least and the most of his last five laps, none before five.</summary>
    [Fact]
    public void TheErrorBarsAreTheLeastAndTheMost()
    {
        Assert.Null(Fed([1.9, 2.0, 2.1, 2.2], [100, 100, 100, 100]).BurnRange);
        (double lowest, double highest) = Fed([1.9, 2.0, 2.1, 2.2, 2.0], [100, 100, 100, 100, 100]).BurnRange!.Value;
        Assert.Equal(1.9, lowest, 9);
        Assert.Equal(2.2, highest, 9);
    }

    /// <summary>Which laps count: a clean green lap that used something under 20 L in a timed lap. One odd lap after the line at
    /// 100 L, then a 2 L lap: counted, the odd one makes two laps and a burn; not counted, one lap is no burn yet. Not counted:
    /// nothing used, 20 L or more, fuel that went up, a lap of no time, a caution or pit road on the way round.</summary>
    [Theory]
    [InlineData(98, 100, "", true)]
    [InlineData(80.1, 100, "", true)] // 19.9 L
    [InlineData(100, 100, "", false)]
    [InlineData(80, 100, "", false)]
    [InlineData(105, 100, "", false)]
    [InlineData(98, 0, "", false)]
    [InlineData(98, 100, "caution", false)]
    [InlineData(98, 100, "pit road", false)]
    public void WhichLapsCount(double oddFuelL, double oddLapS, string onTheWay, bool counted)
    {
        ArgumentNullException.ThrowIfNull(onTheWay);
        var watch = new FuelWatch();
        _ = watch.Update(Line(100));
        if (onTheWay.Length > 0)
        {
            _ = watch.Update(Line(99, newLap: false, caution: onTheWay == "caution", pitRoad: onTheWay == "pit road"));
        }
        _ = watch.Update(Line(oddFuelL, oddLapS));
        _ = watch.Update(Line(oddFuelL - 2));
        Assert.Equal(counted, watch.LitresPerMinute is not null);
    }

    /// <summary>The earlier races' burn stands in only when it's a burn: 0 is none.</summary>
    [Fact]
    public void NoEarlierBurnIsNoBurn() => Assert.Null(new FuelWatch { PriorLitresPerLap = 0 }.LitresPerLap);

    /// <summary>The plan has nothing to say without a burn, a lap left, fuel that's a reading or a margin that isn't below
    /// zero; no fuel at all and the last lap are plans.</summary>
    [Theory]
    [InlineData(10, 2, 0, 5, true)]
    [InlineData(10, 2, 0, 1, true)]
    [InlineData(0, 2, 0, 5, true)]
    [InlineData(10, 0, 0, 5, false)]
    [InlineData(10, 2, 0, 0, false)]
    [InlineData(-1, 2, 0, 5, false)]
    [InlineData(10, 2, -1, 5, false)]
    public void APlanNeedsItsNumbers(double fuelL, double perLap, double marginL, int lapsLeft, bool plan) =>
        Assert.Equal(plan, FuelWatch.PlanFor(new FuelNow(fuelL, 60, perLap, marginL), lapsLeft, 0, caution: false) is not null);

    /// <summary>A full tank makes it when its stint reaches the laps left exactly (60 L at 2 L is 30 laps for 30); with the tank
    /// unknown (0), it never does.</summary>
    [Theory]
    [InlineData(60, 30, true)]
    [InlineData(60, 31, false)]
    [InlineData(0, 1, false)]
    public void AFullTankMakesIt(double tankL, int lapsLeft, bool makesIt) =>
        Assert.Equal(makesIt, FuelWatch.PlanFor(new FuelNow(0, tankL, 2), lapsLeft, 0, caution: false)!.FullTankMakesIt);

    /// <summary>One stop counts the fuel in the car from the lap's start: 10 L halfway round a 4 L lap is 12 L from the line, 3 laps,
    /// and a 40 L tank 10 more: 13 laps.</summary>
    [Theory]
    [InlineData(13, true)]
    [InlineData(14, false)]
    public void OneStopCountsFromTheLapsStart(int lapsLeft, bool makesIt) =>
        Assert.Equal(makesIt, FuelWatch.PlanFor(new FuelNow(10, 40, 4), lapsLeft, 0.5, caution: false)!.OneStopMakesIt);

    /// <summary>The live plan keeps the box's margin to the tank (2 L a lap, 26 laps left, a 53.5 L tank): 1 L on a road course
    /// leaves 26 laps in it, 1.1 laps on an oval 25.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TheTankKeepsTheBoxsMargin(bool oval, bool makesIt)
    {
        Session session = Line(30);
        session.Info = new SessionInfo(new WeekendInfo(0, 0, IsOval: oval), [], [], FuelMaxL: 53.5);
        Assert.Equal(makesIt, new FuelWatch { PriorLitresPerLap = 2 }.Now(session)!.FullTankMakesIt);
    }

    /// <summary>An empty tank is a plan (0 laps of fuel); a reading below zero is none.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, false)]
    public void NowIsAPlanFromEmpty(double fuelL, bool plan) =>
        Assert.Equal(plan, new FuelWatch { PriorLitresPerLap = 2 }.Now(Line(fuelL)) is not null);

    /// <summary>The plan other calls read is the green one, not the caution's.</summary>
    [Fact]
    public void NowIsGreen() => Assert.False(new FuelWatch { PriorLitresPerLap = 2 }.Now(Line(30))!.Caution);

    /// <summary>An empty tank at the line is still said (it's short), not taken for no reading.</summary>
    [Fact]
    public void AnEmptyTankAtTheLineIsSaid() => Assert.NotNull(new FuelWatch { PriorLitresPerLap = 2 }.Update(Line(0)));

    /// <summary>Said again every <see cref="FuelWatch.EveryLaps"/> laps when nothing changed: 2 is every other line.</summary>
    [Fact]
    public void SaidAgainEveryLapsSet()
    {
        var watch = new FuelWatch { PriorLitresPerLap = 2, EveryLaps = 2 };
        bool[] said = [.. new[] { 30.0, 28, 26, 24, 22 }.Select(fuelL => watch.Update(Line(fuelL)) is not null)];
        Assert.Equal([true, false, true, false, true], said);
    }

    /// <summary>The caution call at most once a minute (12-25): a caution 30 s after one that was said is quiet, one 60 s after
    /// is said.</summary>
    [Fact]
    public void ACautionAMinuteAfterTheLastIsSaid()
    {
        var watch = new FuelWatch { PriorLitresPerLap = 2 };
        bool CautionAt(double time)
        {
            Session green = Line(30, newLap: false);
            green.SessionTime = time - 5;
            _ = watch.Update(green);
            Session caution = Line(30, newLap: false, caution: true);
            caution.SessionTime = time;
            return watch.Update(caution) is not null;
        }
        Assert.Equal([true, false, true], new[] { 1000.0, 1030, 1060 }.Select(CautionAt));
    }
}
