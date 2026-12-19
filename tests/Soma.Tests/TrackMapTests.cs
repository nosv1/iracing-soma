using Soma.App;

namespace Soma.Tests;

/// <summary>12-09: Daytona's map was Bugatti, traced from a recording that held both tracks.</summary>
public class TrackMapTests
{
    [Fact]
    public void ARecordingOfTwoTracksIsNotTraced() =>
        Assert.False(TrackMaps.OneTrack([new WeekendInfo(1, 1, TrackId: 605), new WeekendInfo(2, 2, TrackId: 191)]));

    [Fact]
    public void OneTrackIsTraced() =>
        Assert.True(TrackMaps.OneTrack([new WeekendInfo(1, 1, TrackId: 191), new WeekendInfo(1, 2, TrackId: 191), new WeekendInfo(0, 0)]));

    /// <summary>His flag, 12-13: a new track took forever to show on the Track tab, which listed only traced maps. Now
    /// races.db's tracks are listed at once (the map fills in when traced); a traced one keeps its map's name.</summary>
    [Fact]
    public void TracksInRacesDbAreListedBeforeTheirMap()
    {
        List<(int Id, string Name)> list = TrackMaps.Options(
            maps: [(1, "Langley Speedway")],
            recorded: [(1, "Langley · Oval"), (2, "Watkins Glen · Boot"), (0, "unknown")]);
        Assert.Equal([(1, "Langley Speedway"), (2, "Watkins Glen · Boot")], list);
    }
}
