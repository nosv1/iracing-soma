using System.Text.RegularExpressions;

namespace Soma.Tests;

/// <summary>Every telemetry name is read through <see cref="IrsdkVars"/> (01-02): the recording trim keeps only the names listed
/// there, so a name read as a literal string was dropped from every cut (iRacing's lap times and the declared-wet flag were).</summary>
public partial class IrsdkVarsTests
{
    [GeneratedRegex(@"(?:RawJson\.\w+|\.Get(?:Int|Double|Bool|Float|BitField)\w*)\((?:root|data|frame|j), ""\w+""")]
    private static partial Regex LiteralName();

    [Fact]
    public void NoTelemetryNameIsReadAsALiteral()
    {
        string src = Path.Combine(Recordings.RepoRoot, "src");
        List<string> found = [.. Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => LiteralName().Matches(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m.Value}"))];
        Assert.Empty(found);
    }
}
