namespace Soma.Tests;

/// <summary>The race briefing's math (Chris, 12-11), on cases worked by hand.</summary>
public class BriefingTests
{
    private static BriefingInputs Inputs(double? typical = 59.0, double? best = 58.0, double perLap = 0.2, double tank = 37.836,
        double? leaders = null, double? fastest = null, double beforeGreen = 1.8, double? driveThrough = 24.0) =>
        new(typical, best, perLap, tank, leaders, fastest, 0.012, beforeGreen, driveThrough);

    /// <summary>Langley Mini Stock, 35 laps: (1.8 + 35 + 1.1) × 0.2 = 7.58 L, no stop.</summary>
    [Fact]
    public void LapRaceFuel()
    {
        RacePlan plan = Briefing.Plan(Inputs(), new RaceLength(35, null), 1.1, StopCosts.Measured)!;
        Assert.Equal(35, plan.Laps);
        Assert.Equal(7.58, plan.FuelL, 9);
        Assert.Equal(0, plan.Stops);
        Assert.Null(plan.ExtraLapAtS);
    }

    /// <summary>20 minutes at the leaders' 59.0: floor(1200 ÷ 59) + 1 = 21 laps; one more at 1200 ÷ 21 = 57.14 a lap.
    /// A leader here held 57.0: possible, fuel for 22. Held 57.5: not. Exactly on it: possible (mutation testing's holes, 01-02).</summary>
    [Theory]
    [InlineData(57.0, true, 22)]
    [InlineData(1200.0 / 21, true, 22)]
    [InlineData(57.5, false, 21)]
    public void TimedRaceExtraLap(double fastest, bool possible, int fuelLaps)
    {
        RacePlan plan = Briefing.Plan(Inputs(leaders: 59.0, fastest: fastest), new RaceLength(null, 20), 1.1, StopCosts.Measured)!;
        Assert.Equal(21, plan.Laps);
        Assert.Equal(1200.0 / 21, plan.ExtraLapAtS!.Value, 9);
        Assert.Equal(possible, plan.ExtraLapPossible);
        Assert.Equal(fuelLaps, plan.FuelLaps);
    }

    /// <summary>No field data: the leaders' lap is his typical less his usual gap (59 ÷ 1.012 = 58.30), the pace a
    /// leader holds his best less the gap (58 ÷ 1.012 = 57.31).</summary>
    [Fact]
    public void NoFieldDataUsesHisGap()
    {
        Assert.Equal(59.0 / 1.012, Briefing.LeadersLap(Inputs())!.Value, 9);
        Assert.Equal(58.0 / 1.012, Briefing.FastestLeader(Inputs())!.Value, 9);
    }

    /// <summary>Multiclass (his, 12-14): the BWRL Glen, 90 min, a GTP leading at 1:33.0. It runs floor(5400 ÷ 93) + 1 = 59
    /// laps, done at 59 × 93 = 5487 s; he, at 1:42.6, has done floor(5487 ÷ 102.6) = 53 by then and finishes the one
    /// he's on: 54 laps, and his fuel is for 54, not 59.</summary>
    [Fact]
    public void MulticlassRunsHisLapsInTheLeadersTime()
    {
        BriefingInputs inputs = Inputs(typical: 102.6, perLap: 3.394, tank: 84.8, leaders: 93, fastest: 93, beforeGreen: 0.2) with { OverallLeaderLapS = 93 };
        RacePlan plan = Briefing.Plan(inputs, new RaceLength(null, 90), 1.1, StopCosts.Measured)!;
        Assert.Equal(54, plan.Laps);
        Assert.Equal((0.2 + 54 + 1.1) * 3.394, plan.FuelL, 9);
    }

    /// <summary>His screenshot, 12-27 (the Merc, 53 L tanks, 4.119 L a lap, 2:03.95, 88 laps): (0.2 + 88 + 0.3) × 4.119 =
    /// 364.5 L is 7 tanks of litres, so 6 stops, and every strategy showed "flag 15.0 L short". A tank runs 12 whole laps to
    /// the box with the 1 L margin (49.4 L of 53): 12 + 5 × 12 + the last tank's 12.9 = 84.9 laps, short of 88.3; 7 stops.</summary>
    [Fact]
    public void StopsCountedInWholeLaps()
    {
        BriefingInputs inputs = Inputs(typical: 123.95, perLap: 4.119, tank: 53, beforeGreen: 0.2) with { MarginL = 1.0 };
        RacePlan plan = Briefing.Plan(inputs, new RaceLength(88, null), 0.3, StopCosts.Measured)!;
        Assert.Equal(7, plan.Stops);
        var stop = new StopModel(60, 2.1, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 150);
        List<StrategyLine> lines = Briefing.Compare(plan, 53, 123.95, 4.119, stop, new FuelRun(0.2, 1.0) { SpareL = 20 });
        Assert.NotEmpty(lines);
        Assert.All(lines.Where(l => l.Strategy != Strategy.OneStopFewer), l => Assert.True(l.FinishL >= 0, $"{l.Strategy}: {l.FinishL:0.0} L at the flag"));
    }

