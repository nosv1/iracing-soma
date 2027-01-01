using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Soma;

/// <summary>Parses the parts of iRacing's session YAML that Soma reads.</summary>
internal static class SessionInfoYaml
{
    private const string CarSetupKey = "\nCarSetup:";

    /// <summary>The YAML without iRacing's CarSetup section (12-18, the code report): about 380 of
    /// 520 KB, read by nothing, and parsing it was two thirds of a replay's time. Cut from its line
    /// to the next top-level line; the recording itself keeps it.</summary>
    public static string WithoutCarSetup(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        int start = yaml.IndexOf(CarSetupKey, StringComparison.Ordinal);
        if (start < 0)
        {
            return yaml;
        }
        int end = NextTopLevelLine(yaml, start + CarSetupKey.Length);
        return string.Concat(yaml.AsSpan(0, start + 1), yaml.AsSpan(end));
    }

    /// <summary>The text with its UTF-8 read as such (12-24). iRacing's December build writes names in UTF-8, the ones before in cp1252, which
    /// is how every session YAML is first read; the CarSetup section was UTF-8 all along. A line at a time: one that isn't valid UTF-8 stays.</summary>
    public static string Readable(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        return System.Text.Ascii.IsValid(yaml) ? yaml : string.Join('\n', yaml.Split('\n').Select(ReadableLine));
    }

    private static string ReadableLine(string line)
    {
        if (System.Text.Ascii.IsValid(line))
        {
            return line;
        }
        byte[] bytes = RecordingLoader.Cp1252.GetBytes(line);
        return System.Text.Unicode.Utf8.IsValid(bytes) ? System.Text.Encoding.UTF8.GetString(bytes) : line;
    }

    /// <summary>The CarSetup section alone, from its own line to the next top-level line; "" when there's none (12-24).</summary>
    public static string CarSetupSection(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        int start = yaml.IndexOf(CarSetupKey, StringComparison.Ordinal);
        return start < 0 ? "" : yaml[(start + 1)..NextTopLevelLine(yaml, start + CarSetupKey.Length)];
    }

