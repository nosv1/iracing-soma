using System.Text.RegularExpressions;

namespace Soma.Tests;

/// <summary>The backlog's index and its full text stay in step (his, 12-23: "are we going to be good about keeping track
/// of these now?"): every line in backlog.md (but Next) has its entry in backlog-ideas.md, and every entry there has its
/// line. It can't tell what's built; CLAUDE.md's backlog flow moves an entry at the merge that builds it.</summary>
public partial class BacklogTests
{
    private static string Doc(string name) => File.ReadAllText(Path.Combine(Recordings.RepoRoot, "docs", name));

    [Fact]
    public void EveryLineHasItsTextAndEveryTextItsLine()
    {
        List<string> lines = Titles(Doc("backlog.md"), skipSection: "Next");
        List<string> entries = Titles(Doc("backlog-ideas.md"), skipSection: null);
        Assert.NotEmpty(lines);
        Assert.Equal([], lines.Except(entries, StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.Equal([], entries.Except(lines, StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }

    /// <summary>Each top-level entry's title: its bold text up to a date in brackets or a colon; an entry with no bold
    /// starts with its title.</summary>
    private static List<string> Titles(string doc, string? skipSection)
    {
        var titles = new List<string>();
        bool skipping = false;
        foreach (string line in doc.Split('\n').Select(l => l.TrimEnd('\r')).Take(5000))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                skipping = skipSection is not null && line[3..].StartsWith(skipSection, StringComparison.Ordinal);
                continue;
            }
            if (skipping || !line.StartsWith("- ", StringComparison.Ordinal))
            {
                continue;
            }
            Match bold = Bold().Match(line);
            string title = bold.Success ? bold.Groups[1].Value : line[2..];
            titles.Add(Normal(title));
        }
        return titles;
    }

    /// <summary>"iRating through pit cycles (12-10, his):" and "iRating through pit cycles" are one title; so is a
    /// no-bold entry's first words and its line's.</summary>
    private static string Normal(string title)
    {
        string t = DateInBrackets().Replace(title, "").Trim().TrimEnd(':', ' ', '(');
        return t.Length > 30 ? t[..30] : t;
    }

    [GeneratedRegex(@"^- \*\*(.+?)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"\s*\((1[012]|10|11)-\d\d[^)]*\)")]
    private static partial Regex DateInBrackets();
}