    /// <summary>The last tank at the box call's over-burn (12-29; mutation testing's holes, 01-02). The Merc's 53 L at 4.119 L, 84 laps
    /// with 0.6 laps of reserve: 349.3 L is 6 stops; a tank runs 12 whole laps, the last (53 ÷ 4.119 − 0.6) = 12.27 to the flag:
    /// 12 + 5 × 12 + 12.27 = 84.27, enough. At 3 % over, the last runs 12.27 ÷ 1.03 = 11.91: 83.91, a stop more.</summary>
    [Theory]
    [InlineData(0, 6)]
    [InlineData(0.5, 6)] // 12.27 ÷ 1.005 = 12.21: 84.21, still enough
    [InlineData(3, 7)]
    public void TheLastTankRunsAtTheOverBurn(double overPercent, int stops)
    {
        BriefingInputs inputs = Inputs(typical: 123.95, perLap: 4.119, tank: 53, beforeGreen: 0.2) with { MarginL = 1.0, OverPercent = overPercent };
        Assert.Equal(stops, Briefing.Plan(inputs, new RaceLength(84, null), 0.6, StopCosts.Measured)!.Stops);
    }

    /// <summary>The laps before the green come out of the first tank (mutation testing's holes, 01-02): the same 84 laps with 0.3
    /// of reserve. 0.2 laps before it leave 52.2 L, 12 whole laps to the box: 12 + 5 × 12 + 12.57 = 84.57, 6 stops. 0.7 laps
    /// leave 50.1 L, 11 laps: 83.57, a stop more.</summary>
    [Theory]
    [InlineData(0.2, 6)]
    [InlineData(0.7, 7)]
    public void TheLapsBeforeTheGreenComeOutOfTheFirstTank(double beforeGreen, int stops)
    {
        BriefingInputs inputs = Inputs(typical: 123.95, perLap: 4.119, tank: 53, beforeGreen: beforeGreen) with { MarginL = 1.0 };
        Assert.Equal(stops, Briefing.Plan(inputs, new RaceLength(84, null), 0.3, StopCosts.Measured)!.Stops);
    }

    /// <summary>No tank size known: the fuel, and no stops or stop time (mutation testing's holes, 01-02).</summary>
    [Fact]
    public void NoTankNoStops()
    {
        RacePlan plan = Briefing.Plan(Inputs(tank: 0), new RaceLength(35, null), 1.1, StopCosts.Measured)!;
        Assert.Equal((0, 0.0, 7.58), (plan.Stops, plan.StopS, Math.Round(plan.FuelL, 9)));
    }

    /// <summary>Three stops, a last stint no longer than the one before (12-28 rule; mutation testing's holes, 01-02: every test had
    /// two stops): 78 laps at 3.4 L, 84.8 L tank, Full, then even's 24, 18, 18, 18; the set's life 210 % of 106 L, 222.6 L. At
    /// stop 2 the set has run 142.8 L and the next stint is 61.2: 204, inside its life, so the life rule alone would wait for the
    /// last stop. To the flag is 265.2, past it, and a new set reaches: tyres at stop 2, none at the last.</summary>
    [Fact]
    public void TyresBeforeAShortLastStintWithThreeStops()
    {
        var plan = new RacePlan(78, null, false, 78, (78 + 1.1) * 3.4, 3, 0, 78);
        var stop = new StopModel(23.2, 2.6, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 210);
        StrategyLine line = Briefing.Compare(plan, 84.8, 108.0, 3.4, stop, new FuelRun(0, 1.0)).Single(l => l.Strategy == Strategy.AggressiveTwo);
        Assert.Equal([24, 18, 18, 18], line.StintLaps);
        Assert.Equal([false, true, false], line.Stops.Select(s => s.Tyres));
    }

