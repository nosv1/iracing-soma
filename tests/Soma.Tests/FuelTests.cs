namespace Soma.Tests;

/// <summary>Fuel to the end (Chris, 12-09). Checked on his races: Daytona said 11-12 spare, 12.5 at
/// the flag; Spa 3 (3.3); Oschersleben 5 (6.0). Short and caution wording below; no recording has them.</summary>
public class FuelTests
{
    [Theory]
    [InlineData(23.4, 20, true, false, "Fuel to the end, 3 laps spare")]
    [InlineData(20.4, 20, true, false, "Fuel to the end, just")]
    [InlineData(17.2, 20, true, false, "Short 3 laps on fuel, one stop does it")]
    [InlineData(5.0, 60, false, false, "Short 55 laps on fuel, more than one stop")]
    [InlineData(17.2, 20, true, true, "Caution. Short 3 laps on fuel, a fill now gets you to the end")]
    [InlineData(5.0, 60, false, true, "Caution. Short 55 laps on fuel, a fill won't reach the end")]
    [InlineData(21.5, 20, true, true, "Caution. Fuel to the end, 1 lap spare")]
    public void Said(double lapsOfFuel, int lapsLeft, bool fullTank, bool caution, string said) =>
        Assert.Equal(said, new FuelFact(lapsOfFuel, lapsLeft, fullTank, caution).ToSpeech());

    [Theory]
    [InlineData(true, 18.4, "Pace car is rolling, 18 seconds ahead")]
    [InlineData(true, -9.6, "Pace car is rolling, 10 seconds behind you")]
    [InlineData(false, null, "Pace car in the pits")]
    public void PaceCarSaysHowFar(bool rolling, double? awayS, string said) =>
        Assert.Equal(said, new PaceCarFact(rolling, awayS).ToSpeech());

