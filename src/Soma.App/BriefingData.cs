using System.Globalization;

namespace Soma.App;

/// <summary>One car's lap in races.db, as the briefing reads it.</summary>
internal sealed record DbLap(string Recording, int SessionNum, int CarIdx, int Lap, double? TimeS, double? FuelL, bool Green, int Position, int Wetness)
{
    /// <summary>iRacing's TrackWetness: 1 dry, 2 mostly dry, 3 very lightly wet ... 7 extremely wet. Wet from 3
    /// (12-11: his call to split dry and wet; the line is Claude's, he has little wet running yet).</summary>
    public const int FirstWet = 3;

    public bool Wet => Wetness >= FirstWet;
}

/// <summary>A race session at a track and car in races.db.</summary>
internal sealed record DbRace(string Recording, int SessionNum, int MyCarIdx, double? FuelStartL, int? LapsTotal, double? TimeTotalS,
    int? Finish, int? FieldSize, double? IRatingChange, string Category, double TrackLengthM);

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

    /// <summary>His laps at a track and car, every session, oldest first.</summary>
    public static List<DbLap> MyLaps(RaceDb db, int trackId, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows("""
            SELECT l.recording, l.session_num, l.car_idx, l.lap, l.lap_time_s, l.fuel_l, l.caution, l.pit_road, l.position, l.wetness
            FROM laps l JOIN events e ON e.recording = l.recording AND e.subsession_id = l.subsession_id
            WHERE e.track_id = $p0 AND e.car_id = $p1 AND l.car_idx = e.my_car_idx
            ORDER BY e.started_utc, l.recording, l.session_num, l.lap
            """, trackId, carId).Select(ToLap)];
    }

    /// <summary>Every car's laps in one race session.</summary>
    public static List<DbLap> RaceLaps(RaceDb db, string recording, int sessionNum)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows("""
            SELECT recording, session_num, car_idx, lap, lap_time_s, fuel_l, caution, pit_road, position, wetness
            FROM laps WHERE recording = $p0 AND session_num = $p1 ORDER BY car_idx, lap
            """, recording, sessionNum).Select(ToLap)];
    }

    /// <summary>Each car's model in one recording (multi-class fields: the leaders and winner must be his car, 12-11).</summary>
    public static Dictionary<int, string> RaceCars(RaceDb db, string recording)
    {
        ArgumentNullException.ThrowIfNull(db);
        var cars = new Dictionary<int, string>();
        foreach (object?[] r in db.Rows("SELECT DISTINCT car_idx, car FROM drivers WHERE recording = $p0", recording))
        {
            if (Int(r[0]) is { } idx && r[1] is string car)
            {
                cars[idx] = car;
            }
        }
        return cars;
    }

    /// <summary>Race sessions, at a track and car, or everywhere when <paramref name="trackId"/> is 0.</summary>
    public static List<DbRace> Races(RaceDb db, int trackId, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows("""
            SELECT s.recording, s.session_num, e.my_car_idx, s.fuel_start_l, s.laps_total, s.time_total_s,
                   s.finish_position, s.field_size, s.irating_change_est, e.category, e.track_length_m
            FROM sessions s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
            WHERE s.type = 'Race' AND ($p0 = 0 OR (e.track_id = $p0 AND e.car_id = $p1))
            ORDER BY e.started_utc LIMIT 500
            """, trackId, carId).Select(ToRace)];
    }

    /// <summary>The length of his last qualifying session at a track and car: laps, or seconds when timed.</summary>
    public static (int? Laps, double? Seconds) LastQualifying(RaceDb db, int trackId, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        object?[]? row = db.Rows("""
            SELECT s.laps_total, s.time_total_s FROM sessions s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
            WHERE s.type LIKE '%Qualify%' AND e.track_id = $p0 AND e.car_id = $p1 ORDER BY e.started_utc DESC LIMIT 1
            """, trackId, carId).FirstOrDefault();
        return (Int(row?[0]) is > 0 and { } l ? l : null, Dbl(row?[1]) is > 0 and { } t ? t : null);
    }

    /// <summary>His fuel-only stops in one car, anywhere: litres added and seconds stopped (no tyres, no repairs).</summary>
    public static List<(double Litres, double StoppedS)> FuelStops(RaceDb db, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows("""
            SELECT s.fuel_added_l, s.stopped_s FROM stops s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
            WHERE e.car_id = $p0 AND s.car_idx = e.my_car_idx AND s.fuel_added_l > 0.5 AND s.stopped_s > 0
              AND COALESCE(s.tyres_changed, 0) = 0 AND COALESCE(s.repair_s, 0) = 0
            """, carId).Select(r => (Dbl(r[0]) ?? 0, Dbl(r[1]) ?? 0))];
    }

    /// <summary>His box in and launch times in one car, anywhere (builder version 4, 12-11).</summary>
    public static List<(double BoxInS, double LaunchS)> BoxTimes(RaceDb db, int carId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows("""
            SELECT s.box_in_s, s.launch_s FROM stops s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
            WHERE e.car_id = $p0 AND s.car_idx = e.my_car_idx AND s.box_in_s IS NOT NULL AND s.launch_s IS NOT NULL
            """, carId).Select(r => (Dbl(r[0]) ?? 0, Dbl(r[1]) ?? 0))];
    }

    /// <summary>Pit lane at the limit, no stop: every car's green stops at a track.</summary>
    public static List<double> DriveThroughs(RaceDb db, int trackId)
    {
        ArgumentNullException.ThrowIfNull(db);
        return [.. db.Rows("""
            SELECT s.drive_through_s FROM stops s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
            WHERE e.track_id = $p0 AND s.caution = 0 AND s.from_track = 1 AND s.drive_through_s > 0
            """, trackId).Select(r => Dbl(r[0]) ?? 0).Where(v => v > 0)];
    }

    private static DbLap ToLap(object?[] r) => new(
        (string)r[0]!, Int(r[1]) ?? 0, Int(r[2]) ?? -1, Int(r[3]) ?? 0, Dbl(r[4]) is > 0 and { } t ? t : null, Dbl(r[5]),
        Green: Int(r[6]) == 0 && Int(r[7]) == 0, Int(r[8]) ?? 0, Int(r[9]) ?? 1);

    private static DbRace ToRace(object?[] r) => new(
        (string)r[0]!, Int(r[1]) ?? 0, Int(r[2]) ?? -1, Dbl(r[3]), Int(r[4]), Dbl(r[5]), Int(r[6]), Int(r[7]), Dbl(r[8]),
        r[9] as string ?? "", Dbl(r[10]) ?? 0);

    public static int? Int(object? v) => v is null ? null : Convert.ToInt32(v, CultureInfo.InvariantCulture);

    public static double? Dbl(object? v) => v is null ? null : Convert.ToDouble(v, CultureInfo.InvariantCulture);
}