    /// <summary>The same race on the Merc's 106 L (his second screenshot, 12-27): Full tanks arrived with 1.4 L at each full fill
    /// and lost it (106 doesn't fit on top), so the last stop's 47.3 L left it "flag 3.2 L short". What doesn't fit now goes
    /// in at the next stop: every strategy reaches the flag, and a full fill is the space, not 106.</summary>
    [Fact]
    public void AFillThatDoesntFitGoesInAtTheNextStop()
    {
        BriefingInputs inputs = Inputs(typical: 123.95, perLap: 4.12, tank: 106, beforeGreen: 0.4) with { MarginL = 1.0 };
        RacePlan plan = Briefing.Plan(inputs, new RaceLength(88, null), 0.3, StopCosts.Measured)!;
        var stop = new StopModel(60, 2.1, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 150);
        List<StrategyLine> lines = Briefing.Compare(plan, 106, 123.95, 4.12, stop, new FuelRun(0.4, 1.0) { SpareL = 20 });
        Assert.Contains(lines, l => l.Strategy == Strategy.OneStopFewer); // its burn now runs whole laps too (was 5.1 L short)
        Assert.All(lines, l => Assert.True(l.FinishL >= 0, $"{l.Strategy}: {l.FinishL:0.0} L at the flag"));
        StrategyLine full = lines.Single(l => l.Strategy == Strategy.FullTanks);
        Assert.All(full.FuelL.Skip(1), l => Assert.True(l <= 106 - 1.0 + 1e-9, $"a fill of {l:0.0} L on top of what's left"));
    }

    /// <summary>An hour at 50 s, 2 L a lap, 35 L tank: 73 laps, (0.9 + 73 + 1.1) × 2 = 150 L, 4 stops. Nothing
    /// measured for the car: pit lane only, 4 × 28 = 112 s off the clock, 70 laps. With box in 1.8, launch 2.1 and a fill
    /// of 3.4 s + L ÷ 7.8: 4 × 35.3 + 115 ÷ 7.8 = 155.9 s, 69 laps.</summary>
    [Fact]
    public void StopsComeOffTheClock()
    {
        BriefingInputs inputs = Inputs(perLap: 2, tank: 35, leaders: 50, beforeGreen: 0.9, driveThrough: 28) with { BestLapS = null };
        RacePlan plan = Briefing.Plan(inputs, new RaceLength(null, 60), 1.1, StopCosts.Measured)!;
        Assert.Equal(73, plan.Laps);
        Assert.Equal(150, plan.FuelL, 9);
        Assert.Equal(4, plan.Stops);
        Assert.Equal(4 * 28.0, plan.StopS, 6); // nothing measured for the car: pit lane only
        Assert.Equal(70, plan.LapsAfterStops); // floor(3488 ÷ 50) + 1
        RacePlan filled = Briefing.Plan(inputs, new RaceLength(null, 60), 1.1, new StopCosts(1.8, 2.1, 3.4, 7.8))!;
        Assert.Equal((4 * 35.3) + (115 / 7.8), filled.StopS, 6);
        Assert.Equal(69, filled.LapsAfterStops);
    }

    /// <summary>His example (12-10): 59.8, 60.1, 59.6, 61.4, 59.9: the middle 3 are 59.8, 59.9, 60.1. Older laps
    /// don't count; 2 laps average; 1 is itself.</summary>
    [Fact]
    public void MiddleThreeOfTheLastFive()
    {
        Assert.Equal((59.8 + 59.9 + 60.1) / 3, Briefing.MiddleOfLast([70, 59.8, 60.1, 59.6, 61.4, 59.9])!.Value, 9);
        Assert.Equal(60.5, Briefing.MiddleOfLast([60, 61])!.Value, 9);
        Assert.Equal(60, Briefing.MiddleOfLast([60])!.Value, 9);
        Assert.Null(Briefing.MiddleOfLast([]));
        Assert.Equal(2.5, Briefing.Median([4, 1, 3, 2])!.Value, 9);
    }

    /// <summary>His sheet's count (12-14): the out lap is inside the session. Lone qualifying, 2 laps: the out lap and
    /// 2, 3 × 0.189 L, no reserve. The Glen tomorrow, 10 minutes at 1:42.6: 600 ÷ 102.6 = 5.85, so 6 laps start before
    /// the flag (league: a lap under way may finish) and 5 finish (official: the flag ends it).</summary>
    [Fact]
    public void QualifyingLapsAreHisSheets()
    {
        QualiPlan lone = Briefing.QualiFuel(new QualiAsk(new RaceLength(2, null)), 0.189, 17.6)!;
        Assert.Equal(3, lone.Possible);
        Assert.Equal(3, lone.Laps);
        Assert.Equal(3 * 0.189, lone.FuelL, 9);
        var glen = new RaceLength(null, 10);
        Assert.Equal(6, Briefing.QualiFuel(new QualiAsk(glen, LastLapFinishes: true), 3.394, 102.6)!.Possible);
        Assert.Equal(5, Briefing.QualiFuel(new QualiAsk(glen, LastLapFinishes: false), 3.394, 102.6)!.Possible);
        Assert.Null(Briefing.QualiFuel(new QualiAsk(glen), 3.394, null));
    }

