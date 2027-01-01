namespace Soma.Tests;

/// <summary>Fuel to the end (Chris, 12-09). Checked on his races: Daytona said 11-12 spare, 12.5 at
/// the flag; Spa 3 (3.3); Oschersleben 5 (6.0). Short and caution wording below; no recording has them.</summary>
public class FuelTests
{
    /// <summary>Full, then even's spare on the grid (12-27): no lap of this race yet, so the earlier races' burn and lap,
    /// the Glen's 3.39 L at 1:42.6: 10 minutes is 19.82 L. Neither known: none.</summary>
    [Fact]
    public void SpareMinutesInLitresBeforeAnyLap()
    {
        Assert.Equal(19.82, new FuelWatch { PriorLitresPerLap = 3.39, PriorLapS = 102.6 }.LitresFor(10), 2);
        Assert.Equal(0, new FuelWatch { PriorLitresPerLap = 3.39 }.LitresFor(10));
        Assert.Equal(0, new FuelWatch { PriorLitresPerLap = 3.39, PriorLapS = 102.6 }.LitresFor(0));
    }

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

    /// <summary>No reserve off (his, 12-18: "we're short when that number is below the number we need"). 2 L a lap: 30 L
    /// is 15 laps, a 60 L tank 30; 0.4 into the lap, the fuel counts from its start, as the laps left do.</summary>
    [Theory]
    [InlineData(30, 0, 14, 15, true)]
    [InlineData(30, 0.4, 15, 15.4, true)]
    [InlineData(30, 0, 31, 15, false)] // a full tank doesn't reach 31 laps
    public void NoReserveComesOff(double fuelL, double lapDist, int lapsLeft, double lapsOfFuel, bool fullTankMakesIt)
    {
        FuelFact plan = FuelWatch.PlanFor(new FuelNow(fuelL, TankL: 60, LitresPerLap: 2), lapsLeft, lapDist, caution: false)!;
        Assert.Equal(lapsOfFuel, plan.LapsOfFuel, 9);
        Assert.Equal(lapsLeft, plan.LapsLeft);
        Assert.Equal(fullTankMakesIt, plan.FullTankMakesIt);
    }

    /// <summary>The reserve only goes into the fill (his, 12-18): 15 laps in the car, 20 left at 2 L: 5 laps and 1.1 more.</summary>
    [Fact]
    public void TheReserveIsInTheFill() =>
        Assert.Equal(12.2, FuelWatch.FillLitres(FuelWatch.PlanFor(new FuelNow(30, 60, 2), 20, 0, false)!, 2, 1.1), 9);

    /// <summary>Monza 12-18 (20261218-201254): the box call came at 1533 s, 98% through lap 12 (pit entry is before the
    /// line), 8.35 L in the car, 12 laps left counting that one, 3.65 L a lap. Counted whole, the lap asked 40 L; from where
    /// he was, 36 L: 10 laps after the stop and the 1.1 reserve, less the 4.76 L he came in with.</summary>
    [Fact]
    public void MonzaBoxFillCountsFromWhereHeIsInTheLap()
    {
        FuelFact plan = FuelWatch.PlanFor(new FuelNow(8.35, 106, 3.65), 12, 0.98, caution: false)!;
        Assert.Equal(36, Math.Ceiling(FuelWatch.FillLitres(plan, 3.65, 1.1)));
    }

