using Soma.App;

namespace Soma.Tests;

/// <summary>The data behind each briefing row (his ask, 12-11), on cases worked by hand.</summary>
public class BriefingEvidenceTests
{
    /// <summary>Tsukuba 12-08, his race: 27.50 L at the start, 26.7935 at the line after lap 1, a green lap the
    /// median of 0.6490, 0.6379, 0.6458, 0.6470, 0.6415 = 0.6458. (27.5 − 26.7935 − 0.6458) ÷ 0.6458 = 0.0607 ÷ 0.6458
    /// = 0.0940 laps: what the briefing showed as 0.1.</summary>
    [Fact]
    public void BeforeGreenWorkedOut()
    {
        var green = new GreenFuel(27.5, 26.7935, 0.6458, [0.6490, 0.6379, 0.6458, 0.6470, 0.6415]);
        Assert.Equal(0.0940, green.Laps, 4);
        BriefingFacts facts = Facts([Race(green)]);

        List<string> lines = BriefingEvidence.BeforeGreen(facts);

        Assert.Contains(lines, l => l.StartsWith("12-08 17:42: started 27.50 L, 26.79 L at the line after lap 1", StringComparison.Ordinal)
            && l.EndsWith("(27.50 − 26.79 − 0.646) ÷ 0.646 = 0.09 laps", StringComparison.Ordinal));
        Assert.Equal("Median 0.09 laps.", lines[^1]);
    }

    [Fact]
    public void WhenFromTheRecordingName()
    {
        Assert.Equal("12-08 17:42 Race", BriefingData.When("20261208-174230", "Race"));
        Assert.Equal("12-08 17:42", BriefingData.When("20261208-174230", ""));
        Assert.Equal("odd-name", BriefingData.When("odd-name", ""));
    }

    /// <summary>Pit lane at 24.0 s, this car into the box 1.8 s and launch 2.1 s: a stop 24.0 + 1.8 + 2.1 = 27.9 s. With
    /// no stop of this car's, no total (his rule, 12-11: no other car's data; it used a fixed 3.9 s before).</summary>
    [Fact]
    public void PitStopUsesThisCarsBoxOnly()
    {
        List<Point> lane = [new("12-08 17:42 Race", 10, 24.0)];
        BriefingFacts measured = Facts([], lane) with { Box = [("12-08 17:42 Race, lap 10", 1.8, 2.1)] };
        BriefingFacts unmeasured = Facts([], lane);

        string with = Assert.Single(BriefingRows.Checklist(measured), r => r.What == "Pit lane").Value;
        string without = Assert.Single(BriefingRows.Checklist(unmeasured), r => r.What == "Pit lane").Value;

        Assert.Equal("Drive-through 24.0 s · a stop 27.9 s + the fill", with);
        Assert.Equal("Drive-through 24.0 s · box in and out not measured for this car", without);
    }

    /// <summary>100 stops: the rule line, 100 stops, the median and the box line are 103 lines; capped at 80, the last
    /// one says how many more (103 − 79 = 24).</summary>
    [Fact]
    public void EvidenceIsCapped()
    {
        List<Point> lane = [.. Enumerable.Range(1, 100).Select(i => new Point("12-08 17:42 Race", i, 24.0))];

        List<string> lines = BriefingEvidence.PitLane(Facts([], lane));

        Assert.Equal(BriefingEvidence.MaxLines, lines.Count);
        Assert.Equal("… and 24 more", lines[^1]);
    }

    private static RaceStats Race(GreenFuel green) =>
        new(new DbRace("20261208-174230", 2, 0, green.StartL, null, 1200, 3, 12, 10.0, "Road", 2045), null, null, null, green.Laps)
        {
            Green = green,
        };

    private static BriefingFacts Facts(List<RaceStats> here, List<Point>? lane = null) =>
        new(new MyLaps([], []), here, here, lane ?? [], 0, "road", SpotsSet: false);
}