    /// <summary>His window ends before the session does (12-14, split qualifying): the time he has is the session less
    /// the end. 15 minutes ending at 5:00 is 10 minutes at 1:42.6: 6 laps (league), not 9.</summary>
    [Fact]
    public void AnEarlyEndShortensTheWindow()
    {
        var ask = new QualiAsk(new RaceLength(null, 15), LastLapFinishes: true, WindowEndS: 300);
        Assert.Equal(6, Briefing.QualiFuel(ask, 3.394, 102.6)!.Possible);
        Assert.Null(Briefing.QualiFuel(ask with { WindowEndS = 900 }, 3.394, 102.6)); // ends at the start: no time
    }

    /// <summary>His up/down (12-14): the laps he'll run, at most the laps possible; fuel is those laps.</summary>
    [Theory]
    [InlineData(4, 4)]
    [InlineData(9, 6)]
    [InlineData(null, 6)]
    public void QualifyingRunsTheLapsHePicks(int? run, int laps)
    {
        QualiPlan p = Briefing.QualiFuel(new QualiAsk(new RaceLength(null, 10), Run: run), 3.394, 102.6)!;
        Assert.Equal(6, p.Possible);
        Assert.Equal(laps, p.Laps);
        Assert.Equal(laps * 3.394, p.FuelL, 9);
    }

    /// <summary>His clean Pocono ARCA stops (12-11): 4.8 L in 4.0 s ... 18.1 L in 5.7 s, plus the 16.5 L stop where he
    /// missed the box and backed up (7.5 s). The fit stays near 3.4 s + L ÷ 7.8; one stop, or one amount, fits nothing.</summary>
    [Fact]
    public void FillRateFromStops()
    {
        FillRate fit = Briefing.FitFill([(4.8, 4.0), (6.1, 4.4), (6.4, 4.2), (10.7, 4.8), (18.1, 5.7), (16.5, 7.5)])!;
        Assert.InRange(fit.LitresPerS, 6.5, 9.5);
        Assert.InRange(fit.FixedS, 3.0, 3.8);
        Assert.Equal(6, fit.Stops);
        Assert.Null(Briefing.FitFill([(10, 5)]));
        Assert.Null(Briefing.FitFill([(10, 5), (10, 6)]));
    }

    [Fact]
    public void NothingWithoutABurnOrALength()
    {
        Assert.Null(Briefing.Plan(Inputs() with { LitresPerLap = null }, new RaceLength(35, null), 1.1, StopCosts.Measured));
        Assert.Null(Briefing.Plan(Inputs(), new RaceLength(null, null), 1.1, StopCosts.Measured));
        Assert.Null(Briefing.Plan(Inputs(typical: null, leaders: null), new RaceLength(null, 20), 1.1, StopCosts.Measured));
    }
}

/// <summary>One stop fewer (his, 12-13), the Glen in the Merc: 188 L for 54 laps at 3.4 L and 1:42.6, two stops on an
/// 84.8 L tank; a stop 32.7 s without its fill, 2.6 L/s.</summary>
public class OneStopFewerTests
{
    private static readonly RacePlan Glen = new(54, null, false, 54, 188.0, 2, 0, 54);

    [Fact]
    public void TheGlen()
    {
        SaveTarget t = Briefing.OneStopFewer(Glen, 84.8, 3.4, 102.6, 32.7, 2.6)!;
        // The litres say 3.4 × 169.6 ÷ 188 = 3.067 L a lap; but a tank then runs 27 whole laps to the box (27.6 L of laps), and
        // 27 + the last tank's 27.6 = 54.6 laps, short of the 55.3 the plan's litres hold (54 and the reserve). Whole laps
        // (12-27, his): 26 steps of 0.05 % down, 3.027 L, a tank 28 whole laps; 28 + 28.0 = 56.0.
        Assert.Equal(3.4 * 169.6 / 188 * (1 - (26 * 0.0005)), t.LitresPerLap, 6); // 3.027
        Assert.Equal(32.7 + (18.4 / 2.6), t.GainS, 6); // 39.8 s
        Assert.Equal(102.6 + (t.GainS / 54), t.LapS, 6); // 1:43.34
        Assert.Equal(1.76, t.LitresPerMin, 2);
        Assert.Equal(0.116, t.Cut, 3); // 1.99 to 1.76 L/min (was 1.78, 10.4 %, before whole laps)
    }

