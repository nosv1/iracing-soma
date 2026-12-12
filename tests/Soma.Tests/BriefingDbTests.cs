using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>The race briefing on his races.db (this PC only, like the golden transcripts; gitignored). SOMA_RACEDB
/// points it at a copy; else history/races.db at the repo root. Prints the briefing for reading.</summary>
public class BriefingDbTests(ITestOutputHelper output)
{
    private static string? DbPath =>
        Environment.GetEnvironmentVariable("SOMA_RACEDB") is { Length: > 0 } env ? env
        : Path.Combine(Recordings.RepoRoot, "history", "races.db") is var local && File.Exists(local) ? local : null;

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
        foreach (BriefingCard card in report.Cards)
        {
            output.WriteLine($"card {card.Label}: {card.Big} ({card.Small})");
        }
        Assert.Equal(35, report.Laps);
        BriefingRow fuel = Assert.Single(report.Plan, r => r.What == "Fuel to take");
        Assert.StartsWith("7.", fuel.Value, StringComparison.Ordinal);
    }
}
