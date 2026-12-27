using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Soma;

/// <summary>What the race database keeps from the session YAML (12-10): the event, the weather iRacing
/// set, each driver's car and rating, and each session's results. <see cref="SessionInfoYaml"/> reads
/// only what the calls need; this reads the rest.</summary>
internal sealed record EventYaml(
    int SubSessionId, int SessionId, int SeriesId, int TrackId, string Track, string TrackConfig, string Category,
    string WeatherType, string Skies, double? AirTempC, double? TrackTempC, int DriverCarIdx,
    IReadOnlyList<DriverYaml> Drivers, IReadOnlyList<SessionYaml> Sessions)
{
    public DriverYaml? Driver(int carIdx) => Drivers.FirstOrDefault(d => d.CarIdx == carIdx);

    public SessionYaml? Session(int sessionNum) => Sessions.FirstOrDefault(s => s.SessionNum == sessionNum);

    /// <summary>An official event: iRating and safety rating count (WeekendInfo.Official; builder 13, 12-27).</summary>
    public bool Official { get; init; }
}

internal sealed record DriverYaml(
    int CarIdx, int UserId, string Name, int IRating, int CarClassId, string Car, int CarId, bool IsPaceCar, bool IsSpectator)
{
    public bool IsRacer => !IsPaceCar && !IsSpectator && UserId > 0;

    /// <summary>iRacing's licence for the event's category, "A 3.45" (builder 13, 12-27); "" when the YAML has none.</summary>
    public string LicString { get; init; } = "";
}

/// <summary><paramref name="LapsTotal"/> is null for a timed session.</summary>
internal sealed record SessionYaml(
    int SessionNum, string Type, int? LapsTotal, double? TimeTotalS, IReadOnlyList<ResultYaml> Results);

/// <summary>One car's result so far. Positions are 1-based; <paramref name="ClassPosition"/> is iRacing's
/// 0-based value plus one. <paramref name="Incidents"/> is 0 for every car until iRacing posts the official results, mostly
/// after the recording ends (12-26): his own count is the telemetry's (<see cref="RaceLogSummary.HisIncidents"/>).</summary>
internal sealed record ResultYaml(
    int CarIdx, int Position, int ClassPosition, int LapsComplete, double? BestLapS, int? Incidents, string ReasonOut);

internal static class RaceDbYaml
{
    /// <summary>Rule 3: sessions read from one YAML.</summary>
    public const int MaxSessions = 32;

