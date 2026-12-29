using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Soma.App;

namespace Soma.Tests;

/// <summary>The settings page can't fall behind the code (Chris, 12-09): every kind of call has a
/// row, every row is a real call, and every field a tap panel edits is a real setting.</summary>
public partial class PageTests
{
    private static string Camel(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);

    [Fact]
    public void EveryCallHasARow()
    {
        HashSet<string> rows = [.. WebUi.Catalog.Select(r => r.Key)];
        List<string> missing = [.. Enum.GetNames<FactKind>().Select(Camel).Where(k => !rows.Contains(k))];
        Assert.Empty(missing);
    }

    [Fact]
    public void EveryBuiltRowIsACall()
    {
        HashSet<string> kinds = [.. Enum.GetNames<FactKind>().Select(Camel)];
        Assert.Empty(WebUi.Catalog.Where(r => r.Built && !kinds.Contains(r.Key)).Select(r => r.Key));
    }

    [Fact]
    public void EveryExampleIsFilledIn() =>
        Assert.Empty(WebUi.Catalog.Where(r => string.IsNullOrWhiteSpace(r.Example)).Select(r => r.Key));

    /// <summary>The panel lists calls by topic (12-10, 12-14): a new call needs a group, or it isn't on the page.</summary>
    [Fact]
    public void EveryCallHasATopicGroup()
    {
        string page = File.ReadAllText(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui", "settings.html"));
        string groups = page[page.IndexOf("const GROUPS = [", StringComparison.Ordinal)..page.IndexOf("];", page.IndexOf("const GROUPS = [", StringComparison.Ordinal), StringComparison.Ordinal)];
        List<string> missing = [.. WebUi.Catalog.Select(r => r.Key).Where(k => !groups.Contains($"\"{k}\"", StringComparison.Ordinal))];
        Assert.True(missing.Count == 0, $"no topic group: {string.Join(", ", missing)}");
    }

    [GeneratedRegex("""key: "(\w+)", label:""")]
    private static partial Regex FieldKey();

    [Fact]
    public void EveryPanelFieldIsASetting()
    {
        string page = File.ReadAllText(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui", "settings.html"));
        HashSet<string> settings = [.. typeof(SomaSettings).GetProperties().Select(p => Camel(p.Name))];
        List<string> fields = [.. FieldKey().Matches(page).Select(m => m.Groups[1].Value)];
        Assert.NotEmpty(fields);
        Assert.All(fields, f => Assert.Contains(f, settings));
    }

    /// <summary>The panel (12-14, his: "if I can't see it, it doesn't exist"): every setting has a value on it,
    /// placed in a topic group. The calls' moments, the strategy, the lap call order and the question key have their own items; the
    /// spots are on Track spots; the requests on the Ask tab.</summary>
    [Fact]
    public void EverySettingIsOnThePanel()
    {
        string page = File.ReadAllText(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui", "settings.html"));
        int start = page.IndexOf("const GROUPS = [", StringComparison.Ordinal);
        string groups = page[start..page.IndexOf("];", start, StringComparison.Ordinal)];
        HashSet<string> fields = [.. FieldKey().Matches(page).Select(m => m.Groups[1].Value)];
        HashSet<string> ownItems = ["facts", "trackSpots", "strategy", "strategyCosted", "strategyConfirmed", "lapPriority", "racePlans", "trackTurns", "trackSections", "questionButtons", "questionMicName", "asks", "unknown"];
        List<string> unseen = [.. typeof(SomaSettings).GetProperties().Select(p => Camel(p.Name))
            .Where(k => !ownItems.Contains(k) && !(fields.Contains(k) && groups.Contains($"\"{k}\"", StringComparison.Ordinal)))];
        Assert.True(unseen.Count == 0, $"not on the panel: {string.Join(", ", unseen)}");
    }

    /// <summary>The page sends its whole copy of the settings, maybe older than the briefing's last save (12-18):
    /// every setting it doesn't edit must come from the current ones, or a save on the panel quietly undoes it. A
    /// new setting the panel doesn't show fails here until <see cref="WebUi.FromPage"/> keeps it and the sample
    /// below gives it a value.</summary>
    [Fact]
    public void WhatThePageDoesntEditIsKept()
    {
        string page = File.ReadAllText(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui", "settings.html"));
        HashSet<string> edited = [.. FieldKey().Matches(page).Select(m => m.Groups[1].Value), "facts", "lapPriority", "trackSpots"];
        var at = new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc);
        SomaSettings current = new SomaSettings() with
        {
            Strategy = Strategy.Aggressive,
            StrategyCosted = true,
            StrategyConfirmed = new StrategyConfirmation(1, 2, at),
            RacePlans = [new SavedRacePlan(1, 2, at)],
            TrackTurns = [new TrackTurnsSaved(1, [0.5])],
            TrackSections = [new TrackSectionsSaved(1, [0.2, 0.6])],
            QuestionButtons = [new WheelButton("54022650-ca8a-11f0-8003-444553540000", 12)],
            QuestionMicName = "Headset Microphone (Oculus Virt",
            Asks = [new AskRequest(["car behind"], AskSubject.CarBehind, [Piece.CarGap])],
            Unknown = new() { ["fromANewerSoma"] = System.Text.Json.JsonElement.Parse("[1]") },
        };
        var fromPage = new SomaSettings();
        SomaSettings saved = WebUi.FromPage(fromPage, current);
        List<string> wrong = [];
        foreach (System.Reflection.PropertyInfo p in typeof(SomaSettings).GetProperties())
        {
            bool byPage = edited.Contains(Camel(p.Name));
            if (!byPage && Equals(p.GetValue(current), p.GetValue(fromPage)))
            {
                wrong.Add($"{p.Name}: give the sample a value");
            }
            else if (!Equals(p.GetValue(saved), p.GetValue(byPage ? fromPage : current)))
            {
                wrong.Add($"{p.Name}: {(byPage ? "the page's" : "the current one")} wasn't kept");
            }
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    [GeneratedRegex("""key: "(\w+)", label:(?:(?!key: ").)*?\bmin: (-?[\d.]+), max: (-?[\d.]+)""", RegexOptions.Singleline)]
    private static partial Regex FieldRange();

    /// <summary>A range is written twice, the panel's min and max and the server's clamp in Checked (12-18). Every
    /// panel field pushed past both ends must land on the panel's ends: a narrower server clamps a value the panel
    /// offers, a wider one keeps a hand-edited value the panel can't show.</summary>
    [Fact]
    public void ThePanelsRangesAreTheServers()
    {
        string page = File.ReadAllText(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui", "settings.html"));
        List<(string Key, double Min, double Max)> ranges = [.. FieldRange().Matches(page).Select(m => (m.Groups[1].Value,
            double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)))];
        Assert.True(ranges.Count > 50, $"read {ranges.Count} ranges off the page");
        JsonObject high = Pushed(ranges, past: 1000);
        JsonObject low = Pushed(ranges, past: -1000);
        List<string> wrong = [];
        foreach ((string key, double min, double max) in ranges)
        {
            string panel = high[key] is JsonArray ? $"[{max},{min}]" : $"{min}..{max}";
            string server = high[key] is JsonArray ? high[key]!.ToJsonString() : $"{low[key]}..{high[key]}";
            if (panel != server)
            {
                wrong.Add($"{key}: panel {panel}, server {server}");
            }
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    /// <summary>Every field past its end (marks get one value each side of the range, and both ends), then clamped.</summary>
    private static JsonObject Pushed(List<(string Key, double Min, double Max)> ranges, double past)
    {
        JsonObject json = JsonSerializer.SerializeToNode(new SomaSettings(), SettingsStore.Json)!.AsObject();
        foreach ((string key, double min, double max) in ranges)
        {
            json[key] = json[key] is JsonArray
                ? new JsonArray((int)min - 1, (int)min, (int)max, (int)max + 1)
                : JsonValue.Create(past > 0 ? max + past : min + past);
        }
        SomaSettings clamped = JsonSerializer.Deserialize<SomaSettings>(json, SettingsStore.Json)!.Checked();
        return JsonSerializer.SerializeToNode(clamped, SettingsStore.Json)!.AsObject();
    }

    [GeneratedRegex("""animation(?:-fill-mode)?:[^;}]*\b(?:both|forwards)\b""")]
    private static partial Regex KeptAnimation();

    /// <summary>His 12-15 screenshot: the race trace's tooltip squeezed to a word a line, far from the pointer. An
    /// entrance that stays applied after it ends (fill both or forwards) keeps its box's transform, and a
    /// position:fixed tooltip inside is then placed in that box, not the window.</summary>
    [Fact]
    public void NoEntranceStaysAppliedAfterItEnds()
    {
        string page = File.ReadAllText(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui", "settings.html"));
        Assert.Contains("@keyframes rise", page, StringComparison.Ordinal);
        Assert.Empty(KeptAnimation().Matches(page).Select(m => m.Value));
    }

    [GeneratedRegex("""<!--.*?-->|<(script|style)\b.*?</\1>""", RegexOptions.Singleline)]
    private static partial Regex NotMarkup();

    [GeneratedRegex("\\sid=\"([^\"]+)\"")]
    private static partial Regex IdAttribute();

    /// <summary>His 12-29 screenshot: the strategy fallback stayed beside the charts, because it shared its id with
    /// the track picker and the page's lookup found the picker. Every id in a page's markup is its own (ids the
    /// scripts build are left out: their templates hold one of several branches).</summary>
    [Fact]
    public void EveryIdOnAPageIsUnique()
    {
        string[] pages = Directory.GetFiles(Path.Combine(Recordings.RepoRoot, "src", "Soma.App", "ui"), "*.html");
        Assert.NotEmpty(pages);
        List<string> twice = [];
        foreach (string path in pages)
        {
            string markup = NotMarkup().Replace(File.ReadAllText(path), "");
            List<string> ids = [.. IdAttribute().Matches(markup).Select(m => m.Groups[1].Value)];
            Assert.True(ids.Count > 0, $"read no ids off {Path.GetFileName(path)}");
            twice.AddRange(ids.GroupBy(i => i, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => $"{Path.GetFileName(path)}: {g.Key}"));
        }
        Assert.True(twice.Count == 0, $"ids used twice: {string.Join(", ", twice)}");
    }
}
