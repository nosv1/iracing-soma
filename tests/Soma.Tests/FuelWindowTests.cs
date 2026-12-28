namespace Soma.Tests;

/// <summary>The fuel window and the laps spare to stop early (his, 12-20, the Glen IMSA race: 106 L tank, 3.26 L a lap on
/// drys, a full tank 32 laps with the 1 L margin, 85 laps).</summary>
public class FuelWindowTests
{
    /// <summary>On the grid, full: 32 + 2 × 32 = 96 laps for 85, 2 stops, 11 laps spare. After stop 1 on lap 29 (56 left):
    /// 32 + 32 − 56 = 8. After the spin stop on lap 37 filled him again (48 left): 32 + 32 − 48 = 16. On lap 21 with 12
    /// laps of fuel (65 left): 12 + 64 − 65 = 11, the window's first lap.</summary>
    [Theory]
    [InlineData(32, 85, 2, 11)]
    [InlineData(32, 56, 1, 8)]
    [InlineData(32, 48, 1, 16)]
    [InlineData(12, 65, 2, 11)]
    public void PotAtTheGlen(int fuelLaps, int lapsLeft, int stops, int spare) =>
        Assert.Equal((stops, spare), FuelWindowWatch.Pot(new StintCounts(1, fuelLaps, 32, lapsLeft)));

    /// <summary>The error bar: the spare at the highest burn to the lowest's; no lowest yet, the bar is the one number;
    /// the lowest needing fewer stops straddles a stop count, so nothing is certain.</summary>
    [Fact]
    public void RangeFromTheHighestBurnToTheLowest()
    {
        Assert.Equal((2, 11, 14), FuelWindowWatch.Range(new StintCounts(1, 32, 32, 85), new StintCounts(1, 33, 33, 85), out bool split));
        Assert.False(split);
        Assert.Equal((2, 11, 11), FuelWindowWatch.Range(new StintCounts(1, 32, 32, 85), null, out split));
        Assert.False(split);
        Assert.Equal((3, 29, 29), FuelWindowWatch.Range(new StintCounts(1, 30, 30, 91), new StintCounts(1, 31, 31, 91), out split));
        Assert.True(split); // 91 laps: 3 stops at 30 laps a tank, 2 at 31
    }

    [Fact]
    public void NoPotWhenTheFuelReachesTheEnd() => Assert.Null(FuelWindowWatch.Pot(new StintCounts(1, 30, 32, 30)));

    /// <summary>The window and the box call's "boxing now adds a stop" are one rule: boxing at the end of this lap adds no
    /// stop exactly when the spare covers the laps of fuel left unrun (all but this one).</summary>
    [Fact]
    public void WindowOpenIsBoxingNowAddsNoStop()
    {
        for (int tank = 10; tank <= 40; tank += 3)
        {
            for (int fuel = 2; fuel <= tank; fuel++)
            {
                for (int left = fuel + 1; left <= 150; left++)
                {
                    var pot = FuelWindowWatch.Pot(new StintCounts(1, fuel, tank, left))!.Value;
                    Assert.Equal(!BoxAheadWatch.Compare(1, fuel, tank, left).AddsAStop, pot.Spare >= fuel - 1);
                }
            }
        }
    }

    [Fact]
    public void Says()
    {
        Assert.Equal("Fuel window open, box by lap 31", new FuelWindowFact(31).ToSpeech());
        Assert.Equal("Box up to 9 laps early now, was 12", new SpareFact(9, 12, 61).ToSpeech());
        Assert.Equal("Box up to 1 lap early now, was 3", new SpareFact(1, 3, 61).ToSpeech());
        Assert.Equal("No room to box early, box on lap 61", new SpareFact(0, 2, 61).ToSpeech());
        Assert.Equal("2 stops now, box up to 30 laps early", new SpareFact(30, 1, 40, 2).ToSpeech());
        Assert.Equal("One stop now, box up to 5 laps early", new SpareFact(5, 0, 40, 1).ToSpeech());
        Assert.Equal("This stint will be 59 minutes, box up to 8 laps early",
            new Stint(false, Minutes: 59, Leaving: true) { SpareLaps = 8 }.Say());
        Assert.Equal("Plan: Full tanks, 2 stops, laps 31 and 63, tyres at each. You can box up to 11 laps early",
            new RacePlanFact(Strategy.FullTanks, [31, 63], [true, true]) { SpareLaps = 11 }.ToSpeech());
    }

    [Theory]
    [InlineData(0, "no room to box early", "No room to box early")]
    [InlineData(-2, "no room to box early", "No room to box early")]
    [InlineData(1, "box up to 1 lap early", "You can box up to 1 lap early")]
    [InlineData(11, "box up to 11 laps early", "You can box up to 11 laps early")]
    public void EarlyInWords(int laps, string early, string sentence)
    {
        Assert.Equal(early, SpareFact.Early(laps));
        Assert.Equal(sentence, SpareFact.Sentence(laps));
    }

