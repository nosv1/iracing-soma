using System.Globalization;

namespace Soma.App;

/// <summary>One car's lap in races.db, as the briefing reads it.</summary>
internal sealed record DbLap(string Recording, int SessionNum, int CarIdx, int Lap, double? TimeS, double? FuelL, bool Green, int Position, int Wetness)
{
    /// <summary>iRacing's TrackWetness: 1 dry, 2 mostly dry, 3 very lightly wet ... 7 extremely wet. Split dry
    /// from wet (his, 12-11); wet from 4, lightly wet (his, 12-20: "very lightly wet being the line to dry"; was 3, Claude's).</summary>
    public const int FirstWet = 4;

    public bool Wet => IsWet(Wetness);

    /// <summary>Unknown (0) is dry.</summary>
    public static bool IsWet(int wetness) => wetness >= FirstWet;

    /// <summary>The session's type (Race, Practice ...), read with his own laps only.</summary>
    public string Session { get; init; } = "";

    /// <summary>The server: one recording can hold two (12-27: 20261208-213203 raced on two, both session 2).</summary>
    public int SubsessionId { get; init; }
}

/// <summary>One number behind a briefing row and where it came from: the session (date, time, type) and lap.</summary>
internal sealed record Point(string When, int Lap, double Value);

/// <summary>A race session at a track and car in races.db.</summary>
internal sealed record DbRace(string Recording, int SessionNum, int MyCarIdx, double? FuelStartL, int? LapsTotal, double? TimeTotalS,
    int? Finish, int? FieldSize, double? IRatingChange, string Category, double TrackLengthM)
{
    public string Track { get; init; } = "";

    /// <summary>The server: one recording can hold two races with the same session number (12-27).</summary>
    public int SubsessionId { get; init; }

    /// <summary>When it was raced, for the evidence lines: "12-08 17:42".</summary>
    public string When => BriefingData.When(Recording, "");
}

/// <summary>The races.db reads behind the race briefing (Chris, 12-11). Every query is Soma's own SQL; rows are
/// capped by <see cref="RaceDb.MaxRows"/>.</summary>
internal static class BriefingData
{
    /// <summary>Rule 3: races looked at for one briefing.</summary>
    public const int MaxRaces = 500;

