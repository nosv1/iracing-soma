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

/// <summary>"Redraw from my best lap" (01-01, his: "if it's my first lap, let's add a redraw button and use my best lap").</summary>
public class TrackRedrawTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static TrackMaps.MapPoint At(double pct, bool usable = true) => new(1, pct * 100, pct, 0, usable);

    /// <summary>From one crossing of the line to the next: the run-in before it and the run past the end are left out.</summary>
    [Fact]
    public void OneLapFromLineToLine()
    {
        List<TrackMaps.MapPoint> points = [At(0.97), At(0.99), .. Enumerable.Range(0, 100).Select(i => At(i / 100.0)), At(0.001), At(0.01)];

        List<(double Pct, double Yaw)>? lap = TrackMaps.LineToLine(points);

        Assert.NotNull(lap);
        Assert.Equal((0.0, 0.99), (lap[0].Pct, lap[^1].Pct));
    }

    /// <summary>A lap with a moment off the track, in the pits or a jump (a tow) isn't traced.</summary>
    [Theory]
    [InlineData(false, 0.50)]
    [InlineData(true, 0.70)]
    public void NotAWholeCleanLap(bool usable, double jumpTo)
    {
        List<TrackMaps.MapPoint> points = [At(0.99), .. Enumerable.Range(0, 100).Select(i => At(i / 100.0, usable || i != 50))];
        points[40] = At(jumpTo);
        points.Add(At(0.001));

        Assert.Null(TrackMaps.LineToLine(points));
    }

    /// <summary>His laps, fastest first: green, off pit road, past lap 1, his car only; the clock from line to line.</summary>
    [Fact]
    public void HisFastestCleanLapsFirst()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-map-laps-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new RaceDb(path))
            {
                db.Run("INSERT INTO events (recording, subsession_id, track_id, car_id, my_car_idx) VALUES ('r1', 1, 249, 156, 0)");
                void Lap(int car, int lap, double at, double time, int pit = 0, int caution = 0) =>
                    db.Run("INSERT INTO laps (recording, subsession_id, session_num, car_idx, lap, crossed_at_s, lap_time_s, pit_road, caution) VALUES ('r1', 1, 2, $p0, $p1, $p2, $p3, $p4, $p5)",
                        car, lap, at, time, pit, caution);
                Lap(0, 1, 500, 400); // lap 1: a standing start
                Lap(0, 2, 905, 405);
                Lap(0, 3, 1306, 401);
                Lap(0, 4, 1700, 394, pit: 1);
                Lap(0, 5, 2100, 399, caution: 1);
                Lap(3, 2, 880, 390); // another car
            }

            List<MapLap> laps = new DebriefSource(path).MapLaps(249, 5);

            Assert.Equal([new MapLap("r1", 2, 905, 1306, 401), new MapLap("r1", 2, 500, 905, 405)], laps);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>The Nordschleife, traced 01-01 from a first lap that closed within 131 m: his fastest lap there instead.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void TheNordschleifeFromHisBestLap()
    {
        if (Recordings.RaceDb() is not { } dbPath || !File.Exists(dbPath))
        {
            return;
        }
        Dictionary<string, string> full = Recordings.Full();
        foreach (MapLap lap in new DebriefSource(dbPath).MapLaps(249, 5))
        {
            TrackMap? map = full.TryGetValue(lap.Recording, out string? dir) ? TrackMaps.TraceLap(dir, 249, lap) : null;
            output.WriteLine($"{lap.Recording} {lap.LapS:0.000}: {(map is null ? "not traced" : $"closes within {map.ClosureM} m, {map.Source}")}");
            if (map is not null)
            {
                Assert.InRange(map.ClosureM, 0, 131);
                return;
            }
        }
        Assert.Fail("none of his fastest laps traced");
    }
}
