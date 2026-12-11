using Soma.App;

namespace Soma.Tests;

/// <summary>Call windows (Chris, 12-10): where on the lap he is calm enough for a radio call. Calm = off the
/// brake, and turning under 2 °/s, or flat out and turning under the setting (his rule A, 14 °/s).</summary>
public class StraightTests
{
    private const int N = StraightBins.Bins;

    private static int[] Fill(int value) => Enumerable.Repeat(value, N).ToArray();

    private static int[] CalmAt(params (int From, int To)[] ranges)
    {
        int[] calm = new int[N];
        foreach ((int from, int to) in ranges)
        {
            for (int b = from; b <= to; b++)
            {
                calm[b] = 10;
            }
        }
        return calm;
    }

    private static List<StraightWindow> Find(int[] calm) =>
        StraightWindows.Find(Fill(10), calm, StraightWindows.DefaultMinShare, StraightWindows.DefaultJoinBins);

    [Fact]
    public void AShortGapIsJoinedALongOneIsNot()
    {
        // 50..52 is a twitch (3 stretches, under 1% of the lap); 100..199 is a corner.
        List<StraightWindow> windows = Find(CalmAt((0, 49), (53, 99), (200, 299)));
        Assert.Equal([new StraightWindow(0, 0.25), new StraightWindow(0.5, 0.75)], windows);
    }

    [Fact]
    public void AWindowAcrossTheLineIsOne()
    {
        StraightWindow window = Assert.Single(Find(CalmAt((380, 399), (0, 19))));
        Assert.Equal(new StraightWindow(0.95, 0.05), window);
        Assert.Equal(0.1, window.Length, 9);
    }

    [Fact]
    public void AShortGapAsTheOnlyBreakOpensTheWholeLap()
    {
        Assert.Equal([new StraightWindow(0, 1)], Find(CalmAt((0, 389), (392, 399))));
    }

    [Fact]
    public void CalmOnHalfHisLapsIsEnoughAndUnseenIsNever()
    {
        int[] laps = Fill(4);
        int[] calm = new int[N];
        for (int b = 0; b < 100; b++)
        {
            (laps[b], calm[b]) = (4, 2); // half
        }
        for (int b = 100; b < 200; b++)
        {
            (laps[b], calm[b]) = (0, 0); // never driven cleanly
        }
        Assert.Equal([new StraightWindow(0, 0.25)], StraightWindows.Find(laps, calm, 0.5, 4));
        Assert.Empty(StraightWindows.Find(Fill(0), Fill(0), 0.5, 4));
    }

    /// <summary>His car once round, 2 frames per stretch, from <paramref name="from"/> to the line.</summary>
    private static void Drive(StraightBins bins, Func<double, PlayerTick> at, double from = 0)
    {
        for (int i = (int)(from * 2 * N); i < 2 * N; i++)
        {
            bins.Add(at((double)i / (2 * N)));
        }
    }

    private static double Rad(double degS) => degS * Math.PI / 180;

    /// <summary>Quarter by quarter: straight at part throttle; a flat-out 11 °/s bend; the same bend lifting;
    /// a braking zone.</summary>
    private static PlayerTick Lap(double pct, bool pit = false, int incidents = 0) => pct switch
    {
        < 0.25 => new(pct, Rad(1), 0, 0.5, 50, pit, false, incidents),
        < 0.5 => new(pct, Rad(11), 0, 1, 60, pit, false, incidents),
        < 0.75 => new(pct, Rad(11), 0, 0.6, 50, pit, false, incidents),
        _ => new(pct, Rad(0), 0.8, 0, 40, pit, false, incidents),
    };

    [Fact]
    public void OnlyWholeCleanLapsCount()
    {
        var bins = new StraightBins();
        Drive(bins, p => Lap(p), from: 0.5); // joined mid-lap: not from the line
        Drive(bins, p => Lap(p));
        Drive(bins, p => Lap(p, pit: p is > 0.9)); // pit lane at the end
        Drive(bins, p => Lap(p, incidents: p > 0.6 ? 1 : 0)); // an incident
        Drive(bins, p => Lap(p, incidents: 1));
        bins.Add(Lap(0, incidents: 1)); // the line, closing the last lap
        Assert.Equal(2, bins.CleanLaps);
    }

    [Fact]
    public void AFlatOutBendIsCalmUnderItsLimitALiftOrTheBrakeNeverIs()
    {
        var bins = new StraightBins();
        for (int lap = 0; lap < 3; lap++)
        {
            Drive(bins, p => Lap(p));
        }
        bins.Add(Lap(0));
        Dictionary<int, TrackBinRow> rows = bins.Rows(1, 2).ToDictionary(r => r.Bin);
        // Limits counted: 10, 12, 13, 14, 15, 17 °/s. 2 clean laps: the first frame isn't a crossing, so lap 1
        // isn't known to have started at the line.
        Assert.Equal([2, 2, 2, 2, 2, 2], rows[50].Calm);  // turning 1 °/s: calm at any throttle
        Assert.Equal([0, 2, 2, 2, 2, 2], rows[150].Calm); // 11 °/s flat out: calm from 12 up
        Assert.Equal([0, 0, 0, 0, 0, 0], rows[250].Calm); // 11 °/s lifting
        Assert.Equal([0, 0, 0, 0, 0, 0], rows[350].Calm); // braking
        Assert.Equal(2, rows[50].Laps);
    }

    [Fact]
    public void StraightsAddUpEveryRecordingAtTheTrack()
    {
        string path = Path.Combine(Path.GetTempPath(), $"soma-racedb-{Guid.NewGuid():N}.db");
        try
        {
            using var db = new RaceDb(path);
            db.Import("rec-a", Log(523, calm: 2));
            db.Import("rec-b", Log(523, calm: 0)); // 2 of 4 laps calm: still half
            db.Import("rec-c", Log(191, calm: 2, all: true)); // another track: not counted
            Assert.Equal([new StraightWindow(0, 0.25)], db.Straights(523, 14));
            Assert.Equal(13, StraightBins.FlatLimitsDegS[RaceDb.NearestLimit(13.4)]);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    /// <summary>One recording at <paramref name="trackId"/>: 2 clean laps per stretch, the first quarter
    /// (or all of it) calm on <paramref name="calm"/> of them at every limit.</summary>
    private static RaceLog Log(int trackId, int calm, bool all = false)
    {
        var log = new RaceLog();
        log.Events.Add(new EventRow(7, 0, 0, trackId, "T", "", "Road", 1000, "Car", 1, 0, 100, "", "rec"));
        for (int b = 0; b < N; b++)
        {
            int c = all || b < 100 ? calm : 0;
            log.TrackBins.Add(new TrackBinRow(7, 2, b, 2, [c, c, c, c, c, c]));
        }
        return log;
    }
}

/// <summary>Learned live (12-10, his): with nothing recorded at the track, the windows come from this run's laps.</summary>
public class LiveTrackTests
{
    [Fact]
    public void ANewTrackGetsWindowsFromThisRunsCleanLaps()
    {
        var pipeline = new Pipeline(new Player(new PlayerConstants([])), null, (_, _) => { }, (_, _) => { },
            recordedBins: (_, _) => (new int[StraightBins.Bins], new int[StraightBins.Bins]));
        foreach (Frame frame in Recordings.Loader("went_off").Frames())
        {
            pipeline.Handle(frame);
        }
        CallWindowsNow now = pipeline.CallWindows;
        Assert.NotEqual(0, now.TrackId);
        Assert.NotEmpty(now.Windows);
    }
}
