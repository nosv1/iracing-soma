using Soma.App;

namespace Soma.Tests;

/// <summary>The race plan on the grid (his, 12-14): the strategy he saved, the laps it stops on, its tyres.</summary>
public class RacePlanTests
{
    [Theory]
    [InlineData(Strategy.FullTanks, new[] { 24 }, new[] { true }, "Plan: Full tanks, one stop, lap 24, 4 tyres")]
    [InlineData(Strategy.FullTanks, new[] { 24 }, new[] { false }, "Plan: Full tanks, one stop, lap 24, fuel only")]
    [InlineData(Strategy.Aggressive, new[] { 18, 36 }, new[] { false, true }, "Plan: Even stints, 2 stops, laps 18 and 36, tyres at 36")]
    [InlineData(Strategy.AggressiveTwo, new[] { 24, 39 }, new[] { true, true }, "Plan: Full, then even, 2 stops, laps 24 and 39, tyres at each")]
    [InlineData(Strategy.OneStopFewer, new int[0], new bool[0], "Plan: Save a stop, no stop, fuel to the end")]
    internal void Says(Strategy strategy, int[] laps, bool[] tyres, string said) =>
        Assert.Equal(said, new RacePlanFact(strategy, laps, tyres).ToSpeech());

    /// <summary>Full, then even at the Glen (12-14 briefing): L1-24, L25-39, L40-54: stops at the end of laps 24 and 39.</summary>
    [Fact]
    public void StopsAreWhereStintsEnd()
    {
        var line = new StrategyLine(Strategy.AggressiveTwo, 102.6, [24, 15, 15], [84.8, 51.4, 51.4],
            [new StopCost(51.4, false, 52), new StopCost(51.4, true, 73)], 0);
        (int[] laps, bool[] tyres) = SavedRacePlan.StopsOf(line);
        Assert.Equal([24, 39], laps);
        Assert.Equal([false, true], tyres);
    }

    /// <summary>12-14, his AI test: confirming another track's strategy (the Nordschleife, still in the briefing) undid
    /// the Glen's, so Soma never set the service. A saved plan confirms its own track and car.</summary>
    [Fact]
    public void APlanConfirmsItsOwnTrackAndCar()
    {
        DateTime at = new(2026, 12, 14, 18, 59, 0, DateTimeKind.Utc);
        SavedRacePlan[] plans = [new(435, 156, at), new(252, 208, at.AddMinutes(1))];
        Assert.Equal(435, SavedRacePlan.For(plans, 435, 156, new RaceLength(null, 90))?.TrackId);
        Assert.Null(SavedRacePlan.For(plans, 435, 999, new RaceLength(null, 90)));
    }

    private static readonly DateTime Sat = new(2026, 12, 19, 18, 0, 0, DateTimeKind.Utc);
    private static readonly SavedRacePlan Test20 = new(606, 156, Sat.AddHours(1)) { Minutes = 20, StopLaps = [3], StopTyres = [true] };
    private static readonly SavedRacePlan Race45 = new(606, 156, Sat) { Minutes = 45, StopLaps = [11], StopTyres = [false] };

    /// <summary>12-19, his ("this is why we need a race plan picker"): Saturday's 20 min AI test at Ricard was saved after
    /// Tuesday's race plan. On Tuesday's grid the race's length picks Tuesday's plan, days later.</summary>
    [Fact]
    public void TheRacesLengthPicksThePlan()
    {
        SavedRacePlan[] plans = [Race45, Test20];
        Assert.Same(Race45, SavedRacePlan.For(plans, 606, 156, new RaceLength(null, 45)));
        Assert.Same(Test20, SavedRacePlan.For(plans, 606, 156, new RaceLength(null, 20)));
        Assert.NotNull(Race45.GridCall()); // no expiry (his, 12-19)
    }

    /// <summary>12-19 (his "fix now"): the qualifying leave-by is the picked plan's, and neither it nor a confirmed
    /// strategy expires; Saturday's Tuesday plan still counts down on Tuesday.</summary>
    [Fact]
    public void LeaveByComesWithThePlanAndDoesntExpire()
    {
        SavedRacePlan race = Race45 with { QualiLeaveByS = 1152 };
        Assert.Equal(1152, SavedRacePlan.For([race, Test20], 606, 156, new RaceLength(null, 45))?.QualiLeaveByS);
        Assert.Null(SavedRacePlan.For([race, Test20], 606, 156, new RaceLength(null, 20))?.QualiLeaveByS);
        Assert.True(new StrategyConfirmation(606, 156, Sat).Holds(606, 156));
    }