    /// <summary>A formation lap before the green (mutation testing's holes, 01-02): 1 lap and the box call's 1 L margin. The plan's
    /// litres hold 55.29 laps, 54.29 of them after the green. The first tank runs what's left after that lap to the box with 1 L,
    /// the last tank whole: 46 steps down, 2.997 L a lap, 26 whole laps and 28.30, 54.30.</summary>
    [Fact]
    public void AFormationLapComesOutOfTheFirstTank()
    {
        SaveTarget t = Briefing.OneStopFewer(Glen, 84.8, 3.4, 102.6, 32.7, 2.6, new FuelRun(1.0, 1.0))!;
        Assert.Equal(3.4 * 169.6 / 188 * (1 - (46 * 0.0005)), t.LitresPerLap, 6);
    }

    /// <summary>Three stops to two (mutation testing's holes, 01-02): 260 L on the same tank, 0.27 laps before the green, 1 L margin.
    /// 3.327 L a lap from the litres; 55 steps down, 3.235: 25 whole laps, 25 more on the middle tank, the last 26.21, 76.21 against
    /// the 76.20 the litres hold after the green.</summary>
    [Fact]
    public void EveryMiddleTankRunsWholeLaps()
    {
        var plan = new RacePlan(75, null, false, 75, 260.0, 3, 0, 75);
        SaveTarget t = Briefing.OneStopFewer(plan, 84.8, 3.4, 102.6, 32.7, 2.6, new FuelRun(0.27, 1.0))!;
        Assert.Equal(3.4 * 254.4 / 260 * (1 - (55 * 0.0005)), t.LitresPerLap, 6);
    }

    [Fact]
    public void NoStopIsNothingToDrop() =>
        Assert.Null(Briefing.OneStopFewer(Glen with { Stops = 0 }, 84.8, 3.4, 102.6, 32.7, 2.6));
}

/// <summary>His strategies (12-13), the Glen: 188 L, two stops, an 84.8 L tank.</summary>
public class StintPlanTests
{
    private static readonly RacePlan Glen = new(54, null, false, 54, 188.0, 2, 0, 54);

    [Fact]
    public void FullTanksAndASplash()
    {
        StintPlan p = Briefing.Stints(Glen, 84.8, Strategy.FullTanks)!;
        Assert.Equal(84.8, p.StartL, 6);
        Assert.Equal(2, p.AddsL.Count);
        Assert.Equal(84.8, p.AddsL[0], 6);
        Assert.Equal(18.4, p.AddsL[1], 6); // the splash
    }

    [Fact]
    public void AggressiveIsEqualStints()
    {
        StintPlan p = Briefing.Stints(Glen, 84.8, Strategy.Aggressive)!;
        Assert.Equal(188.0 / 3, p.StartL, 6);
        Assert.Equal(2, p.AddsL.Count);
        Assert.All(p.AddsL, a => Assert.Equal(188.0 / 3, a, 6));
    }

    /// <summary>His, 12-14: one stint on a full tank (the start), the rest equal: 188 − 84.8 = 103.2 L in two stops.</summary>
    [Fact]
    public void AggressiveTwoStartsFullThenEqualStints()
    {
        StintPlan p = Briefing.Stints(Glen, 84.8, Strategy.AggressiveTwo)!;
        Assert.Equal(84.8, p.StartL, 6);
        Assert.Equal(2, p.AddsL.Count);
        Assert.All(p.AddsL, a => Assert.Equal(51.6, a, 6));
    }

    /// <summary>One stop: start full, the rest at the stop, as full tanks.</summary>
    [Fact]
    public void AggressiveTwoWithOneStopIsFullTanks()
    {
        var oneStop = new RacePlan(30, null, false, 30, 120.0, 1, 0, 30);
        StintPlan p = Briefing.Stints(oneStop, 84.8, Strategy.AggressiveTwo)!;
        Assert.Equal(84.8, p.StartL, 6);
        Assert.Equal([35.2], p.AddsL.Select(a => Math.Round(a, 6)));
    }