    /// <summary>Monza 12-18: leaving the box with 38.59 L, 0.03 into lap 14, 10 laps left: "Short 1 lap" against the
    /// reserve; 10.6 laps for 10. With 3 to go, 9.34 L at the line for 2 laps: 2.6, no box. He took the flag with 2.05 L.</summary>
    [Theory]
    [InlineData(38.59, 0.03, 10, "Fuel to the end, just")]
    [InlineData(9.34, 0, 2, "Fuel to the end, just")]
    public void MonzaWasEnough(double fuelL, double lapDist, int lapsLeft, string said)
    {
        FuelFact plan = FuelWatch.PlanFor(new FuelNow(fuelL, 106, 3.65), lapsLeft, lapDist, caution: false)! with { CloseLaps = 0.5, LitresPerLap = 3.65 };
        Assert.Equal(said, plan.ToSpeech());
        Assert.False(BoxAheadWatch.MustBoxForFuel(fuelL / 3.65, lapsLeft - lapDist, BoxAheadWatch.BoxAfterNextLaps(lapDist, null, -1)));
    }

    /// <summary>Within half a lap of running out or not is cutting it close (his, 12-18): said in litres, and when short,
    /// what to save a lap.</summary>
    [Theory]
    [InlineData(20.3, 20, "Fuel to the end, cutting it close, 1.1 litres spare")]
    [InlineData(20.0, 20, "Fuel to the end, cutting it close, 0.1 litres spare")]
    [InlineData(19.8, 20, "Cutting it close on fuel, 0.8 litres short, save 0.1 litres a lap")]
    [InlineData(19.5, 20, "Short 1 lap on fuel, one stop does it")]
    [InlineData(20.5, 20, "Fuel to the end, just")]
    public void CloseIsSaidInLitres(double lapsOfFuel, int lapsLeft, string said) =>
        Assert.Equal(said, new FuelFact(lapsOfFuel, lapsLeft, true, false) { CloseLaps = 0.5, LitresPerLap = 3.65 }.ToSpeech());

    [Theory]
    [InlineData(20.7, 0.34, "Fuel to the end, just. If the leader's 0.3 a lap quicker, it's one more lap, and you're short")]
    [InlineData(20.3, 0.04, "Fuel to the end, cutting it close, 1.1 litres spare. If the leader's 0.1 a lap quicker, it's one more lap, and you're short")]
    public void TheLeadersExtraLapIsSaid(double lapsOfFuel, double gainS, string said) =>
        Assert.Equal(said, new FuelFact(lapsOfFuel, 20, true, false) { CloseLaps = 0.5, LitresPerLap = 3.65, ExtraLapGainS = gainS }.ToSpeech());

