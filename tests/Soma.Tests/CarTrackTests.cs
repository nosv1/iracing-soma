using System.Text.Json;

namespace Soma.Tests;

/// <summary>One car through a session as races.db reads it (01-02, mutation testing's holes: run alone, 39 %; its tests were the
/// goldens, which Stryker can't run). A 5 km lap, 50 m/s on track (a 100 s lap, 0.01 of the lap a second), 20 m/s on pit road
/// (the limit), frames every 0.1 s unless said.</summary>
public class CarTrackTests
{
    private const double LengthM = 5000;

    /// <summary>The car: <c>pos</c> is laps from the line (0.9 is 90 % into the grid lap), the lap count iRacing gives with it.</summary>
    private sealed class Drive(double startPos)
    {
        private double _pos = startPos;

        public CarTrack Track { get; } = new(1, 2, 5, LineGrid.For(LengthM));
        public double T { get; private set; }
        public uint Flags { get; set; }

        /// <summary>iRacing's estimated-time clock for the car (CarIdxEstTime), seconds; -1 none.</summary>
        public double EstS { get; set; } = -1;

        public void Run(double seconds, double mps, bool pit = false, TrackSurface surface = TrackSurface.OnTrack, bool caution = false,
            double lastLapS = -1, double dt = 0.1)
        {
            int frames = (int)Math.Round(seconds / dt);
            for (int i = 0; i < frames; i++)
            {
                T += dt;
                _pos += mps * dt / LengthM;
                Frame(pit, surface, caution, lastLapS);
            }
        }

        /// <summary>One frame <paramref name="metres"/> back (an overshot box pushed back), still on pit road.</summary>
        public void Back(double metres)
        {
            T += 0.1;
            _pos -= metres / LengthM;
            Frame(pit: true, TrackSurface.InPitStall, caution: false, lastLapS: -1);
        }

        /// <summary>One frame out of the world (-1): a tow or a disconnect.</summary>
        public void Gone()
        {
            T += 0.1;
            Track.Update(new CarTick(-1, -1, 0, false, (int)TrackSurface.NotInWorld, -1, Flags), new TickContext(T, false, LengthM, 20), default);
        }

        private void Frame(bool pit, TrackSurface surface, bool caution, double lastLapS)
        {
            int laps = (int)Math.Floor(_pos) - 1;
            Track.Update(new CarTick(laps, _pos - Math.Floor(_pos), 1, pit, (int)surface, lastLapS, Flags, EstS),
                new TickContext(T, caution, LengthM, PitLimitMps: 20), default);
        }
    }

    /// <summary>Laps from the line crossings, interpolated across the wrap (his formula, 10-16). Frames every 0.3 s: the start line
    /// falls between 0.999 at 9.9 s and 0.002 at 10.2 s, so 10.2 − 0.002 × 0.3 ÷ 0.003 = 10.0; lap 1 crosses at 110.0, 100.0 s. The
    /// grid lap (-1 to 0) times nothing; lap 2, not posted, waits for the end of the session.</summary>
    [Fact]
    public void LapsAreTimedFromTheCrossings()
    {
        var car = new Drive(0.9);
        car.Run(215, 50, dt: 0.3);
        car.Track.Finish(null);
        Assert.Equal([1, 2], car.Track.Laps.Select(l => l.Lap));
        LapRow lap1 = car.Track.Laps[0];
        Assert.Equal(110.0, lap1.CrossedAtS, 6);
        Assert.Equal(100.0, lap1.LapTimeS!.Value, 6);
        Assert.False(lap1.Official);
    }

    /// <summary>iRacing posts its time a second or two after the line: taken when it comes within <see cref="CarTrack.OfficialWaitS"/>,
    /// else the crossings' time stays.</summary>
    [Theory]
    [InlineData(1, true, 99.95)]
    [InlineData(9, false, 100.0)]
    public void IRacingsTimeIfItComesInTime(double postedAfterS, bool official, double lapS)
    {
        var car = new Drive(0.9);
        car.Run(110.05, 50);
        car.Run(postedAfterS, 50);
        car.Run(1, 50, lastLapS: 99.95);
        car.Track.Finish(null);
        LapRow lap1 = Assert.Single(car.Track.Laps);
        Assert.Equal((official, lapS), (lap1.Official, Math.Round(lap1.LapTimeS!.Value, 6)));
    }

    /// <summary>A stop driven in from the track: in at 0.9304 (5.1 s), halted in the box at 0.95 (10.1 s), 30 s still, off at 40.1
    /// s, out at 0.991 (50.1 s). Box in: 5.0 s to the halt less 98 m at 20 m/s, 0.1; launch: 10.0 s less 203 m at the limit, −0.15.</summary>
    [Fact]
    public void AStopDrivenInIsTimed()
    {
        StopRow stop = Assert.Single(Stop().Track.Stops);
        Assert.True(stop.FromTrack);
        Assert.False(stop.Caution);
        Assert.Equal(1, stop.Lap);
        Assert.Equal((5.1, 50.1, 45.0, 30.0), (Math.Round(stop.InAtS, 6), Math.Round(stop.OutAtS, 6), Math.Round(stop.LaneS, 6), Math.Round(stop.StoppedS, 6)));
        Assert.Equal((0.9304, 0.991), (Math.Round(stop.InPct, 6), Math.Round(stop.OutPct, 6)));
        Assert.Equal(0.1, stop.BoxInS!.Value, 6);
        Assert.Equal(-0.15, stop.LaunchS!.Value, 6);
        Assert.Null(stop.OutEstS); // out at 0.991: the clock wraps at the line, so not taken
    }

