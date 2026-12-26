using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>The race briefing on his races.db (this PC only, like the golden transcripts; gitignored). SOMA_RACEDB
/// points it at another; else history/races.db at the repo root; read from a copy. Prints the briefing for reading.</summary>
public class BriefingDbTests(ITestOutputHelper output)
{
    private static string? DbPath => Recordings.RaceDb();

    /// <summary>Langley Mini Stock (track 201, car 191), 35 laps: about 7.6 L, no stop (12-11, worked by hand).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void LangleyMiniStock()
    {
        if (DbPath is not { } path || !File.Exists(path))
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        var source = new BriefingSource(path);
        BriefingReport report = source.Report(new BriefingAsk(201, 191, null, null), new SomaSettings());
        foreach (BriefingRow row in report.Plan.Concat(report.Rows))
        {
            output.WriteLine($"{row.Status,-8} {row.What}: {row.Value} [{row.Source}]");
        }
        output.WriteLine($"{report.Head}");
        Assert.Equal(35, report.Head.RaceLaps);
        Assert.InRange(report.Head.BestLapS!.Value, 16, report.TypicalLapS!.Value);
        Assert.Null(report.Head.Safety); // nothing loaded
        output.WriteLine($"quali {report.QualiLaps} laps: {report.QualiFuel?.Value} [{report.QualiFuel?.Source}]");
        Assert.Equal(2, report.QualiLaps);
        Assert.Equal(35, report.Laps);
        BriefingRow fuel = Assert.Single(report.Plan, r => r.What == "Fuel to take");
        Assert.StartsWith("7.", fuel.Value, StringComparison.Ordinal);
    }

    /// <summary>Tsukuba, Formula Lights (track 324, car 178), his flag 12-11: "says 0.1 but need the source". One race,
    /// 12-08: (27.50 − 26.79 − 0.644) ÷ 0.644 = 0.10 laps (worked by hand from races.db; builder 9 reads lap 4's line
    /// a frame later, 24.863 L, not 24.861, so it was 0.646 and 0.09 before). Prints every row's data.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void TsukubaBeforeGreenHasItsSource()
    {
        if (DbPath is not { } path || !File.Exists(path))
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        BriefingReport report = new BriefingSource(path).Report(new BriefingAsk(324, 178, null, null), new SomaSettings());
        foreach (BriefingRow row in report.Plan.Concat(report.Rows))
        {
            output.WriteLine($"{row.Status,-8} {row.What}: {row.Value} [{row.Source}]");
            foreach (string line in row.Evidence)
            {
                output.WriteLine($"         · {line}");
            }
        }
        BriefingRow before = Assert.Single(report.Rows, r => r.What == "Laps before green");
        Assert.Contains(before.Evidence, l => l.StartsWith("12-08 ", StringComparison.Ordinal)
            && l.EndsWith("(27.50 − 26.79 − 0.644) ÷ 0.644 = 0.10 laps", StringComparison.Ordinal));
    }

    /// <summary>Bugatti, Formula Lights (track 605, car 178): dry from 3 races, wet from 2 qualifying laps only
    /// (12-09 morning, wetness 5). The switch keeps them apart (his call, 12-11).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void BugattiDryAndWetApart()
    {
        if (DbPath is not { } path || !File.Exists(path))
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        var source = new BriefingSource(path);
        BriefingReport dry = source.Report(new BriefingAsk(605, 178, null, null), new SomaSettings());
        BriefingReport wet = source.Report(new BriefingAsk(605, 178, null, null, Wet: true), new SomaSettings());
        foreach ((string name, BriefingReport r) in new[] { ("dry", dry), ("wet", wet) })
        {
            foreach (BriefingRow row in r.Rows.Where(x => x.What is "Lap pace" or "Fuel" or "Leaders' pace"))
            {
                output.WriteLine($"{name} {row.Status,-8} {row.What}: {row.Value} [{row.Source}]");
            }
        }
        Assert.Equal("Known", Assert.Single(dry.Rows, x => x.What == "Lap pace").Status);
        Assert.Equal("Thin", Assert.Single(wet.Rows, x => x.What == "Lap pace").Status);
    }
}