    /// <summary>12-12 Charlotte (20261212-170158): a caution 17 s after the green, and another a lap after the restart, so
    /// no 2 clean green laps and no call. His burn from earlier races here (races.db) starts it (his, 12-12). 40 L at
    /// 0.9 L a lap is 44.4 laps: 6 spare over 38 laps left (the reserve is only in a fill, 12-18).</summary>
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
        Assert.Equal("Caution. Fuel to the end, 6 laps spare", // 44.4 laps from 0.3 into the lap: 44.7 from its start
            new FuelWatch { PriorLitresPerLap = 0.9 }.Update(CautionOnLapOne())?.ToSpeech());
    }

    /// <summary>Two races in one event: a caution said 1,500 s into the first, another 100 s into the second. The clock
    /// started over, so the 60 s between caution calls (12-25) isn't 1,460 more.</summary>
    [Fact]
    public void ACautionInTheLastRaceIsNoQuietInTheNext()
    {
        static Session Frame(double time, bool caution)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None);
            session.SessionTime = time;
            session.DurationType = DurationType.Laps;
            session.SessionLapsRemain = 38;
            session.FuelLevelL = 40;
            session.UnderCaution = caution;
            session.Cars[0] = new Car(0, 2, 0, time, TrackSurface.OnTrack, 0.3, 1);
            return session;
        }
        var watch = new FuelWatch { PriorLitresPerLap = 0.9 };
        Assert.NotNull(watch.Update(Frame(1500, caution: true)));
        Session next = Frame(1, caution: false);
        next.Events.Add(new SessionChanged(0, 0));
        Assert.Null(watch.Update(next));
        Assert.Equal("Caution. Fuel to the end, 6 laps spare", watch.Update(Frame(100, caution: true))?.ToSpeech());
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
        Assert.Equal("Fuel to the end, 3 laps spare", watch.Update(At(inStall: false, fuelL: 46))?.ToSpeech()); // 23.3 for 20
        Assert.Null(watch.Update(At(inStall: false, fuelL: 46)));
    }

    /// <summary>His, 12-20: with a plan said, leaving the box says the stint. 2 L a lap, 1 L margin on a road course, out at
    /// 0.3 into a lap: 46.6 L from the lap's start, 1 L kept for the box, runs 22 laps, 21.7 from here; at 100 s laps, 36
    /// minutes.</summary>
    [Theory]
    [InlineData(DurationType.Timed, 46, "This stint will be 36 minutes")]
    [InlineData(DurationType.Laps, 46, "This stint will be 22 laps")]
    [InlineData(DurationType.Timed, 60, "Fueled to the end")]
    internal void LeavingTheBoxWithAPlanSaysTheStint(DurationType duration, double fuelL, string said)
    {
        Session At(bool inStall)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
            (session.DurationType, session.SessionLapsRemain, session.SessionTimeRemain) = (duration, 26, 2600);
            (session.FuelLevelL, session.InPitStall) = (fuelL, inStall);
            Car me = PaceWindowTests.WithLaps(0, 100, 100, 100, 100, 100);
            (me.LapDist, me.Position, me.TrackSurface) = (0.3, 1, TrackSurface.InPitStall);
            session.Cars[0] = me;
            session.Positions[1] = 0;
            return session;
        }
        var watch = new FuelWatch { PriorLitresPerLap = 2, PlanSaidStops = [40] };
        Assert.Null(watch.Update(At(inStall: true)));
        Assert.Equal(said, watch.Update(At(inStall: false))?.ToSpeech());
    }

    [Theory]
    [InlineData(52, 0, "52 minutes to your stop")]
    [InlineData(0, 26, "26 laps to your stop")]
    [InlineData(0, 1, "1 lap to your stop")]
    internal void MidStintSaysWhatsLeft(int minutes, int laps, string said) =>
        Assert.Equal(said, new Stint(false, minutes, laps).Say());

    /// <summary>One stop is the laps in the car and then a full tank, not a full tank alone (12-15, the Glen: 45.9 L at
    /// 3.39 L a lap, a 53 L tank: 12 whole laps, then 14.5). Under caution it's still a fill now.</summary>
    [Theory]
    [InlineData(24, false, "Short 11 laps on fuel, one stop does it")] // 13.5 laps in the car, 13 whole, then 15.6
    [InlineData(28, false, "Short 15 laps on fuel, one stop does it")]
    [InlineData(29, false, "Short 16 laps on fuel, more than one stop")]
    [InlineData(24, true, "Caution. Short 11 laps on fuel, a fill won't reach the end")]
    public void OneStopCountsTheFuelInTheCar(int lapsLeft, bool caution, string said) =>
        Assert.Equal(said, FuelWatch.PlanFor(new FuelNow(45.89, 53, 3.394), lapsLeft, 0, caution)!.ToSpeech());

    /// <summary>12-20 (golden 12-15, the Glen: "Plan: 2 stops" beside "Short 26 laps on fuel, one stop does it"): the
    /// engineer's stops are the strategist's (his: "engineer ... makes a fuel suggestion to strategist, strategist
    /// decides"). Over every race length, one stop in the plan is "one stop does it" and more is "more than one stop".</summary>
    [Fact]
    public void TheFuelCallsStopsAreThePlans()
    {
        var oval = new TyreRule(Oval: true, 53, 50, 21); // no tyres: only the fuel's stops
        for (int lapsLeft = 14; lapsLeft <= 60; lapsLeft++)
        {
            RacePlanFact plan = GridPlan.FromFuel(45.89, 53, 3.394, lapsLeft, 1.0, oval)!;
            FuelFact fuel = FuelWatch.PlanFor(new FuelNow(45.89, 53, 3.394, MarginL: 1.0), lapsLeft, 0, false)!;
            Assert.Equal(plan.StopLaps.Count <= 1, fuel.OneStopMakesIt || fuel.LapsOfFuel >= lapsLeft);
        }
    }

    /// <summary>The margin is in the stops, not the laps of fuel: 13.5 laps in the car either way; with 2.5 L kept back a
    /// tank runs 14 whole laps, not 15, so 28 laps is two stops.</summary>
    [Theory]
    [InlineData(0, "Short 15 laps on fuel, one stop does it")]
    [InlineData(2.5, "Short 15 laps on fuel, more than one stop")]
    public void TheMarginIsInTheStops(double marginL, string said) =>
        Assert.Equal(said, FuelWatch.PlanFor(new FuelNow(45.89, 53, 3.394, marginL), 28, 0, false)!.ToSpeech());

    /// <summary>His, 12-18: 14 laps left on 15 laps of fuel isn't short; the reserve used to make it "Short 1 lap".</summary>
    [Fact]
    public void ShortMeansShort() =>
        Assert.Equal("Fuel to the end, 1 lap spare", FuelWatch.PlanFor(new FuelNow(30, 60, 2), 14, 0, false)!.ToSpeech());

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
        Assert.Equal(11, FuelWatch.PlanFor(new FuelNow(40, 60, 2), session.LapsRemaining!.Value, 0, false)!.LapsLeft);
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

    /// <summary>His car at the line (just over it, <paramref name="lapsDone"/> laps done) with <paramref name="fuelL"/>: a lap race,
    /// 26 to go, his 2 L a lap from earlier races, a road course (1 L kept for the box).</summary>
    private static Session AtTheLine(double fuelL, int lapsDone = 10)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        (session.DurationType, session.SessionLapsRemain, session.FuelLevelL) = (DurationType.Laps, 26, fuelL);
        Car me = PaceWindowTests.WithLaps(0, 100, 100, 100, 100, 100);
        (me.LapDist, me.Position, me.EventLapsCompleted) = (0, 1, lapsDone);
        me.Events.Add(CarEvent.NewLap);
        session.Cars[0] = me;
        session.Positions[1] = 0;
        return session;
    }

    /// <summary>His, 12-20: the first line after the plan was said is silent when the fuel keeps to it, and says the stint when it
    /// doesn't. 46 L from the line at 2 L a lap, 1 L kept: a 22-lap stint, the box at lap 32 from lap 10. A stop already passed
    /// (lap 10) isn't the next one. 60 L is 30 laps for 26: to the end, so a plan with no stop left keeps, one with a stop doesn't.</summary>
    [Theory]
    [InlineData(46, new[] { 32 }, null)]
    [InlineData(46, new[] { 10, 32 }, null)]
    [InlineData(46, new[] { 33 }, "22 laps to your stop")]
    [InlineData(46, new[] { 31 }, "22 laps to your stop")]
    [InlineData(46, new int[0], "22 laps to your stop")]
    [InlineData(60, new int[0], null)]
    [InlineData(60, new[] { 10 }, null)]
    [InlineData(60, new[] { 20 }, "Fueled to the end")]
    public void TheFirstLineAfterThePlanIsQuietIfItKeeps(double fuelL, int[] stops, string? said) =>
        Assert.Equal(said, new FuelWatch { PriorLitresPerLap = 2, PlanSaidStops = stops }.Update(AtTheLine(fuelL))?.ToSpeech());

    /// <summary>Only the first line goes by the plan: the next, with the fuel where it was, is the usual line (said when it changes).</summary>
    [Fact]
    public void OnlyTheFirstLineGoesByThePlan()
    {
        var watch = new FuelWatch { PriorLitresPerLap = 2, PlanSaidStops = [32] };
        Assert.Null(watch.Update(AtTheLine(46)));
        Assert.Null(watch.Update(AtTheLine(44, lapsDone: 11)));
    }

    /// <summary>A timed race, the leader at the line on 60 s laps, both of them: with 655 s left it does 11 more, and 0.45 s a lap
    /// quicker would make it 12 (<see cref="HisLapsLeftTests.TheLeadersExtraLapIsWhatItMustFindALap"/>). His fuel at 2 L a lap, from the line.</summary>
    private static Session TimedAtTheLine(double fuelL, double remainS, bool inStall = false, bool newLap = true)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        (session.SessionTimeRemain, session.FuelLevelL, session.InPitStall) = (remainS, fuelL, inStall);
        Car leader = PaceWindowTests.WithLaps(1, 60, 60, 60, 60, 60);
        Car me = PaceWindowTests.WithLaps(0, 60, 60, 60, 60, 60);
        (leader.Position, me.Position) = (1, 2);
        if (newLap)
        {
            me.Events.Add(CarEvent.NewLap);
        }
        (session.Cars[1], session.Cars[0], session.Positions[1], session.Positions[2]) = (leader, me, 1, 0);
        return session;
    }

    /// <summary>The leader's one more lap is said only when the fuel covers the laps left but not one more: 22 L is exactly 11 laps
    /// (it does), 24 exactly 12 (one more is covered: nothing to say), 21.8 short already. And only on the border: 0.5 s a lap exactly
    /// is (654.5 s left: 654.5 / 11 = 59.5), 600 s (5.5 a lap) isn't.</summary>
    [Theory]
    [InlineData(22, 655, true)]
    [InlineData(24, 655, false)]
    [InlineData(21.8, 655, false)]
    [InlineData(22, 654.5, true)]
    [InlineData(22, 600, false)]
    public void TheLeadersExtraLapOnlyWhenItLeavesHimShort(double fuelL, double remainS, bool border) =>
        Assert.Equal(border, new FuelWatch { PriorLitresPerLap = 2 }.Update(TimedAtTheLine(fuelL, remainS))?.ExtraLapGainS is not null);

    /// <summary>Leaving the box with a plan: the stint keeps the box's margin, 1 L on a road course, 1.1 laps (2.2 L) on an oval.
    /// 47 L out at 0.3 into a lap: 47.6 from its start, 23 laps on a road course, 22 on an oval. 46.5 L: 47.1 from its start, 23 laps,
    /// 22.7 from here. 52 L at the line is 26 laps for 26: to the end.</summary>
    [Theory]
    [InlineData(false, 47, 0.3, "This stint will be 23 laps")]
    [InlineData(true, 47, 0.3, "This stint will be 22 laps")]
    [InlineData(false, 46.5, 0.3, "This stint will be 23 laps")]
    [InlineData(false, 52, 0, "Fueled to the end")]
    public void TheStintKeepsTheBoxsMargin(bool oval, double fuelL, double lapDist, string said)
    {
        Session At(bool inStall)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
            (session.DurationType, session.SessionLapsRemain, session.FuelLevelL, session.InPitStall) = (DurationType.Laps, 26, fuelL, inStall);
            session.Info = new SessionInfo(new WeekendInfo(0, 0, IsOval: oval), [], []);
            Car me = PaceWindowTests.WithLaps(0, 100, 100, 100, 100, 100);
            (me.LapDist, me.Position) = (lapDist, 1);
            (session.Cars[0], session.Positions[1]) = (me, 0);
            return session;
        }
        var watch = new FuelWatch { PriorLitresPerLap = 2, PlanSaidStops = [40] };
        Assert.Null(watch.Update(At(inStall: true)));
        Assert.Equal(said, watch.Update(At(inStall: false))?.ToSpeech());
    }

    /// <summary>A timed race's stint in minutes goes by his typical lap; before he has one (two laps), his best (90 s), else
    /// iRacing's estimate (120 s); the leader's 100 s laps give the laps left. 46 L at 0.3: 21.7 laps from here, 32.6 minutes at 90 s, 43.4 at 120.</summary>
    [Theory]
    [InlineData(true, "This stint will be 33 minutes")]
    [InlineData(false, "This stint will be 43 minutes")]
    public void TheStintsMinutesBeforeATypicalLap(bool best, string said)
    {
        Session At(bool inStall)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
            (session.DurationType, session.SessionTimeRemain, session.FuelLevelL, session.InPitStall) = (DurationType.Timed, 2600, 46, inStall);
            session.Info = new SessionInfo(new WeekendInfo(0, 0), [], [], EstLapTimeS: 120);
            Car leader = PaceWindowTests.WithLaps(1, 100, 100, 100, 100, 100);
            Car me = PaceWindowTests.WithLaps(0, 100, 90);
            if (best)
            {
                me.UpdateBestLap(me.Laps[2][2]);
            }
            (me.LapDist, me.Position, leader.Position) = (0.3, 2, 1);
            (session.Cars[0], session.Cars[1], session.Positions[1], session.Positions[2]) = (me, leader, 1, 0);
            return session;
        }
        var watch = new FuelWatch { PriorLitresPerLap = 2, PlanSaidStops = [40] };
        Assert.Null(watch.Update(At(inStall: true)));
        Assert.Equal(said, watch.Update(At(inStall: false))?.ToSpeech());
    }
    /// <summary>Leaving the box says where the fuel stands (22 L for 11 laps, the leader's extra lap on the border) and it counts as
    /// said: the next line, the same, is quiet.</summary>
    [Fact]
    public void TheLineAfterLeavingTheBoxIsQuietIfNothingChanged()
    {
        var watch = new FuelWatch { PriorLitresPerLap = 2 };
        Assert.Null(watch.Update(TimedAtTheLine(22, 655, inStall: true, newLap: false)));
        Assert.NotNull(watch.Update(TimedAtTheLine(22, 655, newLap: false))?.ExtraLapGainS);
        Assert.Null(watch.Update(TimedAtTheLine(22, 655)));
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
    public void AnOvalGetsIt() => Assert.Equal("Stay out. Fuel to the end, 6 laps spare", AtCaution(oval: true)?.ToSpeech());

    [Fact]
    public void ARoadCourseDoesnt() => Assert.Null(AtCaution(oval: false));
}

