namespace Soma;

// The race database's rows (Chris, 12-10: "any data we get from a race, save it for future races").
// One recording gives events (a server: practice, qualifying, race share one SubSessionId), their
// sessions, every car's laps and stops, and his incidents and flags. Null means "not known", never 0.

/// <summary>One event (server). <paramref name="StartedUtc"/>: when its first YAML was written.</summary>
internal sealed record EventRow(
    int SubSessionId, int SessionId, int SeriesId, int TrackId, string Track, string TrackConfig, string Category,
    double TrackLengthM, string Car, int CarId, int MyCarIdx, double FuelMaxL, string StartedUtc, string Recording)
{
    /// <summary>iRating and safety rating count (builder 13, 12-27).</summary>
    public bool Official { get; init; }
}

/// <summary>One session as he ran it, with the weather and his result. Race only: grid, iRating.</summary>
internal sealed record SessionRow(int SubSessionId, int SessionNum, string Type)
{
    public int? LapsTotal { get; init; }
    public double? TimeTotalS { get; init; }
    public string WeatherType { get; init; } = "";
    public string Skies { get; init; } = "";
    public double? AirTempStartC { get; init; }
    public double? TrackTempStartC { get; init; }
    public double? TrackTempEndC { get; init; }
    public int WetnessMax { get; init; }
    public bool DeclaredWet { get; init; }
    public double? FuelStartL { get; init; }
    public double? FuelEndL { get; init; }
    /// <summary>His tread at the session's last reading, % (builder 11, 12-23).</summary>
    public double? TreadEndLf { get; init; }
    public double? TreadEndRf { get; init; }
    public double? TreadEndLr { get; init; }
    public double? TreadEndRr { get; init; }

    /// <summary>The same reading by strip (LF, RF, LR, RR), builder 12.</summary>
    public IReadOnlyList<TreadStrips?> TreadEndStrips { get; init; } = [];
    public int? StartPosition { get; init; }
    public int? FinishPosition { get; init; }
    public int? FinishClassPosition { get; init; }
    public int? LapsComplete { get; init; }
    public double? BestLapS { get; init; }
    /// <summary>The fastest lap in his class this session.</summary>
    public double? ClassBestLapS { get; init; }
    /// <summary>His incidents: the count Soma saw, iRacing's results when they say more (<see cref="RaceLogSummary.HisIncidents"/>).</summary>
    public int? Incidents { get; init; }
    public string ReasonOut { get; init; } = "";
    public int GreenLaps { get; init; }
    public int CautionLaps { get; init; }
    public int? FieldSize { get; init; }
    public int? StrengthOfField { get; init; }
    public int? MyIRating { get; init; }
    /// <summary>The worst finish that still gains iRating (the "iRating line").</summary>
    public int? IRatingLine { get; init; }
    /// <summary>The estimate at his class finish (<see cref="IRating"/>), not iRacing's number.</summary>
    public double? IRatingChangeEst { get; init; }
}

/// <summary>A driver in a session: who, the car, grid and result (from iRacing's results, so incidents are 0 for every car,
/// his too, until iRacing posts them; his own count is the session's).</summary>
internal sealed record DriverRow(
    int SubSessionId, int SessionNum, int CarIdx, int UserId, string Name, int IRating, int CarClassId, string Car,
    int? StartPosition, int? FinishPosition, int? LapsComplete, double? BestLapS, int? Incidents, string ReasonOut)
{
    /// <summary>iRacing's licence for the event's category, "A 3.45" (builder 13, 12-27, his: everyone's, not just his).</summary>
    public string Licence { get; init; } = "";
}

/// <summary>One completed lap of one car. <paramref name="Official"/>: the time is iRacing's
/// (CarIdxLastLapTime), else Soma's from the line crossings. <paramref name="StintLap"/>: laps since
/// that car last left pit road (tyre age, if it took tyres). Fuel and incidents are his car's only.</summary>
internal sealed record LapRow(
    int SubSessionId, int SessionNum, int CarIdx, int Lap, double CrossedAtS, double? LapTimeS, bool Official,
    int Position, bool Caution, bool PitRoad, int StintLap)
{
    public double? FuelL { get; init; }
    public int? Incidents { get; init; }
    public double? TrackTempC { get; init; }
    public double? AirTempC { get; init; }
    public int Wetness { get; init; }
    public double? Precipitation { get; init; }
    /// <summary>His car only: on wet tyres at the line (12-20: laps on wets on a track that counts as dry sat with the dry
    /// laps); null for other cars.</summary>
    public bool? WetTyres { get; init; }
}

