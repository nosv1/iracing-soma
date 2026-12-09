using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Soma;

/// <summary>Parses the parts of iRacing's session YAML that Soma reads.</summary>
internal static class SessionInfoYaml
{
    public static SessionInfo Parse(string yaml)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(yaml);
        var stream = new YamlStream();
        using (var reader = new StringReader(yaml))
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
            TrackLengthM: TrackLengthM(OptionalText(weekend, IrsdkVars.TrackLength)));

        return new SessionInfo(weekendInfo, ReadSessions(root), ReadDrivers(root));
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
                SessionLaps: Text(entry, IrsdkVars.SessionLaps)));
        }
        return sessions;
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
                IsPaceCar: OptionalText(entry, IrsdkVars.CarIsPaceCar) == "1"));
        }
        return drivers;
    }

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
