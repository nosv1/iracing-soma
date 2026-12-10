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

    /// <summary>The pit call under caution (Chris, 12-09), as replayed on Pocono.</summary>
    [Fact]
    public void PitCallSaysFuelAndTyres()
    {
        Assert.Equal("Box. Fill it, another stop to come, keep the tyres, 5 of 26 green laps",
            new StrategyFact(new FuelFact(12, 70, false, true), new TyreStintFact(2, 5, 26.2), 2.9).ToSpeech());
        Assert.Equal("Box. 12 litres finishes it, 4 tyres", // (12 - 8.4 + 1) x 2.4 = 11.04, rounded up
            new StrategyFact(new FuelFact(8.4, 12, true, true), new TyreStintFact(1, 20, 16.4), 2.4).ToSpeech());
        Assert.Equal("Stay out. Fuel to the end, 2 laps spare, no tyres left",
            new StrategyFact(new FuelFact(10.5, 8, true, true), new TyreStintFact(0, 3, 8), 2.4).ToSpeech());
        Assert.Equal("Stay out. Fuel to the end, 2 laps spare, tyres 9 of 12",
            new StrategyFact(new FuelFact(10.5, 8, true, true), new TyreStintFact(1, 9, 12.4), 2.4).ToSpeech());
    }
}