/// <summary>One trip down pit road. <paramref name="FromTrack"/>: driven in (not a tow or reset).
/// <see cref="LossS"/>: the pit stretch (his, 12-19: his last braking point before pit road to his first after it)
/// against the car's median green pass through it, so it includes slowing for pit entry and getting back up to speed; <see cref="DriveThroughS"/> is that less the
/// time stopped. Green stops only: under caution the cost is places, not time. The rest is his car's
/// only; wear is what iRacing reports in the stall (it doesn't update at every stop).</summary>
internal sealed record StopRow(
    int SubSessionId, int SessionNum, int CarIdx, int Lap, double InAtS, double OutAtS, double StoppedS,
    bool Caution, bool FromTrack, double InPct, double OutPct)
{
    public double LaneS => OutAtS - InAtS;
    public double? LossS { get; init; }
    public double? DriveThroughS => LossS - StoppedS;
    public double? FuelAddedL { get; init; }
    /// <summary>iRacing's estimated-time clock (seconds from the line) where the car left pit road (12-14): the prior for
    /// Leave or lose a lap's time to pit exit, which follows the corners.</summary>
    public double? OutEstS { get; init; }
    public int? TyresChanged { get; init; }
    public double? RepairS { get; init; }
    public double? OptRepairS { get; init; }
    /// <summary>Optional repair done before he left (12-20); null without any on offer.</summary>
    public double? OptRepairDoneS { get; init; }
    /// <summary>Tread left (%) on the tyres that came in: as iRacing reports it in the box (null for a drive-through).</summary>
    public double? WearLf { get; init; }
    public double? WearRf { get; init; }
    public double? WearLr { get; init; }
    public double? WearRr { get; init; }

    /// <summary>The same tread by strip (LF, RF, LR, RR), builder 12; empty for a drive-through.</summary>
    public IReadOnlyList<TreadStrips?> Strips { get; init; } = [];

    /// <summary>Pit entry to the halt in the box, beyond that distance at the limit; null when he reversed or halted
    /// twice (12-11, per car: his rule, no other car's numbers).</summary>
    public double? BoxInS { get; init; }

    /// <summary>Moving off to pit exit, beyond that distance at the limit; null as <see cref="BoxInS"/>.</summary>
    public double? LaunchS { get; init; }
}

/// <summary>Tread left on one tyre, % by strip (his, 12-23: "inner middle and outer wear"). iRacing's strips run left,
/// middle, right across the car, so a left-side tyre's outer edge is its left strip, a right-side tyre's its right.</summary>
internal sealed record TreadStrips(double Inner, double Middle, double Outer)
{
    public static readonly IReadOnlyList<string> Tyres = ["LF", "RF", "LR", "RR"];

    /// <summary>Read from a frame; null when iRacing doesn't report it.</summary>
    public static TreadStrips? Read(System.Text.Json.JsonElement root, string corner)
    {
        ArgumentNullException.ThrowIfNull(corner);
        if (RawJson.Double(root, corner + "wearL") is not { } l || RawJson.Double(root, corner + "wearM") is not { } m
            || RawJson.Double(root, corner + "wearR") is not { } r)
        {
            return null;
        }
        bool leftSide = corner.Length > 0 && corner[0] == 'L';
        return leftSide ? new TreadStrips(r * 100, m * 100, l * 100) : new TreadStrips(l * 100, m * 100, r * 100);
    }
}

/// <summary>His incident count going up: where and how much.</summary>
internal sealed record IncidentRow(int SubSessionId, int SessionNum, double AtS, int Lap, double LapPct, int Added, int Total);

/// <summary>A per-car flag turning on: black (a penalty), disqualify, meatball (repair), furled.</summary>
internal sealed record FlagRow(int SubSessionId, int SessionNum, int CarIdx, double AtS, int Lap, string Flag);

/// <summary>Everything one recording gave.</summary>
internal sealed class RaceLog
{
    public List<EventRow> Events { get; } = [];
    public List<SessionRow> Sessions { get; } = [];
    public List<DriverRow> Drivers { get; } = [];
    public List<LapRow> Laps { get; } = [];
    public List<StopRow> Stops { get; } = [];
    public List<IncidentRow> Incidents { get; } = [];
    public List<FlagRow> Flags { get; } = [];
    public List<TrackBinRow> TrackBins { get; } = [];
    public List<SectionMarkRow> SectionMarks { get; } = [];
    public List<LapLineRow> LapLines { get; } = [];
}