    /// <summary>12-20, the Glen (his: "HEY YOUR SAVED PLAN IS DIFFERENT THAN YOUR CURRENT SESSION"): 2 h 40 with only the
    /// 90 min plan saved. The grid doesn't race it: it plans from the fuel in the car and says why.</summary>
    [Fact]
    public void APlanOfAnotherLengthIsntRaced()
    {
        SavedRacePlan glen90 = new(435, 156, Sat) { Minutes = 90, StopLaps = [24, 48], StopTyres = [false, true] };
        SavedRacePlan? found = SavedRacePlan.For([glen90], 435, 156, new RaceLength(null, 160));
        Assert.Equal((null, new RaceLength(null, 90)), SavedRacePlan.OnTheGrid(found, new RaceLength(null, 160)));
        Assert.Equal((glen90, null), SavedRacePlan.OnTheGrid(found, new RaceLength(null, 90)));
        Assert.Equal((null, null), SavedRacePlan.OnTheGrid(null, new RaceLength(null, 160)));
        Assert.Equal((null, new RaceLength(null, 90)), SavedRacePlan.OnTheGrid(found, null)); // length unknown: not his plan's
    }

    [Theory]
    [InlineData(null, 90.0, "Your saved plan is for 90 minutes, not this race. Plan from the fuel in the car: Full tanks, 2 stops, laps 24 and 48, tyres at 48")]
    [InlineData(45, null, "Your saved plan is for 45 laps, not this race. Plan from the fuel in the car: Full tanks, 2 stops, laps 24 and 48, tyres at 48")]
    [InlineData(null, null, "Your saved plan isn't for this race. Plan from the fuel in the car: Full tanks, 2 stops, laps 24 and 48, tyres at 48")]
    internal void SaysWhenThePlanIsFromTheFuel(int? laps, double? minutes, string said) =>
        Assert.Equal(said, new RacePlanFact(Strategy.FullTanks, [24, 48], [false, true], new RaceLength(laps, minutes)).ToSpeech());

    /// <summary>12-20, his: no burn on the grid, say nothing; "once it notices the burn ... lmk a new strat is avail if
    /// pitting is going to be needed". 40 laps on 50 L at 2 L a lap in a 60 L tank: at the line after lap 3 (two laps'
    /// burn, the first line only marks the fuel), 44 L for 37 laps; 21 laps on it with a 1 L margin, so a stop at the
    /// end of race lap 24, said once; a 60 L tank is 29 laps, so 21 + 29 − 37 = 13 laps spare (12-20).</summary>
    [Fact]
    public void NoBurnOnTheGridSaysThePlanOnceItsMeasured()
    {
        var player = new Player(new PlayerConstants([])) { SavedPlanFor = new RaceLength(null, 90) };
        Session grid = AtTheLine(0, 50);
        grid.State = SessionState.GetInCar;
        grid.PlayerInCar = true;
        grid.Cars[0].Events.Clear();
        player.HandleFrame(grid);
        Assert.Null(player.NewRacePlan); // no burn on the grid: silent
        player.HandleFrame(AtTheLine(1, 48));
        Assert.Null(player.NewRacePlan); // one green lap isn't a burn
        player.HandleFrame(AtTheLine(2, 46));
        Assert.Null(player.NewRacePlan); // one lap's burn isn't enough either
        player.HandleFrame(AtTheLine(3, 44));
        Assert.Equal("Your saved plan is for 90 minutes, not this race. Plan from the fuel in the car: Full tanks, one stop, lap 24, fuel only. About 13 laps spare to stop early",
            player.NewRacePlan?.ToSpeech());
        player.HandleFrame(AtTheLine(4, 42));
        Assert.Null(player.NewRacePlan); // once
    }

    /// <summary>Fuel to the end once the burn is known: no stop, nothing said.</summary>
    [Fact]
    public void NoStopNeededSaysNothing()
    {
        var player = new Player(new PlayerConstants([]));
        RacePlanFact?[] said = [.. Enumerable.Range(0, 6).Select(lap => { player.HandleFrame(AtTheLine(lap, 59 - (2 * lap), lapsTotal: 20)); return player.NewRacePlan; })];
        Assert.All(said, Assert.Null);
    }

