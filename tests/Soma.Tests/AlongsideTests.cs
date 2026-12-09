using Soma.App;

namespace Soma.Tests;

/// <summary>Chris, 12-08: no spotter on the run to turn 1. iRacing said clear for ~12 s after green
/// in every road start while a car sat 0-2 m alongside (race 1: 121.9 to 128.9 s). Soma sees a car
/// level with him from lap distance and calls "Car alongside": no side ("I can guess the side").</summary>
public class AlongsideTests
{
    [Fact]
    public void ACarLevelWithHimIsSeenWhileIRacingSaysClear()
    {
        List<Frame> frames = [.. Recordings.Frames("start_alongside").Where(f => f.SessionTime is > 122.5 and < 126.5)];
        Assert.NotEmpty(frames);
        Assert.All(frames, f => Assert.Equal((int)CarLeftRight.Clear, f.CarLeftRight));
        Assert.All(frames, f => Assert.True(Proximity.CarLevel(f), $"no car level at {f.SessionTime}"));
    }

    [Fact]
    public void TheSpotterCallsCarAlongsideThenClear()
    {
        var spotter = new Spotter { StillThereIntervalS = 0 };
        Assert.Equal(SpotterCall.CarAlongside, spotter.Update(CarLeftRight.Clear, 1.0, carLevel: true));
        Assert.Null(spotter.Update(CarLeftRight.Clear, 1.1, carLevel: true));
        Assert.Equal(SpotterCall.CarLeft, spotter.Update(CarLeftRight.CarLeft, 1.2, carLevel: true)); // iRacing's side, once it has it
        Assert.Null(spotter.Update(CarLeftRight.Clear, 1.3, carLevel: false));
        Assert.Equal(SpotterCall.Clear, spotter.Update(CarLeftRight.Clear, 1.6, carLevel: false));
    }

    [Fact]
    public void OnlyFromGreenUntilIRacingsOwnSpotterWorks()
    {
        // Race 1: green 118.08 s; iRacing's first overlap (car left) 129.08 s. Mid-race it knows the
        // sideways distance Soma doesn't (12-08: a lapped car swept past 999.6 s, iRacing rightly clear).
        var window = new StartWindow();
        var open = new List<double>();
        foreach (Frame frame in Recordings.Frames("start_alongside"))
        {
            if (window.Update(frame))
            {
                open.Add(frame.SessionTime);
            }
        }
        Assert.InRange(open[0], 118.0, 118.2);
        Assert.InRange(open[^1], 128.8, 129.1);
    }

    [Fact]
    public void TheWindowClosesAfterThirtySecondsAnyway() =>
        Assert.Equal(StartWindow.MaxS, 30.0);

    [Fact]
    public void RaceOneStartGetsTheCall()
    {
        List<string> lines = Transcript.Of(Path.Combine(Recordings.Root, "start_alongside"), Program.Constants);
        Assert.Contains(lines, l => l.Contains("spotter   Car alongside", StringComparison.Ordinal));
    }
}
