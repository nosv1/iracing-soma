using YamlDotNet.RepresentationModel;

namespace Soma.Tests;

/// <summary>The session YAML is read without its CarSetup section (12-18, the code report: 380 of
/// 520 KB, read by nothing, two thirds of a replay's time).</summary>
public class SessionInfoYamlTests
{
    [Fact]
    public void CarSetupIsCutUpToTheNextSection()
    {
        const string yaml = "WeekendInfo:\n a: 1\nCarSetup:\n UpdateCount: 3\n Tires:\n  x: 1\n\nSplitTimeInfo:\n b: 2\n...\n";

        Assert.Equal("WeekendInfo:\n a: 1\nSplitTimeInfo:\n b: 2\n...\n", SessionInfoYaml.WithoutCarSetup(yaml));
    }

    [Fact]
    public void CarSetupLastIsCutToTheEnd()
    {
        const string yaml = "WeekendInfo:\n a: 1\nCarSetup:\n UpdateCount: 3\n Tires:\n  x: 1\n";

        Assert.Equal("WeekendInfo:\n a: 1\n", SessionInfoYaml.WithoutCarSetup(yaml));
    }

    [Fact]
    public void WithoutCarSetupTheTextIsUnchanged()
    {
        const string yaml = "WeekendInfo:\n a: 1\nDriverInfo:\n CarSetupNotes: 2\n";

        Assert.Same(yaml, SessionInfoYaml.WithoutCarSetup(yaml));
    }

    [Fact]
    public void ARealYamlKeepsEverySectionButCarSetup()
    {
        string dir = Path.Combine(Recordings.Root, "blue_behind_p1", RecordingFiles.YamlDir);
        string yaml = File.ReadAllText(Directory.GetFiles(dir, "*.yaml").Min()!, RecordingLoader.Cp1252);

        List<string> full = TopLevelKeys(yaml);
        List<string> cut = TopLevelKeys(SessionInfoYaml.WithoutCarSetup(yaml));

        Assert.Contains("CarSetup", full);
        Assert.Equal(full.Where(k => k != "CarSetup"), cut);
    }

    private static List<string> TopLevelKeys(string yaml)
    {
        var stream = new YamlStream();
        using (var reader = new StringReader(yaml))
        {
            stream.Load(reader);
        }
        var root = (YamlMappingNode)stream.Documents[0].RootNode;
        return [.. root.Children.Keys.Select(k => ((YamlScalarNode)k).Value!)];
    }
}
