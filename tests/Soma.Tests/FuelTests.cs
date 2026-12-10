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
}
