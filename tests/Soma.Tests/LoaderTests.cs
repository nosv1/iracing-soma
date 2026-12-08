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
}
