namespace Soma.Tests;

public class LoaderTests
{
    private static Dictionary<int, Frame> ValidByTick() =>
        Recordings.Frames("valid").ToDictionary(f => f.SessionTick);

    [Fact]
    public void YamlDecodedFromCp1252()
    {
        Assert.Equal("Ånders Nilsson", ValidByTick()[600].Info.Drivers[1].UserName);
    }

    [Fact]
    public void AllTicksLoaded()
    {
        Assert.Equal(Enumerable.Range(0, 10).Select(i => 600 + (6 * i)), ValidByTick().Keys.Order());
    }

    [Fact]
    public void YamlSwitchesOnItsTick()
    {
        Dictionary<int, Frame> frames = ValidByTick();
        Assert.Equal(2, frames[624].Info.Drivers.Count);
        Assert.Equal(3, frames[630].Info.Drivers.Count);
    }

    [Fact]
    public void YamlTickWithoutFrameIsCorrupt()
    {
        var e = Assert.Throws<CorruptRecordingException>(() => Recordings.Frames("yaml_tick_without_frame"));
        Assert.Contains("missing: 633", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidDrivers()
    {
        Dictionary<int, Driver> drivers = Driver.FromInfo(ValidByTick()[600].Info);
        Assert.Equal([0, 1], drivers.Keys.Order());
    }

    /// <summary>Each car's number as painted, from the driver list (his, 12-28: "the number or even just the car model" is
    /// all he may have to ask by).</summary>
    [Fact]
    public void EachCarHasItsNumber()
    {
        Frame first = Recordings.Loader("black_flag_from_pits").Frames().First(f => f.Info.Drivers.Count > 1);
        DriverEntry sample = first.Info.Drivers.Single(d => d.UserName == "George Sample");
        Assert.Equal("1", sample.CarNumber);
        Assert.All(first.Info.Drivers.Where(d => d.IsRacer), d => Assert.NotEqual("", d.CarNumber));
    }
}
