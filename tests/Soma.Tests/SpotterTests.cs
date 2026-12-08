namespace Soma.Tests;

public class SpotterTests
{
    /// <summary>Feeds (time, state) steps at 10 Hz between changes; returns (time, call) pairs.</summary>
    private static List<(double Time, SpotterCall Call)> Run(params (double Until, CarLeftRight State)[] steps)
    {
        var spotter = new Spotter();
        var calls = new List<(double, SpotterCall)>();
        double time = 0;
        foreach ((double until, CarLeftRight state) in steps)
        {
            for (; time < until - 1e-9; time = Math.Round(time + 0.1, 6))
            {
                if (spotter.Update(state, time) is { } call)
                {
                    calls.Add((time, call));
                }
            }
        }
        return calls;
    }

    private static SpotterCall[] Calls(List<(double Time, SpotterCall Call)> calls) => [.. calls.Select(c => c.Call)];

    [Fact]
    public void OverlapThenClear()
    {
        var calls = Run((1, CarLeftRight.Clear), (2, CarLeftRight.CarLeft), (3, CarLeftRight.Clear));
        Assert.Equal([SpotterCall.CarLeft, SpotterCall.Clear], Calls(calls));
        Assert.Equal(2.3, calls[1].Time, 1e-6); // after the 0.3 s hold
    }

    [Fact]
    public void ShortClearIsNotACall()
    {
        var calls = Run((1, CarLeftRight.CarRight), (1.2, CarLeftRight.Clear), (2, CarLeftRight.CarRight), (3, CarLeftRight.Clear));
        Assert.Equal([SpotterCall.CarRight, SpotterCall.Clear], Calls(calls));
    }

    [Fact]
    public void ThreeWideThenOneSideClears()
    {
        var calls = Run((1, CarLeftRight.CarLeft), (2, CarLeftRight.CarLeftRight), (3, CarLeftRight.CarRight), (4, CarLeftRight.Clear));
        Assert.Equal([SpotterCall.CarLeft, SpotterCall.ThreeWide, SpotterCall.ClearLeft, SpotterCall.Clear], Calls(calls));
    }

    [Fact]
    public void TwoCarsCalled()
    {
        var calls = Run((1, CarLeftRight.TwoCarsLeft), (2, CarLeftRight.CarLeft), (3, CarLeftRight.TwoCarsRight));
        Assert.Equal([SpotterCall.TwoLeft, SpotterCall.CarLeft, SpotterCall.TwoRight], Calls(calls));
    }

    [Fact]
    public void StillThereRepeats()
    {
        var calls = Run((9, CarLeftRight.CarLeft));
        Assert.Equal([SpotterCall.CarLeft, SpotterCall.StillThere, SpotterCall.StillThere], Calls(calls));
        Assert.Equal(4.0, calls[1].Time, 1e-6);
        Assert.Equal(8.0, calls[2].Time, 1e-6);
    }

    [Fact]
    public void StillThereOffWhenIntervalIsZero()
    {
        var spotter = new Spotter { StillThereIntervalS = 0 };
        Assert.Equal(SpotterCall.CarLeft, spotter.Update(CarLeftRight.CarLeft, 0));
        Assert.Null(spotter.Update(CarLeftRight.CarLeft, 30));
    }

    [Fact]
    public void OffIsSilentAndForgetsTheOverlap()
    {
        var calls = Run((1, CarLeftRight.CarLeft), (2, CarLeftRight.Off), (3, CarLeftRight.Clear));
        Assert.Equal([SpotterCall.CarLeft], Calls(calls));
    }

    [Fact]
    public void OffTrackIsSilent()
    {
        var spotter = new Spotter();
        Assert.Null(spotter.Update(CarLeftRight.CarRight, 66.1, onTrack: false));
        Assert.Null(spotter.Update(CarLeftRight.CarRight, 91.7, onTrack: false));
    }

    [Fact]
    public void NewSessionResets()
    {
        var spotter = new Spotter();
        Assert.Equal(SpotterCall.CarLeft, spotter.Update(CarLeftRight.CarLeft, 500));
        // Session time starts over: the same overlap is a fresh call.
        Assert.Equal(SpotterCall.CarLeft, spotter.Update(CarLeftRight.CarLeft, 1));
    }

    [Fact]
    public void RollingStartCalls()
    {
        // rolling_start: car left 95.77-99.87, 100.87-101.97, 104.57-104.87, 105.48-115.78 s
        var spotter = new Spotter();
        var calls = new List<(double, SpotterCall)>();
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            if (spotter.Update((CarLeftRight)frame.CarLeftRight, frame.SessionTime, frame.IsOnTrack) is { } call)
            {
                calls.Add((Math.Round(frame.SessionTime, 2), call));
            }
        }
        (double, SpotterCall)[] expected =
        [
            (95.77, SpotterCall.CarLeft), (99.77, SpotterCall.StillThere), (100.17, SpotterCall.Clear),
            (100.87, SpotterCall.CarLeft), (102.27, SpotterCall.Clear),
            (104.57, SpotterCall.CarLeft), (105.17, SpotterCall.Clear),
            (105.48, SpotterCall.CarLeft), (109.48, SpotterCall.StillThere), (113.48, SpotterCall.StillThere),
            (116.08, SpotterCall.Clear),
        ];
        Assert.Equal(expected, calls);
    }
}
