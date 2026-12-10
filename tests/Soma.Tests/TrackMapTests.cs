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
}
