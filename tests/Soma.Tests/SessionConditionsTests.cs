using System.Text.Json;

namespace Soma.Tests;

/// <summary>A session's temperatures in races.db (12-25): until the track has loaded, iRacing sends the air's plus a fixed
/// amount. The 12-24 20 min race at Road America was saved as starting at 32.7 °C; its first real reading was about 26.</summary>
public class SessionConditionsTests
{
    private static void Update(SessionConditions conditions, bool onTrack, double trackC, double airC)
    {
        using JsonDocument frame = JsonDocument.Parse(JsonSerializer.Serialize(new { IsOnTrack = onTrack, TrackTempCrew = trackC, AirTemp = airC }));
        conditions.Update(frame.RootElement, isRace: false);
    }

    [Fact]
    public void StartTemperaturesAreFromWhenHeIsInTheCar()
    {
        var conditions = new SessionConditions();
        Update(conditions, onTrack: false, 32.729, 18.479);
        Assert.Null(conditions.TrackTempStartC);
        Update(conditions, onTrack: true, 25.556, 18.48);
        Update(conditions, onTrack: true, 26.111, 18.481);
        Assert.Equal(25.556, conditions.TrackTempStartC);
        Assert.Equal(18.48, conditions.AirTempStartC);
        Assert.Equal(26.111, conditions.TrackTempEndC);
    }

    /// <summary>The same race's practice, 151 s: one empty frame, every number 0.</summary>
    [Fact]
    public void AnEmptyFrameIsNoTemperature()
    {
        var conditions = new SessionConditions();
        Update(conditions, onTrack: true, 30, 18.515);
        Update(conditions, onTrack: false, 0, 0);
        Assert.Equal(30, conditions.TrackTempEndC);
    }
}