    /// <summary>Pace car a quarter lap ahead of him on 52 s laps (Pocono): 13 s ahead; three
    /// quarters ahead is a quarter behind.</summary>
    [Theory]
    [InlineData(0.30, 0.55, 13.0)]
    [InlineData(0.30, 0.05, -13.0)]
    [InlineData(0.90, 0.15, 13.0)]
    public void PaceCarAwayAtHisPace(double myDist, double paceDist, double awayS)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.Info = new SessionInfo(new WeekendInfo(0, 0), [], [], 0, EstLapTimeS: 52);
        session.Cars[0] = new Car(0, 5, 0, 0, TrackSurface.OnTrack, myDist, 3);
        session.PaceCarLapDist = paceDist;
        Assert.Equal(awayS, Handler.PaceCarAwayS(session)!.Value, 3);
    }

    /// <summary>The reserve (Chris, 12-11: 1.1 laps) comes off the fuel in the car and off a full tank. 2 L a lap:
    /// 30 L is 15 laps, 13.9 usable; a 60 L tank is 30 laps, 28.9 usable.</summary>
    [Theory]
    [InlineData(30, 13, 13.9, true)]
    [InlineData(30, 14, 13.9, true)]  // 14 laps left: short by 0.1 with the reserve, though 15 laps are in the tank
    [InlineData(30, 29, 13.9, false)] // a full tank no longer reaches 29 laps
    public void ReserveComesOff(double fuelL, int lapsLeft, double usableLaps, bool fullTankMakesIt)
    {
        FuelFact plan = FuelWatch.PlanFor(fuelL, tankL: 60, litresPerLap: 2, lapsLeft, reserveLaps: 1.1, caution: false)!;
        Assert.Equal(usableLaps, plan.LapsOfFuel, 9);
        Assert.Equal(lapsLeft, plan.LapsLeft);
        Assert.Equal(fullTankMakesIt, plan.FullTankMakesIt);
    }

    /// <summary>12-12 Charlotte (20261212-170158): a caution 17 s after the green, and another a lap after the restart, so
    /// no 2 clean green laps and no call. His burn from earlier races here (races.db) starts it (his, 12-12). 40 L at
    /// 0.9 L a lap is 44.4 laps, 43.3 with the 1.1 reserve: 5 spare over 38 laps left.</summary>
    [Fact]
    public void ACautionOnLapOneUsesHisBurnFromEarlierRaces()
    {
        static Session CautionOnLapOne()
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None);
            session.DurationType = DurationType.Laps;
            session.SessionLapsRemain = 38;
            session.FuelLevelL = 40;
            session.UnderCaution = true;
            session.Cars[0] = new Car(0, 2, 0, 232, TrackSurface.OnTrack, 0.3, 1);
            return session;
        }
        Assert.Null(new FuelWatch().Update(CautionOnLapOne())); // as on 12-12: silent
        Assert.Equal("Caution. Fuel to the end, 5 laps spare",
            new FuelWatch { PriorLitresPerLap = 0.9 }.Update(CautionOnLapOne())?.ToSpeech());
    }

    /// <summary>His, 12-14: leaving the pit box, where the fuel stands (the fill done): once, as he pulls away.</summary>
    [Fact]
    public void LeavingTheBoxSaysTheFuel()
    {
        static Session At(bool inStall, double fuelL)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None);
            session.DurationType = DurationType.Laps;
            session.SessionLapsRemain = 20;
            session.FuelLevelL = fuelL;
            session.InPitStall = inStall;
            session.Cars[0] = new Car(0, 2, 0, 232, TrackSurface.InPitStall, 0.3, 1);
            return session;
        }
        var watch = new FuelWatch { PriorLitresPerLap = 2 };
        Assert.Null(watch.Update(At(inStall: true, fuelL: 30)));
        Assert.Null(watch.Update(At(inStall: true, fuelL: 46))); // filling
        Assert.Equal("Fuel to the end, 1 lap spare", watch.Update(At(inStall: false, fuelL: 46))?.ToSpeech());
        Assert.Null(watch.Update(At(inStall: false, fuelL: 46)));
    }

    /// <summary>One stop is the laps in the car and then a full tank, not a full tank alone (12-15, the Glen: 45.9 L at
    /// 3.39 L a lap, a 53 L tank: 12 whole laps, then 14.5). Under caution it's still a fill now.</summary>
    [Theory]
    [InlineData(24, false, "Short 12 laps on fuel, one stop does it")]
    [InlineData(26, false, "Short 14 laps on fuel, one stop does it")]
    [InlineData(27, false, "Short 15 laps on fuel, more than one stop")]
    [InlineData(24, true, "Caution. Short 12 laps on fuel, a fill won't reach the end")]
    public void OneStopCountsTheFuelInTheCar(int lapsLeft, bool caution, string said) =>
        Assert.Equal(said, FuelWatch.PlanFor(45.89, 53, 3.394, lapsLeft, 1.1, caution)!.ToSpeech());

    [Fact]
    public void ShortByTheReserveIsSaidShort() =>
        Assert.Equal("Short 1 lap on fuel, one stop does it", FuelWatch.PlanFor(30, 60, 2, 14, 1.1, false)!.ToSpeech());

    /// <summary>Laps left is the leader's (12-11, his): a timed race uses the leader-based estimate, less the laps
    /// he's down, not the clock plus one of his laps.</summary>
    [Fact]
    public void TimedRaceUsesTheLeadersLapsLeft()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        session.SessionTimeRemain = 600; // 10 min, leader on 60 s laps at the line: 10 + 1 = 11 laps
        Car leader = PaceWindowTests.WithLaps(1, 60, 60, 60, 60, 60);
        leader.Position = 1;
        Car me = PaceWindowTests.WithLaps(0, 62, 62, 62, 62, 62);
        session.Cars[1] = leader;
        session.Cars[0] = me;
        session.Positions[1] = 1;
        Assert.Equal(11, session.LapsRemaining);
        Assert.Equal(11, FuelWatch.PlanFor(40, 60, 2, session.LapsRemaining!.Value, 1.1, false)!.LapsLeft);
    }

    /// <summary>The pit call under caution (Chris, 12-09), as replayed on Pocono.</summary>
    [Fact]
    public void PitCallSaysFuelAndTyres()
    {
        Assert.Equal("Box. Fill it, another stop to come, keep the tyres, 5 of 26 green laps",
            new StrategyFact(new FuelFact(12, 70, false, true), new TyreStintFact(2, 5, 26.2), 2.9).ToSpeech());
        Assert.Equal("Box. 9 litres finishes it, 4 tyres", // (12 - 8.4) x 2.4 = 8.64, rounded up; the reserve is already off 8.4
            new StrategyFact(new FuelFact(8.4, 12, true, true), new TyreStintFact(1, 20, 16.4), 2.4).ToSpeech());
        Assert.Equal("Stay out. Fuel to the end, 2 laps spare, no tyres left",
            new StrategyFact(new FuelFact(10.5, 8, true, true), new TyreStintFact(0, 3, 8), 2.4).ToSpeech());
        Assert.Equal("Stay out. Fuel to the end, 2 laps spare, tyres 9 of 12",
            new StrategyFact(new FuelFact(10.5, 8, true, true), new TyreStintFact(1, 9, 12.4), 2.4).ToSpeech());
    }
}

/// <summary>His rule (12-13): "we cannot use oval caution code for road courses". The caution strategy call is ovals only.</summary>
public class CautionStrategyTrackTests
{
    private static StrategyFact? AtCaution(bool oval)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.DurationType = DurationType.Laps;
        session.SessionLapsRemain = 38;
        session.FuelLevelL = 40;
        session.UnderCaution = true;
        session.Info = new SessionInfo(new WeekendInfo(1, 2, TrackId: 9, IsOval: oval), [], [], 0);
        session.Cars[0] = new Car(0, 2, 0, 232, TrackSurface.OnTrack, 0.3, 1);
        var player = new Player(new PlayerConstants([]));
        player.Fuel.PriorLitresPerLap = 0.9;
        player.HandleFrame(session);
        return player.NewStrategy;
    }

    [Fact]
    public void AnOvalGetsIt() => Assert.Equal("Stay out. Fuel to the end, 5 laps spare", AtCaution(oval: true)?.ToSpeech());

    [Fact]
    public void ARoadCourseDoesnt() => Assert.Null(AtCaution(oval: false));
}