    /// <summary>The first "key: value" line's value, without parsing the YAML around it; null when there's none.</summary>
    public static string? ScalarOf(string yaml, string key)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        int at = yaml.IndexOf($" {key}:", StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }
        int from = at + key.Length + 2, end = yaml.IndexOf('\n', from);
        return yaml[from..(end < 0 ? yaml.Length : end)].Trim();
    }

    /// <summary>Where the next line starting at column 0 begins after <paramref name="from"/>, or
    /// the text's end.</summary>
    private static int NextTopLevelLine(string yaml, int from)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        int at = from;
        for (int line = 0; line < yaml.Length && at < yaml.Length; line++) // rule 2: a line per pass
        {
            int newline = yaml.IndexOf('\n', at);
            if (newline < 0 || newline + 1 >= yaml.Length)
            {
                return yaml.Length;
            }
            if (yaml[newline + 1] is not (' ' or '\t' or '\r' or '\n'))
            {
                return newline + 1;
            }
            at = newline + 1;
        }
        return yaml.Length;
    }

    public static SessionInfo Parse(string yaml)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(yaml);
        var stream = new YamlStream();
        using (var reader = new StringReader(Readable(WithoutCarSetup(yaml))))
        {
            stream.Load(reader);
        }
        if (stream.Documents.Count == 0 || stream.Documents[0].RootNode is not YamlMappingNode root)
        {
            throw new CorruptRecordingException("session YAML has no top-level mapping");
        }

        YamlMappingNode weekend = Mapping(root, IrsdkVars.WeekendInfo)
            ?? throw new CorruptRecordingException($"session YAML lacks {IrsdkVars.WeekendInfo}");
        var weekendInfo = new WeekendInfo(
            SessionId: Int(weekend, IrsdkVars.SessionId),
            SubSessionId: Int(weekend, IrsdkVars.SubSessionId),
            TrackId: OptionalText(weekend, IrsdkVars.TrackId) is { } id
                && int.TryParse(id, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int trackId)
                ? trackId : 0,
            TrackName: TrackName(weekend),
            TrackLengthM: TrackLengthM(OptionalText(weekend, IrsdkVars.TrackLength)),
            SeriesId: OptionalInt(weekend, IrsdkVars.SeriesId) ?? 0,
            Incidents: Limits(Mapping(weekend, IrsdkVars.WeekendOptions)),
            PitSpeedLimitKph: Kph(OptionalText(weekend, IrsdkVars.TrackPitSpeedLimit)),
            PaceSpeedKph: Kph(OptionalText(weekend, "TrackPaceSpeed")),
            IsOval: OptionalText(weekend, IrsdkVars.Category) is { } category && category.Contains("Oval", StringComparison.Ordinal),
            TrackType: OptionalText(weekend, IrsdkVars.TrackType) ?? "",
            EventType: OptionalText(weekend, IrsdkVars.EventType) ?? "",
            IsOfficial: OptionalText(weekend, IrsdkVars.Official) == "1",
            Turns: OptionalInt(weekend, IrsdkVars.TrackNumTurns) ?? 0,
            AltAssetTag: OptionalText(weekend, "AltAssetTag") ?? "");

        int driverCarIdx = Mapping(root, IrsdkVars.DriverInfo) is { } driverInfo
            ? OptionalInt(driverInfo, IrsdkVars.DriverCarIdx) ?? -1
            : -1;
        double estLap = Mapping(root, IrsdkVars.DriverInfo) is { } di && OptionalText(di, IrsdkVars.DriverCarEstLapTime) is { } est
            && double.TryParse(est, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double s)
            && s > 0 ? s : 0;
        double pitStall = Mapping(root, IrsdkVars.DriverInfo) is { } dp && OptionalText(dp, IrsdkVars.DriverPitTrkPct) is { } pct
            && double.TryParse(pct, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double p)
            && p is >= 0 and < 1 ? p : -1;
        double fuelMax = Mapping(root, IrsdkVars.DriverInfo) is { } df && OptionalText(df, IrsdkVars.DriverCarFuelMaxLtr) is { } max
            && double.TryParse(max, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double litres)
            && litres > 0 ? litres : 0;
        double fuelPct = Mapping(root, IrsdkVars.DriverInfo) is { } dq && OptionalText(dq, IrsdkVars.DriverCarMaxFuelPct) is { } pctText
            && double.TryParse(pctText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double share)
            && share is > 0 and <= 1 ? share : 1;
        return new SessionInfo(weekendInfo, ReadSessions(root), ReadDrivers(root), driverCarIdx, WetCompounds(root), estLap, pitStall, fuelMax * fuelPct, fuelMax)
        {
            Qualified = ReadQualified(root),
        };
    }

    /// <summary>Incident lines (12-09): a number, or "unlimited" (null).</summary>
    private static IncidentLimits Limits(YamlMappingNode? options)
    {
        if (options is null)
        {
            return IncidentLimits.None;
        }
        int? Line(string key) => OptionalText(options, key) is { } text
            && int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n)
            && n > 0 ? n : null;
        return new IncidentLimits(
            Line(IrsdkVars.IncidentLimit), Line(IrsdkVars.IncidentWarningInitialLimit), Line(IrsdkVars.IncidentWarningSubsequentLimit));
    }

    /// <summary>"Oulton Park Circuit - International"; just the name when there's no config.</summary>
    private static string TrackName(YamlMappingNode weekend)
    {
        string name = OptionalText(weekend, IrsdkVars.TrackDisplayName) ?? "";
        string config = OptionalText(weekend, IrsdkVars.TrackConfigName) ?? "";
        return config.Length == 0 ? name : $"{name} - {config}";
    }

    /// <summary>iRacing writes "4.2865 km"; 0 when missing or unreadable.</summary>
    private static double TrackLengthM(string? text)
    {
        string[] parts = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && parts[1] == "km"
            && double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double km)
            ? km * 1000 : 0;
    }

    /// <summary>iRacing writes "60.00 kph"; 0 when missing or unreadable.</summary>
    private static double Kph(string? text)
    {
        string[] parts = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && parts[1] == "kph"
            && double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double kph)
            && kph > 0 ? kph : 0;
    }

    /// <summary>ResultsPositions: empty until iRacing has results (a scalar, not a list, then).</summary>
    private static List<ResultEntry> ReadResults(YamlMappingNode session)
    {
        var results = new List<ResultEntry>();
        if (!session.Children.TryGetValue(new YamlScalarNode(IrsdkVars.ResultsPositions), out YamlNode? node)
            || node is not YamlSequenceNode list)
        {
            return results;
        }
        foreach (YamlNode item in list.Take(IrsdkVars.CarSlots))
        {
            if (item is YamlMappingNode result
                && OptionalInt(result, IrsdkVars.CarIdx) is { } carIdx && OptionalInt(result, IrsdkVars.Position) is { } position)
            {
                results.Add(new ResultEntry(carIdx, position, FastestTimeS(result)));
            }
        }
        return results;
    }

    /// <summary>QualifyResultsInfo, places made 1-based (iRacing's start at 0). A car without a place or an id is left out.</summary>
    private static List<QualifiedEntry> ReadQualified(YamlMappingNode root)
    {
        var qualified = new List<QualifiedEntry>();
        if (Mapping(root, IrsdkVars.QualifyResultsInfo) is not { } info || Sequence(info, IrsdkVars.Results) is not { } list)
        {
            return qualified;
        }
        foreach (YamlMappingNode result in list.Children.OfType<YamlMappingNode>().Take(IrsdkVars.CarSlots))
        {
            if (OptionalInt(result, IrsdkVars.CarIdx) is { } carIdx && OptionalInt(result, IrsdkVars.Position) is >= 0 and var position
                && OptionalInt(result, IrsdkVars.ClassPosition) is >= 0 and var inClass)
            {
                qualified.Add(new QualifiedEntry(carIdx, position + 1, inClass + 1, FastestTimeS(result)));
            }
        }
        return qualified;
    }

    /// <summary>A result's fastest lap; -1 when it has none.</summary>
    private static double FastestTimeS(YamlMappingNode result) =>
        OptionalText(result, IrsdkVars.FastestTime) is { } text
            && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double s) && s > 0 ? s : -1;

    private static int? OptionalInt(YamlMappingNode map, string key) =>
        OptionalText(map, key) is { } text && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value : null;

    private static string? OptionalText(YamlMappingNode map, string key) =>
        map.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) && node is YamlScalarNode scalar
            ? scalar.Value
            : null;

    private static List<SessionEntry> ReadSessions(YamlMappingNode root)
    {
        var sessions = new List<SessionEntry>();
        YamlSequenceNode? list = Mapping(root, IrsdkVars.SessionInfo) is { } info
            ? Sequence(info, IrsdkVars.Sessions)
            : null;
        if (list is null)
        {
            return sessions;
        }
        foreach (YamlNode node in list)
        {
            if (node is not YamlMappingNode entry)
            {
                throw new CorruptRecordingException("session YAML: a Sessions entry is not a mapping");
            }
            sessions.Add(new SessionEntry(
                SessionNum: Int(entry, "SessionNum"),
                SessionType: Text(entry, IrsdkVars.SessionType),
                SessionLaps: Text(entry, IrsdkVars.SessionLaps),
                Results: ReadResults(entry),
                TimeS: Seconds(OptionalText(entry, "SessionTime"))));
        }
        return sessions;
    }

    /// <summary>DriverInfo.DriverTires: the compound indexes whose type is "Wet" (12-09).</summary>
    private static List<int> WetCompounds(YamlMappingNode root)
    {
        var wet = new List<int>();
        if (Mapping(root, IrsdkVars.DriverInfo) is not { } info || Sequence(info, IrsdkVars.DriverTires) is not { } tires)
        {
            return wet;
        }
        foreach (YamlMappingNode tire in tires.Children.OfType<YamlMappingNode>().Take(16))
        {
            if (OptionalInt(tire, IrsdkVars.TireIndex) is { } index
                && string.Equals(OptionalText(tire, IrsdkVars.TireCompoundType), "Wet", StringComparison.OrdinalIgnoreCase))
            {
                wet.Add(index);
            }
        }
        return wet;
    }

    private static List<DriverEntry> ReadDrivers(YamlMappingNode root)
    {
        var drivers = new List<DriverEntry>();
        YamlSequenceNode? list = Mapping(root, IrsdkVars.DriverInfo) is { } info
            ? Sequence(info, IrsdkVars.Drivers)
            : null;
        if (list is null)
        {
            return drivers;
        }
        foreach (YamlNode node in list)
        {
            if (node is not YamlMappingNode entry)
            {
                throw new CorruptRecordingException("session YAML: a Drivers entry is not a mapping");
            }
            drivers.Add(new DriverEntry(
                Int(entry, IrsdkVars.CarIdx), Text(entry, IrsdkVars.UserName),
                IsPaceCar: OptionalText(entry, IrsdkVars.CarIsPaceCar) == "1",
                UserId: OptionalInt(entry, IrsdkVars.UserId) ?? 0,
                IRating: OptionalInt(entry, IrsdkVars.IRating) ?? 0,
                IsSpectator: OptionalText(entry, IrsdkVars.IsSpectator) == "1",
                CarClassId: OptionalInt(entry, IrsdkVars.CarClassId) ?? 0,
                CarId: OptionalInt(entry, "CarID") ?? 0,
                CarName: OptionalText(entry, "CarScreenName") ?? "",
                CarClassName: OptionalText(entry, "CarClassShortName") ?? "",
                CarClassEstLapS: OptionalText(entry, "CarClassEstLapTime") is { } classLap
                    && double.TryParse(classLap, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double cls)
                    && cls > 0 ? cls : 0,
                LicString: OptionalText(entry, IrsdkVars.LicString) ?? "",
                CarNumber: OptionalText(entry, "CarNumber") ?? "", // as painted, "007" too (his, 12-28: asked by number)
                CarClassColor: OptionalText(entry, "CarClassColor") ?? "")); // "0xffda59", the pit wall's class colours (12-30)
        }
        return drivers;
    }

    /// <summary>"1200.0000 sec" to 1200; "unlimited", missing or not a number to 0.</summary>
    private static double Seconds(string? text) =>
        (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries) is [{ } first, ..]
            && double.TryParse(first, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double s)
            && double.IsFinite(s) && s > 0 ? s : 0;

    private static YamlNode? Child(YamlMappingNode parent, string key) =>
        parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) ? node : null;

    private static YamlMappingNode? Mapping(YamlMappingNode parent, string key) =>
        Child(parent, key) as YamlMappingNode;

    private static YamlSequenceNode? Sequence(YamlMappingNode parent, string key) =>
        Child(parent, key) as YamlSequenceNode;

    private static string Text(YamlMappingNode parent, string key)
    {
        if (Child(parent, key) is YamlScalarNode { Value: { } value })
        {
            return value;
        }
        throw new CorruptRecordingException($"session YAML lacks {key}");
    }

    private static int Int(YamlMappingNode parent, string key)
    {
        string text = Text(parent, key);
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
        {
            throw new CorruptRecordingException($"session YAML: {key} is not an int: '{text}'");
        }
        return value;
    }
}
