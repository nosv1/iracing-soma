using System.Text.RegularExpressions;

namespace Soma.Tests;

/// <summary>The backlog stays short and in step (his, 12-23: "are we going to be good about keeping track of these now?";
/// 12-25: "long lists are still too much"). backlog.md is what's next and a link to each topic; a topic's page has its
/// short list, then the full text under the same titles. These tests can't tell what's built; CLAUDE.md's backlog flow
/// moves an entry at the merge that builds it.</summary>
public partial class BacklogTests
{
    /// <summary>The longest any one list gets (Claude's number, 12-25). Over it: merge, park or split the topic.</summary>
    private const int MaxLines = 12;

    private static readonly string Docs = Path.Combine(Recordings.RepoRoot, "docs");

    public static TheoryData<string> Topics() => [.. TopicFiles()];

    private static List<string> TopicFiles() =>
        [.. Directory.GetFiles(Path.Combine(Docs, "backlog"), "*.md").Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Topics))]
    public void EveryLineHasItsTextAndEveryTextItsLine(string topic)
    {
        string[] halves = Read(Path.Combine("backlog", topic)).Split("\n## Full text\n");
        Assert.Equal(2, halves.Length);
        List<string> lines = [.. Line().Matches(halves[0]).Select(m => m.Groups[1].Value)];
        List<string> entries = [.. Heading().Matches(halves[1]).Select(m => m.Groups[1].Value)];
        Assert.NotEmpty(lines);
        Assert.Equal(lines, entries);
    }

    [Theory]
    [MemberData(nameof(Topics))]
    public void ATopicsListsStayShort(string topic)
    {
        string list = Read(Path.Combine("backlog", topic)).Split("\n## Full text\n")[0];
        Assert.All(list.Split("\nParked:\n"), part => Assert.InRange(Line().Count(part), 0, MaxLines));
    }

    [Fact]
    public void TheFrontPageIsNextAndEveryTopicOnce()
    {
        string[] halves = Read("backlog.md").Split("\n## Topics\n");
        Assert.Equal(2, halves.Length);
        Assert.InRange(halves[0].Split('\n').Count(l => l.StartsWith("- ", StringComparison.Ordinal)), 0, MaxLines);
        List<string> linked = [.. TopicLink().Matches(halves[1]).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal)];
        Assert.Equal(TopicFiles(), linked);
    }

    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(Docs, name)).Replace("\r\n", "\n", StringComparison.Ordinal);

    [GeneratedRegex(@"^- \*\*(.+?)\*\*", RegexOptions.Multiline)]
    private static partial Regex Line();

    [GeneratedRegex("^### (.+)$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"\]\(backlog/([^)]+)\)")]
    private static partial Regex TopicLink();
}