    /// <summary>Every track and car raced or driven, newest first.</summary>
    public static List<object?[]> Combos(RaceDb db)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Rows("""
            SELECT track_id, track, track_config, car_id, car, COUNT(DISTINCT recording), MAX(started_utc), MAX(fuel_max_l),
                   MAX(category), MAX(track_length_m)
            FROM events WHERE track_id > 0 AND car_id > 0 GROUP BY track_id, car_id ORDER BY MAX(started_utc) DESC LIMIT 200
            """);
    }

    /// <summary>The car's tank as built (12-14): the biggest tank it has had in any event, since a league or series cap
    /// (balance of performance, BWRL's 80 %) only shrinks it. Null when the car isn't in races.db.</summary>
    public static double? CarTankL(RaceDb db, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Rows("SELECT MAX(fuel_max_l) FROM events WHERE car_id = $p0", carId) is [[{ } max]] && Dbl(max) is > 0 and { } l ? l : null;
    }

    /// <summary>Where cars drove onto and off pit road here, every stop from the track (12-14: the prior for "Box, box"
    /// before anyone has pitted live); lap fractions.</summary>
    public static (List<double> Entries, List<double> Exits, List<double> ExitEsts) PitPositions(RaceDb db, int trackId)
    {
        ArgumentNullException.ThrowIfNull(db);
        List<object?[]> rows = db.Rows($"""
            SELECT s.in_pct, s.out_pct, s.out_est_s FROM stops s {StopJoin}
            WHERE e.track_id = $p0 AND s.from_track = 1 AND s.in_pct IS NOT NULL AND s.out_pct IS NOT NULL
            LIMIT 1000
            """, trackId);
        return ([.. rows.Select(r => Dbl(r[0]) ?? -1).Where(p => p is >= 0 and < 1)], [.. rows.Select(r => Dbl(r[1]) ?? -1).Where(p => p is >= 0 and < 1)],
            [.. rows.Select(r => Dbl(r[2]) ?? -1).Where(e => e > 0)]);
    }

    /// <summary>Not a race against AI (12-14, his: "these test races aren't being used as pace numbers"): offline with
    /// other cars in it. A solo test drive (offline, his car alone) is real practice and stays. For pace, burn, races
    /// and qualifying only; pit stops, pit road and call windows keep AI sessions (the same whoever he drives against).</summary>
    private const string NotAi = "NOT (e.offline = 1 AND (SELECT COUNT(DISTINCT d.car_idx) FROM drivers d WHERE d.recording = e.recording AND d.subsession_id = e.subsession_id) > 1)";

    /// <summary>His laps at a track and car, every session, oldest first; not against AI.</summary>
    public static List<DbLap> MyLaps(RaceDb db, int trackId, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows($"""
            SELECT l.recording, l.session_num, l.car_idx, l.lap, l.lap_time_s, l.fuel_l, l.caution, l.pit_road, l.position, l.wetness,
                   l.subsession_id, s.type
            FROM laps l JOIN events e ON e.recording = l.recording AND e.subsession_id = l.subsession_id
            LEFT JOIN sessions s ON s.recording = l.recording AND s.subsession_id = l.subsession_id AND s.session_num = l.session_num
            WHERE e.track_id = $p0 AND e.car_id = $p1 AND l.car_idx = e.my_car_idx AND {NotAi}
            ORDER BY e.started_utc, l.recording, l.subsession_id, l.session_num, l.lap
            """, trackId, carId).Select(r => ToLap(r) with { Session = r[11] as string ?? "" })];
    }

    /// <summary>His laps at a track and car for the run plans (12-19), session by session, oldest first, not against AI;
    /// read as the Debrief reads a session (<see cref="DebriefSource.LapOf"/>).</summary>
    public static List<List<DebriefLap>> RunLaps(RaceDb db, int trackId, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        var sessions = new List<List<DebriefLap>>();
        string session = "";
        foreach (object?[] r in db.Rows($"""
            SELECT l.lap, l.lap_time_s, l.pit_road, l.caution, l.stint_lap, l.fuel_l, l.incidents,
                   l.recording || '/' || l.subsession_id || '/' || l.session_num
            FROM laps l JOIN events e ON e.recording = l.recording AND e.subsession_id = l.subsession_id
            WHERE e.track_id = $p0 AND e.car_id = $p1 AND l.car_idx = e.my_car_idx AND {NotAi}
            ORDER BY e.started_utc, l.recording, l.subsession_id, l.session_num, l.lap
            """, trackId, carId).Take(RunPlans.MaxRuns * 50))
        {
            if (r[7] as string != session || sessions.Count == 0)
            {
                session = r[7] as string ?? "";
                sessions.Add([]);
            }
            sessions[^1].Add(DebriefSource.LapOf(r));
        }
        return sessions;
    }

    /// <summary>Every car's laps in one race session: its recording, server and session number.</summary>
    public static List<DbLap> RaceLaps(RaceDb db, DbRace race)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(race);
        return [.. db.Rows("""
            SELECT recording, session_num, car_idx, lap, lap_time_s, fuel_l, caution, pit_road, position, wetness, subsession_id
            FROM laps WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2 ORDER BY car_idx, lap
            """, race.Recording, race.SubsessionId, race.SessionNum).Select(ToLap)];
    }

    /// <summary>Each car's model in one race's server (multi-class fields: the leaders and winner must be his car, 12-11).</summary>
    public static Dictionary<int, string> RaceCars(RaceDb db, DbRace race)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(race);
        var cars = new Dictionary<int, string>();
        foreach (object?[] r in db.Rows("SELECT DISTINCT car_idx, car FROM drivers WHERE recording = $p0 AND subsession_id = $p1",
            race.Recording, race.SubsessionId))
        {
            if (Int(r[0]) is { } idx && r[1] is string car)
            {
                cars[idx] = car;
            }
        }
        return cars;
    }

    /// <summary>Race sessions, at a track and car, or everywhere when <paramref name="trackId"/> is 0. A server's race read
    /// from two recordings is one race: the recording with the most of his laps (01-01, his: the Nordschleife race counted
    /// twice after iRacing rejoined the finished server for 19 s), as <see cref="RaceDbSchema.RatingViews"/> keeps one.
    /// Offline sessions have no server number, so each recording is its own.</summary>
    public static List<DbRace> Races(RaceDb db, int trackId, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows($"""
            SELECT recording, session_num, my_car_idx, fuel_start_l, laps_total, time_total_s,
                   finish_position, field_size, irating_change_est, category, track_length_m, track, subsession_id
            FROM (
                SELECT s.recording, s.session_num, e.my_car_idx, s.fuel_start_l, s.laps_total, s.time_total_s,
                       s.finish_position, s.field_size, s.irating_change_est, e.category, e.track_length_m, e.track, s.subsession_id,
                       e.started_utc,
                       ROW_NUMBER() OVER (
                           PARTITION BY CASE WHEN s.subsession_id > 0 THEN s.subsession_id ELSE s.recording END, s.session_num
                           ORDER BY (SELECT COUNT(*) FROM laps l WHERE l.recording = s.recording AND l.subsession_id = s.subsession_id
                                     AND l.session_num = s.session_num AND l.car_idx = e.my_car_idx) DESC, s.recording) AS pick
                FROM sessions s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
                WHERE s.type = 'Race' AND ($p0 = 0 OR (e.track_id = $p0 AND e.car_id = $p1)) AND {NotAi})
            WHERE pick = 1
            ORDER BY started_utc LIMIT 500
            """, trackId, carId).Select(r => ToRace(r) with { Track = r[11] as string ?? "", SubsessionId = Int(r[12]) ?? 0 })];
    }

    /// <summary>The length of his last qualifying session at a track and car: laps, or seconds when timed.</summary>
    public static (int? Laps, double? Seconds) LastQualifying(RaceDb db, int trackId, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        object?[]? row = db.Rows($"""
            SELECT s.laps_total, s.time_total_s FROM sessions s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
            WHERE s.type LIKE '%Qualify%' AND e.track_id = $p0 AND e.car_id = $p1 AND {NotAi} ORDER BY e.started_utc DESC LIMIT 1
            """, trackId, carId).FirstOrDefault();
        return (Int(row?[0]) is > 0 and { } l ? l : null, Dbl(row?[1]) is > 0 and { } t ? t : null);
    }

    /// <summary>His measured fuel-only stops in one car, anywhere: litres added and seconds stopped. Measured (his rule,
    /// 12-13): driven in from the track, stopped once in the box, driven out (what box in and launch need, so a sit in
    /// the stall before the start and a box miss backed up from have none); no tyres, no repairs, none optional either
    /// (Pocono lap 58: 72 s for 35 L with 143 s on offer; lap 75's 0.015 s was a repair he left a hair early).</summary>
    public static List<(string When, double Litres, double StoppedS)> FuelStops(RaceDb db, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows($"""
            SELECT s.fuel_added_l, s.stopped_s, {StopWhen} FROM stops s {StopJoin}
            WHERE e.car_id = $p0 AND s.car_idx = e.my_car_idx AND s.fuel_added_l > 0.5 AND s.stopped_s > 0
              AND s.box_in_s IS NOT NULL AND s.launch_s IS NOT NULL
              AND COALESCE(s.tyres_changed, 0) = 0 AND COALESCE(s.repair_s, 0) = 0 AND COALESCE(s.opt_repair_s, 0) = 0
            """, carId).Select(r => (StopLabel(r, 2), Dbl(r[0]) ?? 0, Dbl(r[1]) ?? 0))];
    }

    /// <summary>His box in and launch times in one car, anywhere (builder version 4, 12-11).</summary>
    public static List<(string When, double BoxInS, double LaunchS)> BoxTimes(RaceDb db, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows($"""
            SELECT s.box_in_s, s.launch_s, {StopWhen} FROM stops s {StopJoin}
            WHERE e.car_id = $p0 AND s.car_idx = e.my_car_idx AND s.box_in_s IS NOT NULL AND s.launch_s IS NOT NULL
            """, carId).Select(r => (StopLabel(r, 2), Dbl(r[0]) ?? 0, Dbl(r[1]) ?? 0))];
    }

    /// <summary>Own stops enough to leave the other cars' out.</summary>
    public const int EnoughOwnStops = 3;

    /// <summary>His own stops once there are <see cref="EnoughOwnStops"/>, else every car's. The lane is the track's, but
    /// only his repairs are recorded: at the Glen on 12-15 damaged cars limping in (up to 462 s) took the median from his 29
    /// to 49 s, and every strategy's stops with it.</summary>
    public static List<Point> OwnFirst(IReadOnlyList<(Point Stop, bool Mine)> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        bool own = stops.Count(s => s.Mine) >= EnoughOwnStops;
        return [.. stops.Where(s => s.Mine || !own).Select(s => s.Stop)];
    }

    /// <summary>Pit lane at the limit, no stop: green stops at a track (<see cref="OwnFirst"/>). Not a stop with repairs
    /// (12-13: the Glen test drive's two, 41 and 85 s against 29 s, a damaged car's slow lane).</summary>
    public static List<Point> DriveThroughs(RaceDb db, int trackId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return OwnFirst([.. db.Rows($"""
            SELECT s.drive_through_s, {StopWhen}, CASE WHEN s.car_idx = e.my_car_idx THEN 'you' ELSE d.name END, s.car_idx = e.my_car_idx FROM stops s {StopJoin}
            LEFT JOIN drivers d ON d.recording = s.recording AND d.subsession_id = s.subsession_id AND d.session_num = s.session_num
                AND d.car_idx = s.car_idx
            WHERE e.track_id = $p0 AND s.caution = 0 AND s.from_track = 1 AND s.drive_through_s > 0
              AND COALESCE(s.repair_s, 0) = 0 AND COALESCE(s.opt_repair_s, 0) = 0
            LIMIT 1000
            """, trackId).Select(r => (Stop: new Point(StopLabel(r, 1) + (r[4] is string who && who.Length > 0 ? $", {who}" : ""), Int(r[3]) ?? 0, Dbl(r[0]) ?? 0), Mine: Int(r[5]) == 1))
            .Where(p => p.Stop.Value > 0)]);
    }

    /// <summary>"12-08 17:42 Race" from a recording's name (its local start, yyyyMMdd-HHmmss) and a session type.</summary>
    public static string When(string recording, string type)
    {
        ArgumentNullException.ThrowIfNull(recording);
        string day = recording.Length >= 13 && recording[8] == '-' ? $"{recording[4..6]}-{recording[6..8]} {recording[9..11]}:{recording[11..13]}" : recording;
        return type.Length > 0 ? $"{day} {type}" : day;
    }

    /// <summary>The columns every stop read adds for its evidence line: recording, session type, lap.</summary>
    private const string StopWhen = "s.recording, ss.type, s.lap";

    private const string StopJoin = """
        JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
        LEFT JOIN sessions ss ON ss.recording = s.recording AND ss.subsession_id = s.subsession_id AND ss.session_num = s.session_num
        """;

    private static string StopLabel(object?[] r, int at) =>
        When(r[at] as string ?? "", r[at + 1] as string ?? "") + (Int(r[at + 2]) is { } lap ? $", lap {lap}" : "");

    private static DbLap ToLap(object?[] r) => new(
        (string)r[0]!, Int(r[1]) ?? 0, Int(r[2]) ?? -1, Int(r[3]) ?? 0, Dbl(r[4]) is > 0 and { } t ? t : null, Dbl(r[5]),
        Green: Int(r[6]) == 0 && Int(r[7]) == 0, Int(r[8]) ?? 0, Int(r[9]) ?? 1) { SubsessionId = Int(r[10]) ?? 0 };

    private static DbRace ToRace(object?[] r) => new(
        (string)r[0]!, Int(r[1]) ?? 0, Int(r[2]) ?? -1, Dbl(r[3]), Int(r[4]), Dbl(r[5]), Int(r[6]), Int(r[7]), Dbl(r[8]),
        r[9] as string ?? "", Dbl(r[10]) ?? 0);

    public static int? Int(object? v) => v is null ? null : Convert.ToInt32(v, CultureInfo.InvariantCulture);

    public static double? Dbl(object? v) => v is null ? null : Convert.ToDouble(v, CultureInfo.InvariantCulture);
}
