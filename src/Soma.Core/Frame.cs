namespace Soma;

/// <summary>One telemetry tick: the vars Soma reads, plus the session info in effect.
/// Live and replay both build this, so nothing downstream knows which it is.</summary>
internal sealed record Frame
{
    public required int SessionTick { get; init; }
    public required double SessionTime { get; init; }
    public required int SessionNum { get; init; }
    public required int SessionUniqueId { get; init; }
    public required uint SessionFlags { get; init; }
    public required int PlayerCarIdx { get; init; }
    public required double SessionTimeTotal { get; init; }
    public required double SessionTimeRemain { get; init; }
    /// <summary>32767 for timed sessions.</summary>
    public required int SessionLapsRemainEx { get; init; }
    public required IReadOnlyList<int> CarIdxPosition { get; init; }
    public required IReadOnlyList<int> CarIdxLapCompleted { get; init; }
    public required IReadOnlyList<double> CarIdxLapDistPct { get; init; }
    public required IReadOnlyList<int> CarIdxTrackSurface { get; init; }
    /// <summary>Empty in recordings from before 12-08 that lack it.</summary>
    public IReadOnlyList<bool> CarIdxOnPitRoad { get; init; } = [];
    /// <summary>iRacing's estimated time to reach each car's spot from the line (what the relative
    /// uses); empty in fixtures that lack it.</summary>
    public IReadOnlyList<double> CarIdxEstTime { get; init; } = [];
    /// <summary>Each car's own flags (meatball, black); empty in recordings that lack it.</summary>
    public IReadOnlyList<uint> CarIdxSessionFlags { get; init; } = [];
    /// <summary>His car's yaw rate (rad/s), brake and throttle (0-1), speed (m/s), for the call windows learned live
    /// (12-10); yaw rate NaN in recordings that lack it.</summary>
    public double YawRateRadS { get; init; } = double.NaN;
    public double Brake { get; init; }
    public double Throttle { get; init; }
    public double SpeedMs { get; init; }
    /// <summary>His wheel for the pit wall's inputs (12-30): the angle in radians, + = turned left (Motegi 12-29: his heading
    /// turned right whenever it was below 0), and its lock, the most either way; NaN in recordings that lack them.</summary>
    public double SteeringRad { get; init; } = double.NaN;
    public double SteeringMaxRad { get; init; } = double.NaN;
    /// <summary>His gear (-1 reverse, 0 neutral) and whether the ABS is working; null in recordings that lack them.</summary>
    public int? Gear { get; init; }
    public bool? AbsActive { get; init; }
    public required int CarLeftRight { get; init; }
    /// <summary>The player is in the car with physics running (false in the garage).</summary>
    public required bool IsOnTrack { get; init; }
    /// <summary>Invalid in trimmed fixtures that lack it.</summary>
    public SessionState SessionState { get; init; } = SessionState.Invalid;
    /// <summary>The player's own incident count this session; -1 in trimmed fixtures that lack it.</summary>
    public int PlayerIncidents { get; init; } = -1;
    /// <summary>iRacing's time for his last lap: 0 before the first, -1 for one it threw out; null in fixtures that lack it.</summary>
    public double? PlayerLastLapS { get; init; }
    /// <summary>irsdk_TrackWetness: 0 unknown, 1 dry ... 7 extremely wet; 0 in fixtures that lack it.</summary>
    public int TrackWetness { get; init; }
    /// <summary>irsdk_Precipitation, 0 to 1; -1 in fixtures that lack it.</summary>
    public double Precipitation { get; init; } = -1;
    /// <summary>The weather now (12-25, the briefing's tiles); null in recordings that lack it.</summary>
    public WeatherSample? Weather { get; init; }
    /// <summary>The tyre compound he's on (an index into the YAML DriverTires); -1 unknown.</summary>
    public int PlayerTireCompound { get; init; } = -1;
    public bool InPitStall { get; init; }
    /// <summary>The crew has him in his box, or a penalty holds him there; its service status (1 in progress). False and 0
    /// in recordings that lack them.</summary>
    public bool PitStopActive { get; init; }
    public int PitServiceStatus { get; init; }
    /// <summary>Seconds of required / optional repair left (0 when none, and on track).</summary>
    public double PitRepairLeftS { get; init; }
    public double PitOptRepairLeftS { get; init; }
    /// <summary>The services ticked for the next stop; none in recordings that lack it.</summary>
    public PitService PitService { get; init; }
    /// <summary>Fuel to add at the next stop, litres.</summary>
    public double PitFuelL { get; init; }
    /// <summary>Litres in his tank; -1 in recordings that lack it.</summary>
    public double FuelLevelL { get; init; } = -1;
    /// <summary>Pit lane open; true in recordings that lack it.</summary>
    public bool PitsOpen { get; init; } = true;
    /// <summary>Dry set limit (0 = none), sets left in the pit, sets used; 0 when the recording lacks them.</summary>
    public int TireSetLimit { get; init; }
    public int TireSetsAvailable { get; init; }
    public int TireSetsUsed { get; init; }
    public required SessionInfo Info { get; init; }
}

