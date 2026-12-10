using System.Text.Json;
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
}