    /// <summary>His, 12-27: Full, then even with spare (10 minutes at the Glen, 19.88 L): the first stop takes its even
    /// 51.6 L and the spare, the last what's left; the race's fuel is the same. Full, then even takes no spare.</summary>
    [Fact]
    public void FullThenEvenSpareOnEveryStopButTheLast()
    {
        StintPlan p = Briefing.Stints(Glen, 84.8, Strategy.FullThenEvenSpare, 19.88)!;
        Assert.All(Briefing.Stints(Glen, 84.8, Strategy.AggressiveTwo, 19.88)!.AddsL, a => Assert.Equal(51.6, a, 6));
        Assert.Equal([71.48, 31.72], p.AddsL.Select(a => Math.Round(a, 6)));
        Assert.Equal(188.0, p.StartL + p.AddsL.Sum(), 6);
        Assert.Equal([84.8, 18.4], Briefing.Stints(Glen, 84.8, Strategy.FullThenEvenSpare, 50)!.AddsL.Select(a => Math.Round(a, 6))); // a tank at most
        Assert.Equal([35.2], Briefing.Stints(new RacePlan(30, null, false, 30, 120.0, 1, 0, 30), 84.8, Strategy.FullThenEvenSpare, 19.88)!
            .AddsL.Select(a => Math.Round(a, 6))); // one stop: nothing to spare it for
        Assert.All(Briefing.Stints(Glen, 84.8, Strategy.Aggressive, 19.88)!.AddsL, a => Assert.Equal(188.0 / 3, a, 6)); // even stints: none
        Assert.Null(Briefing.Stints(Glen, 84.8, Strategy.FullThenEvenSpare, double.NaN));
    }

    /// <summary>Three stops (mutation testing's holes, 01-02: with two, the last takes what's left and the even part never counts):
    /// 300 L with a 10 L spare. After the full start 215.2 L are left: stop 1 its third and the spare, 81.73; stop 2 half of the 133.47
    /// left and the spare, 76.73; the last the 56.73 that's left.</summary>
    [Fact]
    public void EachStopsEvenPartIsOfWhatsLeft()
    {
        StintPlan p = Briefing.Stints(new RacePlan(85, null, false, 85, 300.0, 3, 0, 85), 84.8, Strategy.FullThenEvenSpare, 10)!;
        Assert.Equal([81.733333, 76.733333, 56.733333], p.AddsL.Select(a => Math.Round(a, 6)));
    }

    /// <summary>The fuel window on the bars (his, 12-27), the Glen's 54 laps on 24 lap tanks: the first stop opens on lap 6 (the
    /// two fills left cover 48 of the 48 laps after it), the second on lap 30, whatever the strategy; a window opens no
    /// earlier than its stint and no later than its stop.</summary>
    [Fact]
    public void FuelWindowOpens()
    {
        Assert.Equal([6, 30], Briefing.WindowOpens([24, 24, 6], 54, 24)); // Full tanks
        Assert.Equal([6, 30], Briefing.WindowOpens([18, 18, 18], 54, 24)); // Even stints: the same opening, an earlier stop
        Assert.Equal([6, 30], Briefing.WindowOpens([24, 20, 10], 54, 24)); // Full, then even with the spare
        Assert.Equal([1], Briefing.WindowOpens([3, 7], 10, 29)); // a tank covers the rest from the start: open from lap 1
        Assert.Equal([10, 20], Briefing.WindowOpens([10, 10, 10], 30, 5)); // a tank too small: at the stop itself
        Assert.Equal([1, 21], Briefing.WindowOpens([20, 20, 20], 60, 45)); // a long tank: stop 2's opens at its stint's first lap
        Assert.Empty(Briefing.WindowOpens([30], 30, 24));
    }

    [Fact]
    public void OneStopFewerIsTwoFullTanks()
    {
        StintPlan p = Briefing.Stints(Glen, 84.8, Strategy.OneStopFewer)!;
        Assert.Equal(84.8, p.StartL, 6);
        Assert.Equal([84.8], p.AddsL.Select(a => Math.Round(a, 6)));
    }

    /// <summary>Live: 103 L still needed on an 84.8 L tank is two stops; aggressive takes half now.</summary>
    [Theory]
    [InlineData(Strategy.FullTanks, 103.0, 103.0)]
    [InlineData(Strategy.Aggressive, 103.0, 51.5)]
    [InlineData(Strategy.Aggressive, 40.0, 40.0)]
    [InlineData(Strategy.AggressiveTwo, 103.0, 51.5)]
    internal void LiveFill(Strategy strategy, double needed, double fill) =>
        Assert.Equal(fill, BoxAheadWatch.Fill(needed, 0, 84.8, strategy), 6);
}

public class TenthUpTests
{
    /// <summary>12-13: the Glen's tank, 106 × 0.8, read 84.9 L, more than it holds.</summary>
    [Theory]
    [InlineData(106 * 0.8, 84.8)]
    [InlineData(62.66, 62.7)]
    [InlineData(18.4, 18.4)]
    internal void UpToATenth(double litres, double shown) => Assert.Equal(shown, Soma.App.BriefingRows.TenthUp(litres), 6);
}