    /// <summary>A lap race at the line after <paramref name="lapsDone"/> green 60 s laps, racing.</summary>
    private static Session AtTheLine(int lapsDone, double fuelL, int lapsTotal = 40)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        session.State = SessionState.Racing;
        session.DurationType = DurationType.Laps;
        session.SessionLapsRemain = lapsTotal - lapsDone;
        session.FuelLevelL = fuelL;
        session.Info = new SessionInfo(new WeekendInfo(1, 2, TrackId: 9, IsOval: false), [], [], 0, FuelMaxL: 60);
        Car me = PaceWindowTests.WithLaps(0, [.. Enumerable.Repeat(60.0, lapsDone)]);
        me.EventLapsCompleted = lapsDone;
        me.Events.Add(CarEvent.NewLap);
        session.Cars[0] = me;
        return session;
    }

    /// <summary>No plan of the race's length: his pick, the plan saved or picked last (its qualifying countdown; the grid
    /// plans from the fuel, <see cref="APlanOfAnotherLengthIsntRaced"/>).</summary>
    [Fact]
    public void NoLengthMatchUsesHisPick()
    {
        Assert.Same(Test20, SavedRacePlan.For([Race45, Test20], 606, 156, new RaceLength(30, null)));
        SavedRacePlan picked = Race45 with { PickedUtc = Sat.AddHours(2) };
        Assert.Same(picked, SavedRacePlan.For([picked, Test20], 606, 156, new RaceLength(30, null)));
        Assert.Same(picked, SavedRacePlan.For([picked, Test20], 606, 156, new RaceLength(null, null)));
    }

    /// <summary>Laps match laps; minutes match to the half minute, and never a laps race.</summary>
    [Fact]
    public void SameLength()
    {
        Assert.True(Race45.SameLength(new RaceLength(null, 45.2)));
        Assert.False(Race45.SameLength(new RaceLength(null, 46)));
        Assert.False(Race45.SameLength(new RaceLength(45, null)));
        Assert.True((Race45 with { Minutes = null, Laps = 30 }).SameLength(new RaceLength(30, null)));
        Assert.False((Race45 with { Minutes = null }).SameLength(new RaceLength(null, 45)));
    }

    /// <summary>A save replaces the plan of its track, car and length, keeps the others, and each track and car keeps its
    /// newest <see cref="SavedRacePlan.PerCombo"/>.</summary>
    [Fact]
    public void SavingReplacesTheSameLengthAndCapsEachTrackAndCar()
    {
        SavedRacePlan again = Race45 with { SavedUtc = Sat.AddHours(3), StopLaps = [12] };
        SavedRacePlan[] after = SavedRacePlan.Saving([Race45, Test20], again);
        Assert.Equal([Test20, again], after);

        SavedRacePlan[] many = [.. Enumerable.Range(1, SavedRacePlan.PerCombo).Select(i => Race45 with { Minutes = i, SavedUtc = Sat.AddMinutes(i) })];
        SavedRacePlan other = new(435, 156, Sat);
        SavedRacePlan[] capped = SavedRacePlan.Saving([other, .. many], Test20);
        Assert.Equal(SavedRacePlan.PerCombo, capped.Count(p => p.Is(606, 156)));
        Assert.DoesNotContain(many[0], capped); // the oldest went
        Assert.Contains(other, capped);
        Assert.Same(Test20, capped[^1]);
    }

    /// <summary>12-14: he pitted first, so no car had taught pit entry and "Box, box" never came. races.db's is the prior
    /// until 3 cars pit live.</summary>
    [Fact]
    public void PitEntryFallsBackToRacesDb()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        Assert.Null(session.PitEntryPct);
        session.PriorPitEntryPct = 0.9534;
        Assert.Equal(0.9534, session.PitEntryPct);
        Assert.Equal(0.9534, Session.MedianPct([0.0376, 0.9532, 0.9534, 0.9534, 0.9535])!.Value, 6);
    }

    /// <summary>12-14: pit exit's clock (Leave or lose a lap, through the corners) from the exits on record until 3 cars
    /// leave live.</summary>
    [Fact]
    public void PitExitClockFallsBackToRacesDb()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        Assert.Null(session.PitExitEstS);
        session.PriorPitExitEstS = 4.2;
        Assert.Equal(4.2, session.PitExitEstS);
    }

    /// <summary>No stops known, no plan on the grid.</summary>
    [Fact]
    public void NoStopsNoGridCall() => Assert.Null((Test20 with { StopLaps = [] }).GridCall());
}
