namespace Soma.Tests;

/// <summary>A recording into races.db's rows, from the committed cuts (01-02, mutation testing's holes: run alone, 23 %; its tests
/// were the goldens, which Stryker can't run). Times are the ones tests/recordings/README.md gives for each cut.</summary>
public class RaceLogBuilderTests
{
    private static RaceLog Read(string fixture) => RaceLogBuilder.FromRecording(Path.Combine(Recordings.Root, fixture));

    /// <summary>The Road America race 12-24 (`black_flag_from_pits`): the event's row, its start from the first YAML's name
    /// (unix 1798166260.019, 02:37:40 UTC), and his black flag for the unsafe exit at 1574.1 s, once.</summary>
    [Fact]
    public void HisBlackFlagIsARowWhenItTurnsOn()
    {
        RaceLog log = Read("black_flag_from_pits");
        EventRow ev = Assert.Single(log.Events);
        Assert.Equal("2026-12-25T02:37:40Z", ev.StartedUtc);
        Assert.Contains("Road America", ev.Track, StringComparison.Ordinal);
        Assert.True(ev.FuelMaxL > 0 && ev.TrackLengthM > 0 && ev.CarId > 0 && ev.Car.Length > 0);
        FlagRow black = Assert.Single(log.Flags, f => f.CarIdx == ev.MyCarIdx && f.Flag == "black");
        Assert.InRange(black.AtS, 1573.9, 1574.3);
        Assert.True(black.Lap > 0);
    }

    /// <summary>The same race's drive-through (`black_flag_served`): onto pit road at 1681.5 s from the track, off at 1713.5 s.</summary>
    [Fact]
    public void ADriveThroughIsAStopDrivenIn()
    {
        RaceLog log = Read("black_flag_served");
        int me = log.Events[0].MyCarIdx;
        StopRow stop = Assert.Single(log.Stops, s => s.CarIdx == me);
        Assert.True(stop.FromTrack);
        Assert.InRange(stop.InAtS, 1681.3, 1681.7);
        Assert.InRange(stop.OutAtS, 1713.3, 1713.7);
    }

    /// <summary>Michigan 12-12 (`michigan_catches_pack`): iRacing's caution bit (waving, 0x8000) comes on at 228.97 s, 5 s before
    /// the pace car leaves pit road. His line crossings before it are green, those after it caution.</summary>
    [Fact]
    public void TheCautionBitsAreACaution()
    {
        RaceLog log = Read("michigan_catches_pack");
        int me = log.Events[0].MyCarIdx;
        List<LapLineRow> mine = [.. log.LapLines.Where(l => l.CarIdx == me)];
        Assert.Contains(mine, l => l.AtS < 228.9);
        Assert.All(mine.Where(l => l.AtS < 228.9), l => Assert.False(l.Caution));
        Assert.Contains(mine, l => l.AtS > 229.1);
        Assert.All(mine.Where(l => l.AtS > 229.1), l => Assert.True(l.Caution));
    }

    /// <summary>Charlotte 12-10 (`pace_car_parked`): no caution bits, and the pace car parked at pit exit ("approaching pits", off pit
    /// road) from 203 s: not out on track, so no caution. His crossings after the green (185.4 s) are all green.</summary>
    [Fact]
    public void APaceCarParkedAtPitExitIsNoCaution()
    {
        RaceLog log = Read("pace_car_parked");
        int me = log.Events[0].MyCarIdx;
        List<LapLineRow> racing = [.. log.LapLines.Where(l => l.CarIdx == me && l.AtS > 204)];
        Assert.NotEmpty(racing);
        Assert.All(racing, l => Assert.False(l.Caution));
    }

    /// <summary>A green minute at Motegi 01-01 (`motegi_green_minute`, 2000 to 2060 s of the 160 min race): his own frames give the
    /// section marks, the ends of his flat-out runs (3) and where he braked (9).</summary>
    [Fact]
    public void HisFramesMarkTheSections()
    {
        RaceLog log = Read("motegi_green_minute");
        Assert.Equal((3, 9), (log.SectionMarks.Sum(m => m.Ends), log.SectionMarks.Sum(m => m.Brakes)));
    }

    /// <summary>Michigan ARCA 12-26 (`michigan_incidents_unposted`): his 4x at 680.1 s on lap 13, with where on the lap.</summary>
    [Fact]
    public void HisIncidentsAreRowsWithTheirLap()
    {
        IncidentRow row = Assert.Single(Read("michigan_incidents_unposted").Incidents);
        Assert.Equal((13, 4, 6), (row.Lap, row.Added, row.Total));
        Assert.InRange(row.AtS, 679.9, 680.3);
        Assert.InRange(row.LapPct, 0, 1);
    }
}