    public static EventYaml Parse(string yaml)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(yaml);
        var stream = new YamlStream();
        using (var reader = new StringReader(SessionInfoYaml.Readable(SessionInfoYaml.WithoutCarSetup(yaml))))
        {
            stream.Load(reader);
        }
        if (stream.Documents.Count == 0 || stream.Documents[0].RootNode is not YamlMappingNode root
            || Mapping(root, IrsdkVars.WeekendInfo) is not { } weekend)
        {
            throw new CorruptRecordingException("session YAML has no WeekendInfo");
        }
        YamlMappingNode? driverInfo = Mapping(root, IrsdkVars.DriverInfo);
        return new EventYaml(
            SubSessionId: Int(weekend, IrsdkVars.SubSessionId) ?? 0,
            SessionId: Int(weekend, IrsdkVars.SessionId) ?? 0,
            SeriesId: Int(weekend, IrsdkVars.SeriesId) ?? 0,
            TrackId: Int(weekend, IrsdkVars.TrackId) ?? 0,
            Track: Text(weekend, IrsdkVars.TrackDisplayName) ?? "",
            TrackConfig: Text(weekend, IrsdkVars.TrackConfigName) ?? "",
            Category: Text(weekend, "Category") ?? "",
            WeatherType: Text(weekend, "TrackWeatherType") ?? "",
            Skies: Text(weekend, "TrackSkies") ?? "",
            AirTempC: Celsius(Text(weekend, "TrackAirTemp")),
            TrackTempC: Celsius(Text(weekend, "TrackSurfaceTemp")),
            DriverCarIdx: driverInfo is null ? -1 : Int(driverInfo, IrsdkVars.DriverCarIdx) ?? -1,
            Drivers: ReadDrivers(driverInfo),
            Sessions: ReadSessions(root)) { Official = Text(weekend, IrsdkVars.Official) == "1" };
    }

    private static List<DriverYaml> ReadDrivers(YamlMappingNode? driverInfo)
    {
        var drivers = new List<DriverYaml>();
        if (driverInfo is null || Child(driverInfo, IrsdkVars.Drivers) is not YamlSequenceNode list)
        {
            return drivers;
        }
        foreach (YamlNode node in list.Take(IrsdkVars.CarSlots))
        {
            if (node is YamlMappingNode d && Int(d, IrsdkVars.CarIdx) is { } carIdx)
            {
                drivers.Add(new DriverYaml(
                    carIdx, Int(d, IrsdkVars.UserId) ?? 0, Text(d, IrsdkVars.UserName) ?? "", Int(d, IrsdkVars.IRating) ?? 0,
                    Int(d, IrsdkVars.CarClassId) ?? 0, Text(d, "CarScreenName") ?? "", Int(d, "CarID") ?? 0,
                    Int(d, IrsdkVars.CarIsPaceCar) == 1, Int(d, IrsdkVars.IsSpectator) == 1)
                { LicString = Text(d, IrsdkVars.LicString) ?? "" });
            }
        }
        return drivers;
    }

    private static List<SessionYaml> ReadSessions(YamlMappingNode root)
    {
        var sessions = new List<SessionYaml>();
        if (Mapping(root, IrsdkVars.SessionInfo) is not { } info || Child(info, IrsdkVars.Sessions) is not YamlSequenceNode list)
        {
            return sessions;
        }
        foreach (YamlNode node in list.Take(MaxSessions))
        {
            if (node is YamlMappingNode s && Int(s, "SessionNum") is { } num)
            {
                string laps = Text(s, IrsdkVars.SessionLaps) ?? "";
                sessions.Add(new SessionYaml(
                    num, Text(s, IrsdkVars.SessionType) ?? "", laps == "unlimited" ? null : Int(s, IrsdkVars.SessionLaps),
                    FirstNumber(Text(s, "SessionTime")), ReadResults(s)));
            }
        }
        return sessions;
    }

    private static List<ResultYaml> ReadResults(YamlMappingNode session)
    {
        var results = new List<ResultYaml>();
        if (Child(session, IrsdkVars.ResultsPositions) is not YamlSequenceNode list)
        {
            return results; // a scalar until iRacing has results
        }
        foreach (YamlNode node in list.Take(IrsdkVars.CarSlots))
        {
            if (node is YamlMappingNode r && Int(r, IrsdkVars.CarIdx) is { } carIdx && Int(r, IrsdkVars.Position) is { } position)
            {
                results.Add(new ResultYaml(
                    carIdx, position, (Int(r, IrsdkVars.ClassPosition) ?? -1) + 1, Int(r, "LapsComplete") ?? 0,
                    FirstNumber(Text(r, IrsdkVars.FastestTime)) is > 0 and { } best ? best : null,
                    Int(r, "Incidents") is >= 0 and { } incidents ? incidents : null, Text(r, "ReasonOutStr") ?? ""));
            }
        }
        return results;
    }

    /// <summary>"18.36 C" → 18.36; null when missing or not Celsius.</summary>
    private static double? Celsius(string? text) =>
        text is not null && text.EndsWith(" C", StringComparison.Ordinal) ? FirstNumber(text) : null;

    /// <summary>The number at the start of "3600.0000 sec", "52.8349"; null when there is none.</summary>
    private static double? FirstNumber(string? text) =>
        (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries) is [{ } first, ..]
            && double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value : null;

    private static YamlNode? Child(YamlMappingNode parent, string key) =>
        parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) ? node : null;

    private static YamlMappingNode? Mapping(YamlMappingNode parent, string key) => Child(parent, key) as YamlMappingNode;

    private static string? Text(YamlMappingNode parent, string key) => (Child(parent, key) as YamlScalarNode)?.Value;

    private static int? Int(YamlMappingNode parent, string key) =>
        int.TryParse(Text(parent, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;
}