/// <summary>His laps for the fuel (12-18): a lap race's count is the leader's; the leader over the line on its last lap
/// and him 0.9 into the same lap, he has 2 laps from the start of his, not 1.</summary>
public class HisLapsLeftTests
{
    [Fact]
    public void ALapRaceCountsHisLapsNotTheLeaders()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2); // the laps' session
        session.DurationType = DurationType.Laps;
        session.SessionLapsRemain = 1;
        Car leader = PaceWindowTests.WithLaps(1, 60, 60, 60, 60, 60);
        leader.Position = 1;
        leader.LapDist = 0.01;
        leader.EventLapsCompleted = 19;
        Car me = PaceWindowTests.WithLaps(0, 60, 60, 60, 60, 60);
        me.LapDist = 0.9;
        me.EventLapsCompleted = 18;
        session.Cars[1] = leader;
        session.Cars[0] = me;
        session.Positions[1] = 1;
        Assert.Equal(1, session.LapsRemaining);
        Assert.Equal(2, session.HisLapsLeft);
    }

    /// <summary>The 12-20 IMSA race at the Glen, his last fuel call (8205.0 s): 1743 s left, the leader on 92.53 s laps 0.434
    /// into its lap, he 0.959 into his 68th on 104.05 s. Run straight to the flag that's 19 laps, 86 in all; he did 85, as
    /// the stop he was about to make costs over half a lap (his: "not sure why I had > 1 lap spare").</summary>
    [Theory]
    [InlineData(DurationType.Timed, 0, 19)]
    [InlineData(DurationType.Timed, 43.5, 18)]
    [InlineData(DurationType.Laps, 43.5, 19)] // a lap race: the leader's stops move the end too, so nothing is taken off
    internal void TheStopHesAboutToMakeComesOffTheLaps(DurationType duration, double stopS, int laps)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        (session.DurationType, session.SessionTimeRemain, session.SessionLapsRemain) = (duration, 1743, 20);
        Car leader = PaceWindowTests.WithLaps(1, 92.53, 92.53, 92.53, 92.53, 92.53);
        (leader.Position, leader.LapDist, leader.EventLapsCompleted) = (1, 0.434, 78);
        Car me = PaceWindowTests.WithLaps(0, 104.05, 104.05, 104.05, 104.05, 104.05);
        (me.Position, me.LapDist, me.EventLapsCompleted) = (6, 0.959, 67);
        (session.Cars[1], session.Cars[0], session.Positions[1]) = (leader, me, 1);
        Assert.Equal(19, session.HisLapsLeft);
        Assert.Equal(laps, session.HisLapsLeftAfterStop(stopS));
    }

    /// <summary>His fuel call at Road America, 12-25 (20261225-200243, 1641 s): 1020 s left, the leader on 123.0 s laps 0.17 into its 12th
    /// and a stop to make, he starts his on 123.6. 9 laps left, and he drove 9: one more needed 1:50s of the leader. Soma put 1.3 laps
    /// over them in, 35 L, and he came out half a second behind the car that undercut him with 4 L too many (his: "I just need the
    /// 0.3"). With 120 s more on the clock the lap is there at half a second a lap; a leader a lap short may skip its stop; the leader's
    /// best lap well under its typical counts too.</summary>
    [Theory]
    [InlineData(1020, 123.0, false, 0.3)]
    [InlineData(1127, 123.0, false, 1.3)] // 0.33 a lap
    [InlineData(1115, 123.0, false, 0.3)] // 1.7 a lap: over the border
    [InlineData(1115, 121.0, false, 1.3)] // and it has done a lap 2 s under
    [InlineData(1020, 123.0, true, 1.3)]
    public void TheReserveHasALapOnlyWhenOneMayCome(double remainS, double leadersBestS, bool maySkip, double reserve)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        (session.DurationType, session.SessionTimeRemain, session.LeaderStopS, session.LeaderMaySkipStop) = (DurationType.Timed, remainS, 45, maySkip);
        Car leader = PaceWindowTests.WithLaps(1, leadersBestS, 123, 123, 123, 123, 123);
        leader.UpdateBestLap(leader.Laps[2][1]);
        (leader.Position, leader.LapDist, leader.EventLapsCompleted) = (1, 0.17, 11);
        Car me = PaceWindowTests.WithLaps(0, 123.6, 123.6, 123.6, 123.6, 123.6);
        (me.Position, me.LapDist, me.EventLapsCompleted) = (8, 0, 11);
        (session.Cars[1], session.Cars[0], session.Positions[1]) = (leader, me, 1);
        Assert.Equal(reserve, new FuelWatch { BurnOverPercent = 0 }.ReserveLaps(session, 9, 45), 9);
    }

    /// <summary>An oval keeps its lap for overtime; a road race of laps has none to come.</summary>
    [Theory]
    [InlineData(true, 1.3)]
    [InlineData(false, 0.3)]
    public void ALapRaceKeepsTheLapOnAnOvalOnly(bool oval, double reserve)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.DurationType = DurationType.Laps;
        session.Info = new SessionInfo(new WeekendInfo(1, 2, TrackId: 9, IsOval: oval), [], [], 0);
        Assert.Equal(reserve, new FuelWatch().ReserveLaps(session, 1), 9);
    }

    /// <summary>The laps after the stop at 3 % over the measured burn (his, 12-25): 8 at Road America is 0.54 laps in all, 23 at Ricard 0.99, where 0.3 was
    /// 1.2 L short of the flag at 3.45 L a lap.</summary>
    [Theory]
    [InlineData(1, 0.3)]
    [InlineData(9, 0.54)]
    [InlineData(24, 0.99)]
    public void ALongStintHasMoreSpare(int lapsLeft, double reserve)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.DurationType = DurationType.Laps;
        Assert.Equal(reserve, new FuelWatch().ReserveLaps(session, lapsLeft), 9);
    }

    /// <summary>A tank of 12 laps, 11 used: 14 left is 13 short, a stop and a lap; 13 left is a stop; 2 left is a lap.</summary>
    [Theory]
    [InlineData(14, true)]
    [InlineData(13, false)]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void ALapShortMaySkipTheStop(int laps, bool may) => Assert.Equal(may, CarPitsWatch.MaySkipStop(laps, 12, 11));

    /// <summary>Timed: 600 s left, the leader at the line on 60 s laps does 11 (10 + 1); its 11th line comes at 660 s, after
    /// the clock runs out. At 600 / 11 = 54.5 s a lap it would come before: 5.5 s a lap quicker for one more. With 655 s
    /// left, 655 / 11 = 59.5 s: 0.45 a lap, on the border.</summary>
    [Theory]
    [InlineData(600, 5.454545)]
    [InlineData(655, 0.454545)]
    public void TheLeadersExtraLapIsWhatItMustFindALap(double remainS, double gainS)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        session.SessionTimeRemain = remainS;
        Car leader = PaceWindowTests.WithLaps(1, 60, 60, 60, 60, 60);
        leader.Position = 1;
        session.Cars[1] = leader;
        session.Cars[0] = PaceWindowTests.WithLaps(0, 60, 60, 60, 60, 60);
        session.Positions[1] = 1;
        Assert.Equal(gainS, session.ExtraLapGainS()!.Value, 3);
    }
}