/// <summary>The strategy charts' numbers (12-13), the Glen. A set lasts 1.5 tanks as built, 159 L (his, 12-14): full
/// tanks changes at stop 1 (84.8 + 84.8 L), not at the splash; even stints (62.5 L each) and full-then-even (84.8, then 51.4 L;
/// 24, 16, 14 laps) at stop 1 since 12-28, the stop before a last stint no longer than the one before (full-then-even: sets of 24
/// and 30 laps, not 40 and 14). Even stints is 8.6 s behind full tanks, its
/// bigger fills: (125 − 102.7) ÷ 2.6. One stop fewer ties full tanks at its break-even lap.</summary>
public class StrategyCompareTests
{
    [Fact]
    public void TheGlen()
    {
        var plan = new RacePlan(54, null, false, 54, 187.6, 2, 0, 54);
        var stop = new StopModel(32.7, 2.6, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 150);
        List<StrategyLine> lines = Briefing.Compare(plan, 84.8, 102.6, 3.394, stop);
        StrategyLine full = lines.Single(l => l.Strategy == Strategy.FullTanks), agg = lines.Single(l => l.Strategy == Strategy.Aggressive),
            fewer = lines.Single(l => l.Strategy == Strategy.OneStopFewer);
        Assert.Equal(54, full.StintLaps.Sum());
        Assert.Equal([true, false], full.Stops.Select(s => s.Tyres));
        Assert.Equal([true, false], agg.Stops.Select(s => s.Tyres)); // 18, 18, 18: an even last stint (12-28)
        Assert.Equal([true, false], lines.Single(l => l.Strategy == Strategy.AggressiveTwo).Stops.Select(s => s.Tyres));
        Assert.Single(fewer.Stops);
        Assert.InRange(agg.TotalS - full.TotalS, 8, 9.5);
        Assert.InRange(Math.Abs(fewer.TotalS - full.TotalS), 0, 2);
    }

    /// <summary>Motegi, his 90 min plan (12-28): 51 laps at 3.316 L, 84.8 L tank, the Merc's 106 L as built, tyres after fuel at
    /// 21 s. Found at his 160 % (171 L of race then counted past 169.6); since green running only (12-28) the race's 169.1 L fits his
    /// set, so a 155 % life (164.3 L) keeps the case: the plans with two stops change once. Save a stop burns 3.22 L a lap, 166 L in
    /// all: counted in litres it skipped the tyres and showed 22 s quicker at its break-even lap, 21 s of it tyres. Its laps now count
    /// at the push burn: it takes tyres too, and ties at its break-even lap.</summary>
    [Fact]
    public void ASavingBurnDoesntStretchTheSet()
    {
        var plan = new RacePlan(51, null, false, 51, 171.0, 2, 0, 51);
        var stop = new StopModel(23.2, 2.6, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 155);
        List<StrategyLine> lines = Briefing.Compare(plan, 84.8, 108.65, 3.316, stop, new FuelRun(0.27, 1.0) { SpareL = 20 });
        StrategyLine fewer = lines.Single(l => l.Strategy == Strategy.OneStopFewer), full = lines.Single(l => l.Strategy == Strategy.FullTanks);
        Assert.Equal([true], fewer.Stops.Select(s => s.Tyres));
        Assert.Equal(1, full.Stops.Count(s => s.Tyres));
        Assert.InRange(Math.Abs(fewer.TotalS - full.TotalS), 0, 3);
    }

    /// <summary>Motegi, his 90 min plan (12-29, his: "the briefing's fill should match what is actually performed in race if all goes
    /// to plan"): each stop puts in what the box call would set, its reserve too (0.3 laps spare, 3 % over on the laps after the stop).
    /// Full tanks: stop 1 arrives with 1.0 L and needs (26 + 0.3 + 0.78) × 3.316 − 1.0 = 88.8 L, a tank's space (83.8 L) goes in;
    /// stop 2 arrives with 1.9 L, (1 + 0.33) × 3.316 − 1.9 = 2.5 L, set as 3 L (the plan's split said 2.4). Full, then even with
    /// 20 L spare: stop 1 the even half and the spare, 44.4 + 20 = 64.4 L, set as 65; stop 2, 7 laps on 3.0 L: 21.9, set as 22.</summary>
    [Fact]
    public void TheStopsFillAsTheBoxCallDoes()
    {
        var plan = new RacePlan(51, null, false, 51, 171.0, 2, 0, 51);
        var stop = new StopModel(23.2, 2.6, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 160);
        var run = new FuelRun(0.27, 1.0) { SpareL = 20, Reserve = new StopReserve(0.3, 3) };
        List<StrategyLine> lines = Briefing.Compare(plan, 84.8, 108.65, 3.316, stop, run);
        StrategyLine full = lines.Single(l => l.Strategy == Strategy.FullTanks), even = lines.Single(l => l.Strategy == Strategy.FullThenEvenSpare);
        Assert.Equal([83.8, 3.0], full.Stops.Select(s => Math.Round(s.Litres, 1)));
        Assert.Equal([25, 25, 1], full.StintLaps);
        Assert.Equal([65.0, 22.0], even.Stops.Select(s => Math.Round(s.Litres, 1)));
        Assert.Equal([25, 19, 7], even.StintLaps);
        Assert.InRange(full.FinishL, 1.5, 1.7); // the flag on the reserve, as the box call leaves it
    }

