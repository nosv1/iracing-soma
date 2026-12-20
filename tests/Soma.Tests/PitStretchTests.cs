namespace Soma.Tests;

/// <summary>Pit loss over the pit stretch (his, 12-19: "based on the last braking point before the pit lane and the first
/// braking point after the pit lane, not the whole lap").</summary>
public class PitStretchTests
{
    /// <summary>A 5 km track: 200 lines 25 m apart, a line every 0.5 % of the lap.</summary>
    private static readonly LineGrid Grid = LineGrid.For(5000);

    private static PlayerTick Brake(double pct, double brake, bool pit = false) => new(pct, 0, brake, 0, 50, pit, false, 0);

    /// <summary>Braked at 0.92 and 0.09 on three laps (Ricard: T15 before pit entry 0.93; T1 after pit exit 0.05), and once
    /// at 0.30: the stretch is 0.92 to 0.09, and a single use isn't a braking point.</summary>
    [Fact]
    public void StretchIsTheBrakingPointsEitherSideOfPitRoad()
    {
        var points = new BrakePoints(Grid);
        for (int lap = 0; lap < 3; lap++)
        {
            foreach (double pct in new[] { 0.09, 0.50, 0.92 })
            {
                points.Add(Brake(pct - 0.01, 0));
                points.Add(Brake(pct, 0.8));
            }
        }
        Assert.Equal(new PitStretch(0.92, 0.09), points.Stretch(0.931, 0.048));
        Assert.Equal(new PitStretch(0.50, 0.09), points.Stretch(0.70, 0.06)); // 0.92 is past the entry: 0.50 is the last before
    }

    /// <summary>No braking point within half a lap: pit road's own ends.</summary>
    [Fact]
    public void NoBrakingPointsUsesPitRoad() =>
        Assert.Equal(new PitStretch(0.93, 0.05), new BrakePoints(Grid).Stretch(0.931, 0.048));

    /// <summary>The Glen 12-15: T1's braking point (0.040) is just inside pit exit (0.041); the stretch must hold all of pit
    /// road, so it ends at the next braking point after the exit.</summary>
    [Fact]
    public void ABrakingPointInsidePitRoadIsPassed()
    {
        var points = new BrakePoints(Grid);
        for (int lap = 0; lap < 3; lap++)
        {
            foreach (double pct in new[] { 0.04, 0.30, 0.94 })
            {
                points.Add(Brake(pct - 0.01, 0));
                points.Add(Brake(pct, 0.8));
            }
        }
        Assert.Equal(new PitStretch(0.94, 0.30), points.Stretch(0.9536, 0.0410));
    }

    /// <summary>A brake held through pit road isn't a braking point; one in the pits isn't counted.</summary>
    [Fact]
    public void BrakingOnPitRoadIsNotCounted()
    {
        var points = new BrakePoints(Grid);
        for (int i = 0; i < 3; i++)
        {
            points.Add(Brake(0.94, 0, pit: true));
            points.Add(Brake(0.95, 0.8, pit: true));
        }
        Assert.Equal(new PitStretch(0.93, 0.05), points.Stretch(0.931, 0.048));
    }

    /// <summary>Lines crossed between frames are timed by interpolation, across the start line too; a tow (a jump) or a
    /// step back records nothing.</summary>
    [Fact]
    public void PassesAreTimedAcrossTheLine()
    {
        var lines = new TimingLines(Grid);
        for (int t = 0; t <= 300; t++)
        {
            lines.Update(t % 100 / 100.0, t, caution: false, onPitRoad: false); // 100 s laps
        }
        var passes = lines.Passes(Grid.LineAt(0.92), Grid.LineAt(0.09));
        Assert.Equal(2, passes.Count);
        Assert.All(passes, p => Assert.Equal(17, p.ToT - p.FromT, 3));

        lines.Update(0.10, 301, caution: false, onPitRoad: false);
        lines.Update(0.60, 302, caution: false, onPitRoad: false); // a reset: nothing crossed
        lines.Update(0.59, 303, caution: false, onPitRoad: false); // backwards: nothing
        Assert.Equal(2, lines.Passes(Grid.LineAt(0.92), Grid.LineAt(0.09)).Count);
    }

    /// <summary>A pass that touched pit road or a caution says so (left out of the usual pass).</summary>
    [Fact]
    public void PassesCarryPitAndCaution()
    {
        var lines = new TimingLines(Grid);
        for (int t = 85; t <= 115; t++)
        {
            lines.Update(t % 100 / 100.0, t, caution: false, onPitRoad: t is > 95 and < 105);
        }
        var pass = Assert.Single(lines.Passes(Grid.LineAt(0.92), Grid.LineAt(0.09)));
        Assert.True(pass.Pit);
        Assert.False(pass.Caution);
    }
}
