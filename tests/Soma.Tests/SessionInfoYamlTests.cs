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

    /// <summary>iRacing's December build writes names in UTF-8, the ones before in cp1252. Read as cp1252, Road America's Víctor Díaz (12-24) was
    /// said "ctor DA az".</summary>
    [Theory]
    [InlineData("UserName: VÃ\u00adctor DÃ\u00adaz", "UserName: Víctor Díaz")]
    [InlineData("UserName: Vítor Pinto", "UserName: Vítor Pinto")]
    [InlineData("UserName: Vítor Pinto\nUserName: DÃ\u00adaz\nx: 1", "UserName: Vítor Pinto\nUserName: Díaz\nx: 1")]
    public void NamesAreReadInEitherEncoding(string readAsCp1252, string text) => Assert.Equal(text, SessionInfoYaml.Readable(readAsCp1252));

    [Fact]
    public void PlainTextIsUnchanged()
    {
        const string yaml = "DriverInfo:\n UserName: Ayan Ahsan\n";

        Assert.Same(yaml, SessionInfoYaml.Readable(yaml));
    }

    [Fact]
    public void TheRaceDatabaseReadsTheSameNames()
    {
        const string yaml = "WeekendInfo:\n TrackID: 1\nDriverInfo:\n Drivers:\n - CarIdx: 1\n   UserName: DÃ\u00adaz\n";

        Assert.Equal("Díaz", Assert.Single(RaceDbYaml.Parse(yaml).Drivers).Name);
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