/// <summary>The parts of iRacing's session YAML that Soma reads.</summary>
internal sealed record SessionInfo(
    WeekendInfo Weekend,
    IReadOnlyList<SessionEntry> Sessions,
    IReadOnlyList<DriverEntry> Drivers,
    int DriverCarIdx = -1,
    IReadOnlyList<int>? WetCompounds = null,
    double EstLapTimeS = 0,
    double PitStallPct = -1,
    double FuelMaxL = 0,
    double FuelTankL = 0)
{
    /// <summary>The car's tank as built, before a balance-of-performance cap (<see cref="FuelMaxL"/> is after it); 0
    /// unknown. Tyre life goes by this one (his, 12-13: "a set lasts about a standard tank").</summary>
    public double FullTankL => FuelTankL > 0 ? FuelTankL : FuelMaxL;

    /// <summary>iRacing's qualifying list, the grid of the race; empty before qualifying opens and in an event without any (12-25).</summary>
    public IReadOnlyList<QualifiedEntry> Qualified { get; init; } = [];

    /// <summary>The player's own driver entry (YAML DriverCarIdx).</summary>
    public DriverEntry? Me => Drivers.FirstOrDefault(d => d.CarIdx == DriverCarIdx);

    /// <summary>The pace car's CarIdx (YAML CarIsPaceCar), null when the event has none.</summary>
    public int? PaceCarIdx => Drivers.FirstOrDefault(d => d.IsPaceCar)?.CarIdx;

    public SessionEntry? FindSession(int sessionNum)
    {
        foreach (SessionEntry entry in Sessions)
        {
            if (entry.SessionNum == sessionNum)
            {
                return entry;
            }
        }
        return null;
    }
}

/// <summary>TrackId 0 / TrackName "" when the YAML lacks them (hand-made test fixtures). The pit
/// speed limit is 0 when missing. <paramref name="IsOval"/>: iRacing's category is an oval (Oval, DirtOval).
/// <paramref name="TrackType"/> ("road course", "short oval", "super speedway" ...) and <paramref name="EventType"/>
/// ("Race", "Practice", "Test") place an archived recording (12-13). <paramref name="IsOfficial"/>: an official
/// race, safety rating at stake (YAML Official); <paramref name="Turns"/>: iRacing's corners per lap (TrackNumTurns), 0 unknown.
/// <paramref name="AltAssetTag"/>: the series' pit rules (12-15: "IMSA" in the official IMSA race, blank in league and
/// hosted races), <see cref="PitRule"/>.</summary>
internal sealed record WeekendInfo(
    int SessionId, int SubSessionId, int TrackId = 0, string TrackName = "", double TrackLengthM = 0, int SeriesId = 0,
    IncidentLimits? Incidents = null, double PitSpeedLimitKph = 0, bool IsOval = false, string TrackType = "",
    string EventType = "", double PaceSpeedKph = 0, bool IsOfficial = false, int Turns = 0, string AltAssetTag = "")
{
    /// <summary>How a stop's fuel and tyres go, from the series' tag.</summary>
    public PitRule PitRule => PitRules.From(AltAssetTag);
}

/// <summary>iRacing's pit rules (its series regulations, read 12-15): Default fuels, then changes tyres; IMSA, NEC and DTM do
/// both at once. NEC's slower fill and DTM's faster tyres come from the stops measured, not the rule.</summary>
internal enum PitRule
{
    FuelThenTyres,
    Together,
}

internal static class PitRules
{
    /// <summary>The rule a series' tag names; anything else (blank in league and hosted races) is iRacing's default.</summary>
    public static PitRule From(string? tag) =>
        tag?.Trim().ToUpperInvariant() is "IMSA" or "NEC" or "DTM" ? PitRule.Together : PitRule.FuelThenTyres;
}

/// <summary><paramref name="SessionLaps"/> is "unlimited" for timed sessions, else a count. <paramref name="TimeS"/>:
/// the session's clock in seconds (YAML SessionTime), 0 when "unlimited" or missing.</summary>
internal sealed record SessionEntry(
    int SessionNum, string SessionType, string SessionLaps, IReadOnlyList<ResultEntry>? Results = null, double TimeS = 0);

/// <summary>A car in iRacing's driver list. <paramref name="CarNumber"/>: as painted ("007" too), "" when the list has none.
/// <paramref name="CarClassColor"/>: iRacing's, "0xffda59"; "" when the list has none.</summary>
internal sealed record DriverEntry(
    int CarIdx, string UserName, bool IsPaceCar = false, int UserId = 0, int IRating = 0, bool IsSpectator = false,
    int CarClassId = 0, int CarId = 0, string CarName = "", string CarClassName = "", double CarClassEstLapS = 0,
    string LicString = "", string CarNumber = "", string CarClassColor = "")
{
    /// <summary>A real driver in a car: not the pace car, not spectating, with an iRacing id.</summary>
    public bool IsRacer => !IsPaceCar && !IsSpectator && UserId > 0;
}

/// <summary>A session's results so far (YAML ResultsPositions): position per car.</summary>
/// <summary><paramref name="FastestTimeS"/>: the car's best lap; -1 when it has none (12-09).</summary>
internal sealed record ResultEntry(int CarIdx, int Position, double FastestTimeS = -1);