    /// <summary>iRacing's clock at the exit (12-14, as live learning reads it), when the exit isn't at the line: out at 0.441, 44 s.</summary>
    [Fact]
    public void TheExitClockIsTakenOffTheLine()
    {
        var car = new Drive(0.35);
        car.Run(5, 50);
        car.Run(5, 20, pit: true, surface: TrackSurface.ApproachingPits);
        car.Run(10, 0, pit: true, surface: TrackSurface.InPitStall);
        car.Run(5, 20, pit: true, surface: TrackSurface.ApproachingPits);
        car.EstS = 44;
        car.Run(0.1, 50);
        Assert.Equal(44, Assert.Single(car.Track.Stops).OutEstS);
    }

    /// <summary>His own stop is replaced with what only his car reports; only the stop it is, by its time in.</summary>
    [Fact]
    public void HisStopIsReplacedByItsTimeIn()
    {
        CarTrack track = Stop().Track;
        StopRow stop = track.Stops[0];
        track.ReplaceLastStop(stop with { StoppedS = 1 });
        Assert.Equal(1, track.Stops[0].StoppedS);
        Assert.Throws<InvalidOperationException>(() => track.ReplaceLastStop(stop with { InAtS = 99 }));
        Assert.Throws<InvalidOperationException>(() => new Drive(0.5).Track.ReplaceLastStop(stop));
    }

    /// <summary>Each lap says if it had a caution or a stop: lap 2 a caution, lap 3 a stop (10 s down pit road), lap 4 a 2 s blip
    /// onto it (not a pit lap, 12-19).</summary>
    [Fact]
    public void ALapSaysItsCautionAndItsStop()
    {
        var car = new Drive(0.9);
        car.Run(160, 50);
        car.Run(1, 50, caution: true);
        car.Run(59, 50);
        car.Run(10, 20, pit: true, surface: TrackSurface.ApproachingPits);
        car.Run(92, 50);
        car.Run(2, 50, pit: true, surface: TrackSurface.ApproachingPits);
        car.Run(98, 50);
        car.Track.Finish(null);
        Assert.Equal([(1, false, false), (2, true, false), (3, false, true), (4, false, false)],
            car.Track.Laps.Take(4).Select(l => (l.Lap, l.Caution, l.PitRoad)));
    }

    /// <summary>A stop's loss over the pit stretch (12-19, his), here 0.9 across the line to 0.1: a green pass is 1000 m at 50 m/s,
    /// 20 s; the stop lap's is 3 s to pit entry, 5 to the box, 30 stopped, 10 to the exit and 11 to 0.1, 59 s: 39 s lost. Under a
    /// caution it costs places, not time: no loss.</summary>
    [Theory]
    [InlineData(false, 39.0)]
    [InlineData(true, null)]
    public void AStopsLossIsItsPassAgainstTheGreenOnes(bool caution, double? lossS)
    {
        var car = new Drive(0.5);
        car.Run(338, 50);
        car.Run(5, 50);
        car.Run(5, 20, pit: true, surface: TrackSurface.ApproachingPits);
        car.Run(30, 0, pit: true, surface: TrackSurface.InPitStall, caution: caution);
        car.Run(10, 20, pit: true, surface: TrackSurface.ApproachingPits);
        car.Run(25, 50);
        car.Track.Finish(new PitStretch(0.9, 0.1));
        double? loss = Assert.Single(car.Track.Stops).LossS;
        Assert.Equal(lossS.HasValue, loss.HasValue);
        Assert.Equal(lossS ?? 0, loss ?? 0, 1);
    }

    /// <summary>Box in and launch only for one clean halt (12-11): pushed back 2 m (over <see cref="CarTrack.ReverseM"/>), or two
    /// halts (a creep between), neither is timed; the stop itself still is.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void NoBoxTimesForAMissedBox(bool pushedBack, bool twoHalts)
    {
        StopRow stop = Assert.Single(Stop(pushedBack, twoHalts).Track.Stops);
        Assert.Null(stop.BoxInS);
        Assert.Null(stop.LaunchS);
        Assert.Equal(45.0, stop.LaneS, 6);
    }

    /// <summary>A caution during the stop marks it (its loss is places, not lap time).</summary>
    [Fact]
    public void ACautionInTheStopMarksIt() => Assert.True(Assert.Single(Stop(caution: true).Track.Stops).Caution);

