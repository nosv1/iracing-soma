namespace Soma.App;

/// <summary>The race database's tables (12-10). Times are seconds, temperatures °C, fuel litres;
/// session_time_s is iRacing's SessionTime (it restarts each session). NULL means not known.</summary>
internal static class RaceDbSchema
{
    /// <summary>Every table whose rows come from a recording (all carry <c>recording</c>).</summary>
    public static readonly IReadOnlyList<string> Tables = ["events", "sessions", "drivers", "laps", "stops", "incidents", "flags", "track_bins", "section_marks", "lap_lines", "tread"];

    /// <summary>An offline test drive has no server: SubSessionID 0 (12-10: a minute of GT3 on Daytona's oval
    /// read as a race). Computed from the row, so a database from before gets it without a rebuild.</summary>
    /// <summary>Builder version 4 (12-11): box in and launch per stop. Older databases get the columns.</summary>
    public const string AddBoxIn = "ALTER TABLE stops ADD COLUMN box_in_s REAL";
    public const string AddLaunch = "ALTER TABLE stops ADD COLUMN launch_s REAL";

    /// <summary>12-14: the clock at pit exit. Older databases get the column; their stops keep it empty (no rebuild).</summary>
    public const string AddOutEst = "ALTER TABLE stops ADD COLUMN out_est_s REAL";

    /// <summary>Builder version 9 (12-20): his optional repair done at a stop, and his laps on wet tyres.</summary>
    public const string AddOptDone = "ALTER TABLE stops ADD COLUMN opt_repair_done_s REAL";
    public const string AddWetTyres = "ALTER TABLE laps ADD COLUMN wet_tyres INTEGER";

    /// <summary>Builder version 11 (12-23): his tread at the session's last reading (after the flag in a race).</summary>
    public static readonly IReadOnlyList<string> AddTreadEnd =
        [.. new[] { "lf", "rf", "lr", "rr" }.Select(t => $"ALTER TABLE sessions ADD COLUMN tread_end_{t} REAL")];

    public const string AddOffline =
        "ALTER TABLE events ADD COLUMN offline INTEGER GENERATED ALWAYS AS (subsession_id = 0) VIRTUAL";

    public const string Create = """
        CREATE TABLE IF NOT EXISTS recordings (
            recording TEXT PRIMARY KEY, builder_version INTEGER NOT NULL, read_utc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS events (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_id INTEGER, series_id INTEGER,
            track_id INTEGER, track TEXT, track_config TEXT, category TEXT, track_length_m REAL, car TEXT,
            car_id INTEGER, my_car_idx INTEGER, fuel_max_l REAL, started_utc TEXT, 
            offline INTEGER GENERATED ALWAYS AS (subsession_id = 0) VIRTUAL);
        CREATE TABLE IF NOT EXISTS sessions (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL, type TEXT,
            laps_total INTEGER, time_total_s REAL, weather_type TEXT, skies TEXT, air_temp_start_c REAL,
            track_temp_start_c REAL, track_temp_end_c REAL, wetness_max INTEGER, declared_wet INTEGER,
            fuel_start_l REAL, fuel_end_l REAL, start_position INTEGER, finish_position INTEGER,
            finish_class_position INTEGER, laps_complete INTEGER, best_lap_s REAL, class_best_lap_s REAL,
            incidents INTEGER, reason_out TEXT, green_laps INTEGER, caution_laps INTEGER, field_size INTEGER,
            strength_of_field INTEGER, my_irating INTEGER, irating_line INTEGER, irating_change_est REAL,
            tread_end_lf REAL, tread_end_rf REAL, tread_end_lr REAL, tread_end_rr REAL);
        CREATE TABLE IF NOT EXISTS drivers (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL,
            car_idx INTEGER NOT NULL, user_id INTEGER, name TEXT, irating INTEGER, car_class_id INTEGER, car TEXT,
            start_position INTEGER, finish_position INTEGER, laps_complete INTEGER, best_lap_s REAL,
            incidents INTEGER, reason_out TEXT);
        CREATE TABLE IF NOT EXISTS laps (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL,
            car_idx INTEGER NOT NULL, lap INTEGER NOT NULL, crossed_at_s REAL, lap_time_s REAL, official INTEGER,
            position INTEGER, caution INTEGER, pit_road INTEGER, stint_lap INTEGER, fuel_l REAL, incidents INTEGER,
            track_temp_c REAL, air_temp_c REAL, wetness INTEGER, precipitation REAL, wet_tyres INTEGER);
        CREATE TABLE IF NOT EXISTS stops (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL,
            car_idx INTEGER NOT NULL, lap INTEGER, in_at_s REAL, out_at_s REAL, lane_s REAL, stopped_s REAL,
            caution INTEGER, from_track INTEGER, in_pct REAL, out_pct REAL, loss_s REAL, drive_through_s REAL,
            fuel_added_l REAL, tyres_changed INTEGER, repair_s REAL, opt_repair_s REAL,
            wear_lf REAL, wear_rf REAL, wear_lr REAL, wear_rr REAL, box_in_s REAL, launch_s REAL, out_est_s REAL,
            opt_repair_done_s REAL);
        CREATE TABLE IF NOT EXISTS tread (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL, reading TEXT NOT NULL,
            lap INTEGER, at_s REAL, tyre TEXT NOT NULL, inner REAL, middle REAL, outer REAL);
        CREATE TABLE IF NOT EXISTS incidents (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL,
            at_s REAL, lap INTEGER, lap_pct REAL, added INTEGER, total INTEGER);
        CREATE TABLE IF NOT EXISTS flags (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL,
            car_idx INTEGER, at_s REAL, lap INTEGER, flag TEXT);
        CREATE TABLE IF NOT EXISTS track_bins (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL,
            bin INTEGER NOT NULL, laps INTEGER NOT NULL, calm_10 INTEGER, calm_12 INTEGER, calm_13 INTEGER,
            calm_14 INTEGER, calm_15 INTEGER, calm_17 INTEGER);
        CREATE TABLE IF NOT EXISTS section_marks (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL, laps INTEGER NOT NULL,
            line INTEGER NOT NULL, ends INTEGER NOT NULL, brakes INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS lap_lines (
            recording TEXT NOT NULL, subsession_id INTEGER NOT NULL, session_num INTEGER NOT NULL, car_idx INTEGER NOT NULL,
            lap INTEGER NOT NULL, line INTEGER NOT NULL, at_s REAL NOT NULL, caution INTEGER NOT NULL, pit INTEGER NOT NULL);
        CREATE INDEX IF NOT EXISTS laps_by_session ON laps (subsession_id, session_num, car_idx);
        CREATE INDEX IF NOT EXISTS stops_by_session ON stops (subsession_id, session_num, car_idx);
        CREATE INDEX IF NOT EXISTS lap_lines_by_session ON lap_lines (recording, subsession_id, session_num, car_idx);
        CREATE VIEW IF NOT EXISTS track_sessions AS
            SELECT e.track, e.track_config, e.car, s.* FROM sessions s
            JOIN events e ON e.subsession_id = s.subsession_id AND e.recording = s.recording;
        """;
}