    /// <summary>Motegi, his 90 min plan (12-28, his: "the full tank strategy goes full tank, full tank, splash and dash, the four
    /// tyre stop"; his old sheet: "for this leftover 'flex' stint the final pit will only be a refuel stop and no tire change").
    /// Full tanks runs 25, 25, 1 and Full, then even with spare 25, 19, 7 (20 L spare): with a set that lasts 155 % (164.3 L; his
    /// 160 % fits the race's 169.1 L of green running) it ran out at the last stop, so four tyres went on for the last 1 or 7 laps.
    /// A new set at the stop before reaches the flag (86.2 L), so the tyres go on there and the last stop is fuel only. Full, then
    /// even (25, 12, 14 here) and Even stints (16, 17, 18) have a longer last stint: unchanged. An even one moves (the Glen's).</summary>
    [Fact]
    public void TyresAtTheStopBeforeAShortLastStint()
    {
        var plan = new RacePlan(51, null, false, 51, 171.0, 2, 0, 51);
        var stop = new StopModel(23.2, 2.6, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 155);
        List<StrategyLine> lines = Briefing.Compare(plan, 84.8, 108.65, 3.316, stop, new FuelRun(0.27, 1.0) { SpareL = 20 });
        bool[] Tyres(Strategy s) => [.. lines.Single(l => l.Strategy == s).Stops.Select(c => c.Tyres)];
        Assert.Equal([25, 25, 1], lines.Single(l => l.Strategy == Strategy.FullTanks).StintLaps);
        Assert.Equal([true, false], Tyres(Strategy.FullTanks));
        Assert.Equal([25, 19, 7], lines.Single(l => l.Strategy == Strategy.FullThenEvenSpare).StintLaps);
        Assert.Equal([true, false], Tyres(Strategy.FullThenEvenSpare));
        Assert.Equal([25, 12, 14], lines.Single(l => l.Strategy == Strategy.AggressiveTwo).StintLaps);
        Assert.Equal([false, true], Tyres(Strategy.AggressiveTwo));
        Assert.Equal([false, true], Tyres(Strategy.Aggressive));
    }

    /// <summary>Ricard 12-19 (his: the briefing stopped on lap 22 where the box call would say 23): 45 laps at 3.58 L a lap,
    /// an 84.8 L tank, one stop. Stints run as the box call does: with 0.2 laps before the green, 84.08 L at the green
    /// runs 23 laps and reaches the box with the 1 L margin (1.74 L in); with a full formation lap, 22 laps. The stop
    /// fills to the tank at most, and the flag comes with what's left.</summary>
    [Theory]
    [InlineData(0.2, 23, 84.08, 1.74)]
    [InlineData(1.0, 22, 81.22, 2.46)]
    public void StintsRunAsTheBoxCall(double beforeGreen, int firstStint, double greenL, double arriveL)
    {
        double fuel = (beforeGreen + 45 + 1.1) * 3.58;
        var plan = new RacePlan(45, null, false, 45, fuel, 1, 0, 45);
        var stop = new StopModel(60, 2.1, 21, TyresHere: true, FullTankL: 106, TyreLifePercent: 160);
        StrategyLine full = Briefing.Compare(plan, 84.8, 123.5, 3.58, stop, new FuelRun(beforeGreen, 1.0))
            .Single(l => l.Strategy == Strategy.FullTanks);
        Assert.Equal([firstStint, 45 - firstStint], full.StintLaps);
        Assert.Equal(greenL, full.GreenL, 2);
        Assert.Equal(arriveL, Assert.Single(full.ArriveL), 2);
        Assert.Equal(Math.Min(84.8, full.ArriveL[0] + full.FuelL[1]) - ((45 - firstStint) * 3.58), full.FinishL, 2);
        Assert.True(full.FinishL > 0);
    }
}