    /// <summary>A car that appears in its stall (getting in) didn't drive in: not from the track, no box times.</summary>
    [Fact]
    public void AppearingInTheStallIsNotFromTheTrack()
    {
        var car = new Drive(0.95);
        car.Run(20, 0, pit: true, surface: TrackSurface.InPitStall);
        car.Run(10, 20, pit: true, surface: TrackSurface.ApproachingPits);
        car.Run(1, 50);
        StopRow stop = Assert.Single(car.Track.Stops);
        Assert.False(stop.FromTrack);
        Assert.Null(stop.BoxInS);
    }

    /// <summary>Under <see cref="CarTrack.MinLaneS"/> on pit road is a blip (12-19), and a tow (out of the world) isn't a stop.</summary>
    [Fact]
    public void ABlipOrATowIsNoStop()
    {
        var blip = new Drive(0.5);
        blip.Run(2, 50, pit: true, surface: TrackSurface.ApproachingPits);
        blip.Run(1, 50);
        Assert.Empty(blip.Track.Stops);
        var towed = new Drive(0.93);
        towed.Run(5, 20, pit: true, surface: TrackSurface.ApproachingPits);
        towed.Gone();
        towed.Run(1, 50);
        Assert.Empty(towed.Track.Stops);
    }

    /// <summary>The flags that turned on this frame, not those still on.</summary>
    [Fact]
    public void NewFlagsAreTheOnesThatTurnedOn()
    {
        var car = new Drive(0.5) { Flags = 0b01 };
        car.Run(0.1, 50);
        car.Flags = 0b11;
        car.Run(0.1, 50);
        Assert.Equal(0b10u, car.Track.NewFlags);
        car.Run(0.1, 50);
        Assert.Equal(0u, car.Track.NewFlags);
    }

    /// <summary>His median green lap: laps 2 to 5 at 102, 98, 101 and 97 s (lap 1, 100 s, is a standing start and left out): the
    /// middle two, 98 and 101, 99.5.</summary>
    [Fact]
    public void TheMedianGreenLapLeavesLapOneOut()
    {
        var car = new Drive(0.9);
        car.Run(110, 50);
        foreach (double lapS in new[] { 102.0, 98, 101, 97 })
        {
            car.Run(lapS, LengthM / lapS);
        }
        car.Run(1, 50);
        car.Track.Finish(null);
        Assert.Equal(99.5, car.Track.MedianGreenLapS()!.Value, 2);
    }

    /// <summary>A car read from a frame's arrays: car 1's values; a frame with only the lap count and lap fraction gives the
    /// defaults (no place 0, surface and times -1, no flags); without either of those, nothing.</summary>
    [Fact]
    public void ACarIsReadFromTheFramesArrays()
    {
        using var full = JsonDocument.Parse("""
            {"CarIdxLapCompleted":[0,7],"CarIdxLapDistPct":[0,0.25],"CarIdxPosition":[0,4],"CarIdxOnPitRoad":[false,true],
             "CarIdxTrackSurface":[0,2],"CarIdxLastLapTime":[0,101.5],"CarIdxSessionFlags":[0,4294967295],"CarIdxEstTime":[0,25.5]}
            """);
        Assert.Equal(new CarTick(7, 0.25, 4, true, 2, 101.5, uint.MaxValue, 25.5), CarTrack.Read(full.RootElement, 1));
        using var bare = JsonDocument.Parse("""{"CarIdxLapCompleted":[7],"CarIdxLapDistPct":[0.25]}""");
        Assert.Equal(new CarTick(7, 0.25, 0, false, -1, -1, 0, -1), CarTrack.Read(bare.RootElement, 0));
        using var none = JsonDocument.Parse("""{"CarIdxLapCompleted":[7]}""");
        Assert.Null(CarTrack.Read(none.RootElement, 0));
    }

    /// <summary><see cref="AStopDrivenInIsTimed"/>'s stop, pushed back 2 m in the box or with a creep between two halts.</summary>
    private static Drive Stop(bool pushedBack = false, bool twoHalts = false, bool caution = false)
    {
        var car = new Drive(0.88);
        car.Run(5, 50);
        car.Run(5, 20, pit: true, surface: TrackSurface.ApproachingPits);
        if (pushedBack)
        {
            car.Run(14.9, 0, pit: true, surface: TrackSurface.InPitStall);
            car.Back(2);
            car.Run(15, 0, pit: true, surface: TrackSurface.InPitStall, caution: caution);
        }
        else if (twoHalts)
        {
            car.Run(14, 0, pit: true, surface: TrackSurface.InPitStall);
            car.Run(1, 2, pit: true, surface: TrackSurface.InPitStall);
            car.Run(15, 0, pit: true, surface: TrackSurface.InPitStall, caution: caution);
        }
        else
        {
            car.Run(30, 0, pit: true, surface: TrackSurface.InPitStall, caution: caution);
        }
        car.Run(10, 20, pit: true, surface: TrackSurface.ApproachingPits);
        car.Run(1, 50);
        return car;
    }
}
