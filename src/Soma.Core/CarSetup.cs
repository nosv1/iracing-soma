using System.Text;

namespace Soma;

/// <summary>One garage value: the part it's on ("Chassis.LeftFront"), its name and its text, as iRacing writes them.</summary>
internal sealed record SetupValue(string Part, string Name, string Value);

/// <summary>A car's garage setup from the session YAML's CarSetup section (12-24, his: "a way to compare iracing setups").</summary>
internal sealed record CarSetup(string Name, bool Fixed, IReadOnlyList<SetupValue> Values)
{
    /// <summary>Rule 3: values kept from one setup (a GT3 has about 80).</summary>
    private const int MaxValues = 1000;

    /// <summary>Levels under CarSetup: tab, part, value (one space each).</summary>
    private const int MaxDepth = 8;

    /// <summary>The setup in effect; null when the YAML has none yet (the first ones of a session).</summary>
    public static CarSetup? Parse(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        // iRacing writes this section in UTF-8, the rest in cp1252 (every recording checked, 12-24): "9°" read as "9Â°".
        string section = Encoding.UTF8.GetString(RecordingLoader.Cp1252.GetBytes(SessionInfoYaml.CarSetupSection(yaml)));
        List<SetupValue> values = ValuesOf(section);
        return values.Count == 0 ? null
            : new CarSetup(SessionInfoYaml.ScalarOf(yaml, IrsdkVars.DriverSetupName)?.Trim('"', '\'') ?? "",
                SessionInfoYaml.ScalarOf(yaml, IrsdkVars.IsFixedSetup) == "1", values);
    }

    private static List<SetupValue> ValuesOf(string section)
    {
        var values = new List<SetupValue>();
        string[] path = new string[MaxDepth];
        foreach (string raw in section.Split('\n').Skip(1).Take(MaxValues * 2))
        {
            string line = raw.TrimEnd();
            string text = line.TrimStart(' ');
            int depth = line.Length - text.Length - 1, colon = text.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || depth is < 0 or >= MaxDepth)
            {
                continue;
            }
            string key = text[..colon], value = text[(colon + 1)..].Trim();
            path[depth] = key;
            if (value.Length > 0 && depth > 0 && !IsReadout(key) && values.Count < MaxValues)
            {
                values.Add(new SetupValue(string.Join('.', path[..depth]), key, value));
            }
        }
        return values;
    }

    /// <summary>What the garage reports back after a run, not something he set.</summary>
    private static bool IsReadout(string name) => name.StartsWith("Last", StringComparison.Ordinal) || name == "TreadRemaining";
}

/// <summary>One line of a comparison, in words; null on the side that doesn't have it (another car).</summary>
internal sealed record SetupRow(string Section, string Part, string Name, string? A, string? B)
{
    public bool Same => A == B;
}

/// <summary>Two setups side by side.</summary>
internal static class SetupCompare
{
    private const string LeftSide = "Left", RightSide = "Right";

    /// <summary>Every value of either, in the garage's order. The left and right of a corner are one row when both sides
    /// read the same in both setups.</summary>
    public static List<SetupRow> Rows(IReadOnlyList<SetupValue> a, IReadOnlyList<SetupValue> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        Dictionary<(string, string), string> inA = ByKey(a), inB = ByKey(b);
        var rows = new List<SetupRow>();
        foreach ((string part, string name) in inA.Keys.Concat(inB.Keys.Where(k => !inA.ContainsKey(k))))
        {
            string? va = inA.GetValueOrDefault((part, name)), vb = inB.GetValueOrDefault((part, name));
            (string section, string place) = Split(part);
            bool paired = OtherSide(section, place) is { } other
                && (inA.ContainsKey((other, name)) || inB.ContainsKey((other, name)))
                && inA.GetValueOrDefault((other, name)) == va && inB.GetValueOrDefault((other, name)) == vb;
            if (paired && place.StartsWith(RightSide, StringComparison.Ordinal))
            {
                continue; // its left's row says both
            }
            rows.Add(new SetupRow(Words(section), paired ? $"{Words(place[LeftSide.Length..])}, both sides" : Words(place), Words(name), va, vb));
        }
        return rows;
    }

    private static Dictionary<(string, string), string> ByKey(IReadOnlyList<SetupValue> values) =>
        values.GroupBy(v => (v.Part, v.Name)).ToDictionary(g => g.Key, g => g.First().Value);

    /// <summary>"Chassis.LeftFront" is the garage's Chassis tab, LeftFront; a value straight on a tab has no place.</summary>
    private static (string Section, string Place) Split(string part)
    {
        int dot = part.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? (part, "") : (part[..dot], part[(dot + 1)..]);
    }

    private static string? OtherSide(string section, string place) =>
        place.Length > LeftSide.Length && place.StartsWith(LeftSide, StringComparison.Ordinal) ? $"{section}.{RightSide}{place[LeftSide.Length..]}"
        : place.Length > RightSide.Length && place.StartsWith(RightSide, StringComparison.Ordinal) ? $"{section}.{LeftSide}{place[RightSide.Length..]}"
        : null;

    /// <summary>"FrontSplitterHeight" reads "Front splitter height".</summary>
    internal static string Words(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var words = new StringBuilder(name.Length + 8);
        for (int i = 0; i < name.Length; i++)
        {
            bool starts = i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]);
            _ = starts ? words.Append(' ').Append(char.ToLowerInvariant(name[i])) : words.Append(name[i]);
        }
        return words.ToString();
    }
}