/// <summary>Leaving the box said once (01-01, his, ARCA Chicagoland 12-30 `20261230-191349`: "exiting box said i could pit
/// early by 14 laps then never got the call that the pit window changed"). Live, the lap-8 caution stop said "This stint will
/// be 17 laps, no room to box early" as he stopped (the fuel he came in with) and "26 laps, box up to 8 laps early" 5 s later
/// as he left: iRacing's in-the-box flag dropped for a frame with the car stopped, too short for the recording's 10 a second.
/// Here that frame is put back: one line, the one after the fill.</summary>
public class LeavingTheBoxTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    [Trait("Category", "Golden")]
    public void OneStintLineThroughABlipInTheBox()
    {
        if (!Recordings.Full().TryGetValue("20261230-191349", out string? dir))
        {
            output.WriteLine("full recording not on this machine, not checked");
            return;
        }
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        bool wasInBox = false, blipped = false;
        List<string> said = [];
        foreach (Frame recorded in new RecordingLoader(dir).Frames())
        {
            Frame frame = recorded;
            if (!blipped && wasInBox && session is { IsRace: true } && recorded.InPitStall)
            {
                frame = recorded with { InPitStall = false }; // the frame after he stopped, as live saw it
                blipped = true;
            }
            wasInBox = recorded.InPitStall && session is { IsRace: true };
            FrameResult result = Handler.OnFrame(session, frame, player);
            session = result.Session;
            said.AddRange(result.EventFacts.OfType<FuelFact>().Where(f => f.Stint is { Leaving: true }).Select(f => f.ToSpeech()));
            if (blipped && said.Count > 0 && session.SessionTime > 600)
            {
                break; // past the lap-8 stop
            }
        }

        Assert.True(blipped, "no stop in the race");
        Assert.Equal(["This stint will be 26 laps, box up to 8 laps early"], said);
    }
}
