namespace Soma.Tests;

/// <summary>Who counts as a car level with him (<see cref="Proximity.CarLevel"/>, 12-08), the rule behind "Car alongside" in a
/// start's first seconds. 12-28, from the mutation run (33% caught): the one test from a recording showed a level car seen, and
/// nothing showed one that isn't level, or shouldn't count, staying unseen. A frame of the 12-08 start (`start_alongside`),
/// with the cars set where each case needs them. Stryker after: 41 of 42 caught (5 null checks ignored besides); left, the exact 2.000 m
/// (never two cars' real gap in floating point).</summary>
public class CarLevelTests
{
    private static readonly Frame Start = Recordings.Frames("start_alongside").First(f => f.SessionTime > 124);

    private static double TrackM => Start.Info.Weekend.TrackLengthM;

    /// <summary>A car on the lap (fraction of it), what it's on, and whether it's on pit road.</summary>
    private sealed record Spot(double Pct, TrackSurface Surface = TrackSurface.OnTrack, bool InPits = false);

    /// <summary>The start's frame with only these cars, him the one at <paramref name="me"/>.</summary>
    private static Frame Cars(int me, params Spot[] cars) => Start with
    {
        PlayerCarIdx = me,
        CarIdxLapDistPct = [.. cars.Select(c => c.Pct)],
        CarIdxTrackSurface = [.. cars.Select(c => (int)c.Surface)],
        CarIdxOnPitRoad = [.. cars.Select(c => c.InPits)],
    };

    /// <summary>Halfway round the lap, plus <paramref name="metres"/> along the track.</summary>
    private static double Mid(double metres) => 0.5 + (metres / TrackM);

    /// <summary>At the line, plus <paramref name="metres"/>: past it is just over 0, short of it just under 1.</summary>
    private static double Line(double metres) => (((metres / TrackM) % 1) + 1) % 1;

    [Fact]
    public void TheStartIsLongEnoughToMeasure() => Assert.InRange(TrackM, 1000, 10000);

    /// <summary>Centres within 2 m along the track: beside him. Past it, a car in line (4.5 m: nose to tail, 12-08's MX-5s).</summary>
    [Theory]
    [InlineData(1.9, true)]
    [InlineData(-1.9, true)]
    [InlineData(0, true)]
    [InlineData(2.1, false)]
    [InlineData(-2.1, false)]
    [InlineData(4.5, false)]
    [InlineData(-4.5, false)]
    public void LevelIsWithinTwoMetres(double metres, bool level) =>
        Assert.Equal(level, Proximity.CarLevel(Cars(0, new Spot(Mid(0)), new Spot(Mid(metres)))));

    [Fact]
    public void HeCanBeAnyCar() =>
        Assert.True(Proximity.CarLevel(Cars(2, new Spot(Mid(100)), new Spot(Mid(1)), new Spot(Mid(0)))));

    /// <summary>At the line one car reads just under 1 and the other just over 0: still a metre apart.</summary>
    [Fact]
    public void LevelAcrossTheLine()
    {
        Assert.True(Proximity.CarLevel(Cars(0, new Spot(0), new Spot(Line(-1)))));
        Assert.True(Proximity.CarLevel(Cars(0, new Spot(Line(-0.5)), new Spot(0))));
        Assert.False(Proximity.CarLevel(Cars(0, new Spot(Line(-1.5)), new Spot(Line(1.5)))));
    }

    /// <summary>Only cars physically beside him on the track: not in the pit lane beside the straight, not off it, not gone.</summary>
    [Fact]
    public void CarsNotOnTheTrackDontCount()
    {
        Assert.False(Proximity.CarLevel(Cars(0, new Spot(Mid(0)), new Spot(Mid(1), InPits: true))));
        Assert.False(Proximity.CarLevel(Cars(0, new Spot(Mid(0)), new Spot(Mid(1), TrackSurface.OffTrack))));
        Assert.False(Proximity.CarLevel(Cars(0, new Spot(Mid(0)), new Spot(Mid(1), TrackSurface.ApproachingPits))));
        Assert.False(Proximity.CarLevel(Cars(0, new Spot(Mid(0)), new Spot(-1, TrackSurface.NotInWorld))));
    }

    /// <summary>A car not on the track beside him doesn't hide one that is.</summary>
    [Fact]
    public void ALevelCarBehindOneThatDoesntCount() =>
        Assert.True(Proximity.CarLevel(Cars(0, new Spot(Mid(0)), new Spot(Mid(1), InPits: true), new Spot(Mid(-1)))));

    [Fact]
    public void NotWhileHeIsInThePitsOrGone()
    {
        Assert.False(Proximity.CarLevel(Cars(0, new Spot(Mid(0), InPits: true), new Spot(Mid(1)))));
        Assert.False(Proximity.CarLevel(Cars(0, new Spot(-1, TrackSurface.NotInWorld), new Spot(Mid(1)))));
    }

    /// <summary>Data that can't place him says no car: no track length, his car not in the frame.</summary>
    [Fact]
    public void NothingToMeasureFromIsNoCar()
    {
        Frame frame = Cars(0, new Spot(Mid(0)), new Spot(Mid(1)));
        Assert.False(Proximity.CarLevel(frame with { Info = frame.Info with { Weekend = frame.Info.Weekend with { TrackLengthM = 0 } } }));
        Assert.False(Proximity.CarLevel(frame with { PlayerCarIdx = 2 }));
        Assert.False(Proximity.CarLevel(frame with { PlayerCarIdx = -1 }));
    }

    /// <summary>Lists of different lengths: no pit road reported means nobody's on it; a car with no surface isn't looked at; a
    /// surface with no car is skipped.</summary>
    [Fact]
    public void ShortListsAreReadSafely()
    {
        Frame frame = Cars(0, new Spot(Mid(0)), new Spot(Mid(1)));
        Assert.True(Proximity.CarLevel(frame with { CarIdxOnPitRoad = [] }));
        Assert.False(Proximity.CarLevel(frame with { CarIdxTrackSurface = [(int)TrackSurface.OnTrack] }));
        Frame apart = Cars(0, new Spot(Mid(0)), new Spot(Mid(100)));
        Assert.False(Proximity.CarLevel(apart with { CarIdxTrackSurface = [.. apart.CarIdxTrackSurface, (int)TrackSurface.OnTrack] }));
    }

    [Fact]
    public void NoFrameIsAnError() => Assert.Throws<ArgumentNullException>(() => Proximity.CarLevel(null!));
}