    /// <summary>His car at a race's line with <paramref name="lapsDone"/> laps done, or in the stall, or just out of it.</summary>
    private static Session Line(int lapsDone, bool inStall = false, bool newLap = true, SessionType type = SessionType.Race, bool pitRoad = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2, type: type);
        (session.InPitStall, session.PlayerOnPitRoad) = (inStall, pitRoad);
        Car me = PaceWindowTests.WithLaps(0, 100, 100, 100);
        (me.EventLapsCompleted, me.Position) = (lapsDone, 1);
        if (newLap)
        {
            me.Events.Add(CarEvent.NewLap);
        }
        (session.Cars[0], session.Positions[1]) = (me, 0);
        return session;
    }

    /// <summary>A 32-lap tank, 8 laps spare all stint (fuel and laps left fall together): the window opens once the fuel is down to
    /// 9 laps (8 spare covers all but this lap), on lap 20: "box by lap 29". Said once: not again on the next line.</summary>
    [Fact]
    public void TheWindowOnceAStint()
    {
        var watch = new FuelWindowWatch();
        string[] said = [.. Enumerable.Range(0, 7).Select(i => watch.Update(Line(15 + i), new StintCounts(1, 14 - i, 32, 70 - i), null)?.ToSpeech() ?? "-")];
        Assert.Equal(["-", "-", "-", "-", "-", "Fuel window open, box by lap 29", "-"], said);
    }

    /// <summary>A stint that starts with the window open isn't news (12-20): nothing on its first line, nor after.</summary>
    [Fact]
    public void AStintStartingOpenIsQuiet()
    {
        var watch = new FuelWindowWatch();
        Assert.Null(watch.Update(Line(20), new StintCounts(1, 9, 32, 65), null));
        Assert.Null(watch.Update(Line(21), new StintCounts(1, 8, 32, 64), null));
    }

    /// <summary>Leaving the box starts a stint afresh. Last stint the window never opened; he leaves with 10 laps of fuel for 30
    /// (one stop, 12 spare, said with the stint line), so the window is open from the first line: not news, quiet.</summary>
    [Fact]
    public void LeavingTheBoxStartsAfresh()
    {
        var watch = new FuelWindowWatch();
        watch.Update(Line(15), new StintCounts(1, 14, 32, 70), null);
        watch.Update(Line(16, inStall: true, newLap: false), null, null);
        Assert.Null(watch.Update(Line(16, newLap: false), new StintCounts(1, 10, 32, 30), null));
        Assert.Equal(12, watch.LeftWithSpare);
        Assert.Null(watch.Update(Line(17), new StintCounts(1, 9, 32, 29), null));
        Assert.Null(watch.Update(Line(18), new StintCounts(1, 8, 32, 28), null));
    }

    /// <summary>The spare said again only when it has moved: it last heard 11 (2 stops). A 20-lap fill now, the lowest burn the same:
    /// 8 or 13 is news, 10 or 12 a lap's rounding, quiet; 3 stops is news whatever the spare.</summary>
    [Theory]
    [InlineData(76, "Box up to 8 laps early now, was 11")]
    [InlineData(74, null)]
    [InlineData(72, null)]
    [InlineData(71, "Box up to 13 laps early now, was 11")]
    [InlineData(85, "3 stops now, box up to 31 laps early")]
    public void TheSpareAgainWhenItMoves(int lapsLeft, string? said)
    {
        var watch = new FuelWindowWatch();
        watch.Said(11, 2);
        var counts = new StintCounts(1, 20, 32, lapsLeft);
        Assert.Null(watch.Update(Line(10), counts, counts));
        Assert.Equal(said, watch.Update(Line(11), counts, counts)?.ToSpeech());
    }
    /// <summary>The window's open at a line it's checked at (the fuel service set each lap of it, B1), and only that frame.</summary>
    [Fact]
    public void OpenAtTheLineOnlyAtALine()
    {
        var watch = new FuelWindowWatch();
        watch.Update(Line(20), new StintCounts(1, 9, 32, 65), null);
        Assert.True(watch.OpenAtLine);
        watch.Update(Line(20, newLap: false), new StintCounts(1, 9, 32, 65), null);
        Assert.False(watch.OpenAtLine);
    }

    /// <summary>Crossing the line in the pit lane isn't a lap of the stint: the window opening there waits for a line on track.</summary>
    [Fact]
    public void NotAtALineInThePitLane()
    {
        var watch = new FuelWindowWatch();
        watch.Update(Line(15), new StintCounts(1, 10, 32, 66), null);
        Assert.Null(watch.Update(Line(16, pitRoad: true), new StintCounts(1, 9, 32, 65), null));
        Assert.NotNull(watch.Update(Line(17), new StintCounts(1, 8, 32, 64), null));
    }

    /// <summary>Two laps of fuel with a lap spare is a window (one lap is the box call's): 3 laps for 34 has 1 spare, closed; 2 for
    /// 33 the same spare, open.</summary>
    [Fact]
    public void TwoLapsOfFuelCanBeAWindow()
    {
        var watch = new FuelWindowWatch();
        watch.Update(Line(30), new StintCounts(1, 3, 32, 34), null);
        Assert.Equal("Fuel window open, box by lap 33", watch.Update(Line(31), new StintCounts(1, 2, 32, 33), null)?.ToSpeech());
    }

    /// <summary>A change in the spare needs the error bar: none before the lowest burn is known, nor when the lowest burn needs
    /// another stop count (92 laps: 3 stops at 30 laps a tank, 28 spare, the window shut; 2 at 31).</summary>
    [Fact]
    public void NoChangeWithoutTheErrorBar()
    {
        var watch = new FuelWindowWatch();
        watch.Said(11, 2);
        watch.Update(Line(10), new StintCounts(1, 20, 32, 76), null);
        Assert.Null(watch.Update(Line(11), new StintCounts(1, 20, 32, 76), null));
        Assert.Null(watch.Update(Line(12), new StintCounts(1, 30, 30, 92), new StintCounts(1, 31, 31, 92)));
    }

    /// <summary>Out of a race (a practice between), the window forgets: back in a race its first line is a new stint's, quiet though open.</summary>
    [Fact]
    public void OutOfARaceItForgets()
    {
        var watch = new FuelWindowWatch();
        watch.Update(Line(15), new StintCounts(1, 14, 32, 70), null);
        watch.Update(Line(16, type: SessionType.Practice), new StintCounts(1, 13, 32, 69), null);
        Assert.Null(watch.Update(Line(17), new StintCounts(1, 9, 32, 65), null));
    }
}
