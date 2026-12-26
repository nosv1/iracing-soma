namespace Soma.Tests;

/// <summary>Weather in the Debrief (12-25, his: "session debrief needs to have weather information throughout on that page"),
/// from the 12-24 20 min race at Road America: the grid, lap 1 and the way into the pits, the wind from the north. Expected
/// numbers were read from the recording by a separate script.</summary>
public class SessionWeatherTests
{
    private const long RoadAmerica = 90996041;

    private static List<WeatherSample> Samples() =>
        WeatherReader.Read(Path.Combine(Recordings.Root, "road_america_wind"), RoadAmerica, 2);

    private static WeatherSample Sample(double fromDeg, double kmh, double headingDeg = 0, double pct = 0.5, int lap = 1, double trackC = 25,
        bool rolling = true) => new(lap, pct, rolling, headingDeg * Math.PI / 180, fromDeg * Math.PI / 180, kmh, trackC, 18, 1, 70, 0);

    [Fact]
    public void WindAtRoadAmericaCameFromTheNorth()
    {
        WeatherLap lap = SessionWeather.Of(Samples(), [], [])!.Laps.Single(l => l.Lap == 1);
        Assert.Equal(9, lap.Wind.FromDeg, 0.5);
        Assert.Equal(14.9, lap.Wind.Kmh, 0.1);
        Assert.Equal(13.0, lap.Wind.LowKmh, 0.1);
        Assert.Equal(17.5, lap.Wind.HighKmh, 0.1);
        Assert.False(lap.Wind.Shifting);
        Assert.Equal(25.6, lap.TrackC, 0.1);
    }

    [Fact]
    public void HeadwindToT5AndTailwindDownTheFrontStraight()
    {
        List<DebriefSection> sections = [new("T3–T5", 0.19, 0.32), new("Straight", 0.90, 0.09)];
        List<WeatherSection?> wind = SessionWeather.Of(Samples(), [], sections)!.Sections;
        Assert.Equal(13.8, wind[0]!.AlongKmh, 0.1);
        Assert.Equal(1.8, wind[0]!.AcrossKmh, 0.1);
        Assert.InRange(wind[1]!.AlongKmh, -15.2, -14.4); // over the line: both ends of the straight
    }

    [Fact]
    public void TheSessionAsHeDroveIt()
    {
        SessionWeather all = SessionWeather.Of(Samples(), [], [])!;
        Assert.Equal(25, all.TrackStartC, 0.6);
        Assert.Equal(26.1, all.TrackEndC, 0.1);
        Assert.Equal(18.5, all.AirC, 0.1);
        Assert.Equal(73, all.HumidityPercent, 0.5);
        Assert.Equal([1], all.Skies);
        Assert.False(all.Rain);
    }

    [Fact]
    public void ARunHasItsLapsTrackTemperature()
    {
        List<WeatherSample> samples = [Sample(0, 10, trackC: 20), Sample(0, 10, lap: 2, trackC: 30), Sample(0, 10, lap: 3, trackC: 50)];
        SessionWeather all = SessionWeather.Of(samples, [Run(1, 2), Run(3, 3), Run(7, 8)], [])!;
        Assert.Equal([25, 50, null], all.RunTrackC);

        static DebriefRun Run(int first, int last) => new(first, last, 0, 0, null, null, null);
    }

    [Fact]
    public void WindEitherSideOfNorthAveragesNorthNotSouth()
    {
        WeatherWind wind = SessionWeather.Of([Sample(350, 10), Sample(10, 10)], [], [])!.Wind;
        Assert.InRange(Math.Min(wind.FromDeg, 360 - wind.FromDeg), 0, 0.01);
        Assert.False(wind.Shifting);
    }

    [Fact]
    public void WindFromEverywhereIsShifting()
    {
        List<WeatherSample> samples = [Sample(0, 4), Sample(90, 4), Sample(180, 4), Sample(270, 4), Sample(10, 4)];
        Assert.True(SessionWeather.Of(samples, [], [])!.Wind.Shifting);
    }

    [Fact]
    public void NoWindIsntShifting() => Assert.False(SessionWeather.Of([Sample(0, 0)], [], [])!.Wind.Shifting);

    [Fact]
    public void StoppedOrOnPitRoadIsntASectionSWind()
    {
        List<DebriefSection> sections = [new("T1", 0.4, 0.6), new("T2", 0.6, 0.4)];
        List<WeatherSection?> wind = SessionWeather.Of([Sample(0, 10), Sample(0, 10, headingDeg: 180, rolling: false)], [], sections)!.Sections;
        Assert.Equal(10, wind[0]!.AlongKmh, 0.01);
        Assert.Null(wind[1]); // never driven at speed
    }

    [Fact]
    public void NothingDrivenIsNoWeather()
    {
        Assert.Null(SessionWeather.Of([], [], []));
        Assert.Empty(WeatherReader.Read(Path.Combine(Recordings.Root, "road_america_wind"), RoadAmerica, 1));
        Assert.Empty(WeatherReader.Read(Path.Combine(Recordings.Root, "road_america_wind"), 1, 2));
    }

    /// <summary>The briefing's weather (12-25) is the frame's own, one moment of what the Debrief reads: Road America, 16 km/h.</summary>
    [Fact]
    public void NowIsTheLatestFrames()
    {
        string line = File.ReadLines(Path.Combine(Recordings.Root, "road_america_wind", "frames.txt")).Last();
        using var frame = System.Text.Json.JsonDocument.Parse(line);
        SessionWeather now = SessionWeather.Now(WeatherReader.SampleOf(frame.RootElement))!;
        Assert.Equal((now.Wind.Kmh, now.Wind.Kmh), (now.Wind.LowKmh, now.Wind.HighKmh));
        Assert.InRange(now.Wind.Kmh, 10, 25);
        Assert.Equal(now.TrackStartC, now.TrackEndC);
        Assert.Null(SessionWeather.Now(Recordings.Frames("pace_in")[0].Weather)); // a fixture without it
    }
}
