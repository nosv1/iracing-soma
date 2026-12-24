using Microsoft.Data.Sqlite;

namespace Soma.Tests;

/// <summary>A session of races.db as <see cref="PitWindow"/> sees one, with what the score needs around it.</summary>
internal sealed record ScoredSession(string Recording, int SessionNum, string Track, bool Race, int MyCarIdx, double TankL,
    IReadOnlyList<CarRace> Cars, IReadOnlyDictionary<int, double> MyFuelByLap, FillRate? MyFill);

/// <summary>Reads the road sessions of races.db (the test copy).</summary>
internal static class PitWindowRaces
{
    /// <summary>Rule 2: far more than he has.</summary>
    private const int MaxSessions = 5000;

    private const string SessionsSql = """
        SELECT s.recording, s.subsession_id, s.session_num, e.track || ' ' || COALESCE(e.track_config, ''), s.type, e.my_car_idx,
            COALESCE(e.fuel_max_l, 0), e.offline
        FROM sessions s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
        WHERE e.category NOT LIKE '%Oval%' ORDER BY s.recording, s.session_num LIMIT $max
        """;

    private const string LapsSql = """
        SELECT car_idx, lap, crossed_at_s, lap_time_s, caution, pit_road, fuel_l FROM laps
        WHERE recording = $r AND subsession_id = $s AND session_num = $n AND crossed_at_s IS NOT NULL ORDER BY car_idx, crossed_at_s
        """;

    private const string StopsSql = """
        SELECT car_idx, in_at_s, out_at_s, out_pct, stopped_s, from_track, caution FROM stops
        WHERE recording = $r AND subsession_id = $s AND session_num = $n ORDER BY car_idx, in_at_s
        """;

    private const string DriversSql = """
        SELECT car_idx, car_class_id FROM drivers WHERE recording = $r AND subsession_id = $s AND session_num = $n
        """;

    /// <summary>His fuel-only stops in this car in earlier recordings, no repairs: what the briefing fits its fill from.</summary>
    private const string FillsSql = """
        SELECT s.fuel_added_l, s.stopped_s FROM stops s
        JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id AND e.my_car_idx = s.car_idx
        JOIN drivers d ON d.recording = s.recording AND d.subsession_id = s.subsession_id AND d.session_num = s.session_num AND d.car_idx = s.car_idx
        WHERE s.recording < $r AND s.fuel_added_l > 0 AND s.tyres_changed = 0 AND COALESCE(s.repair_s, 0) = 0 AND COALESCE(s.opt_repair_s, 0) = 0
            AND d.car = (SELECT m.car FROM drivers m JOIN events f ON f.recording = m.recording AND f.subsession_id = m.subsession_id AND f.my_car_idx = m.car_idx
                WHERE m.recording = $r AND m.subsession_id = $s AND m.session_num = $n)
        ORDER BY s.recording DESC, s.in_at_s DESC
        """;

    private sealed record Key(string Recording, long SubSession, int Num);

    /// <summary>Every road session, oldest first.</summary>
    public static List<ScoredSession> Read(string dbPath)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath, Pooling = false, Mode = SqliteOpenMode.ReadOnly }.ToString());
        db.Open();
        using SqliteCommand cmd = db.CreateCommand();
        cmd.CommandText = SessionsSql;
        cmd.Parameters.AddWithValue("$max", MaxSessions);
        var heads = new List<(Key Key, string Track, bool Race, int Me, double Tank)>();
        using (SqliteDataReader r = cmd.ExecuteReader())
        {
            while (r.Read())
            {
                bool race = r.GetString(4) == "Race" && r.GetInt32(7) == 0;
                heads.Add((new Key(r.GetString(0), r.GetInt64(1), r.GetInt32(2)), r.GetString(3).Trim(), race, r.GetInt32(5), r.GetDouble(6)));
            }
        }
        return [.. heads.Select(h => ReadOne(db, h.Key, h.Track, h.Race, h.Me, h.Tank))];
    }

    private static ScoredSession ReadOne(SqliteConnection db, Key key, string track, bool race, int me, double tankL)
    {
        Dictionary<int, int> classes = Rows(db, DriversSql, key, r => (r.GetInt32(0), r.IsDBNull(1) ? 0 : r.GetInt32(1)))
            .GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => g.First().Item2);
        List<(int Car, CarLine Line, double? Fuel)> lines = Rows(db, LapsSql, key, r =>
        {
            double? time = r.IsDBNull(3) ? null : r.GetDouble(3);
            bool pit = r.GetInt32(5) != 0;
            var line = new CarLine(r.GetInt32(1), r.GetDouble(2), time, time is > 0 && !pit && r.GetInt32(4) == 0, pit);
            return (r.GetInt32(0), line, r.IsDBNull(6) ? (double?)null : r.GetDouble(6));
        });
        ILookup<int, CarStop> stops = Rows(db, StopsSql, key, r => (Car: r.GetInt32(0), Stop: new CarStop(r.GetDouble(1), r.IsDBNull(2) ? null : r.GetDouble(2),
            r.IsDBNull(3) ? -1 : r.GetDouble(3), r.IsDBNull(4) ? 0 : r.GetDouble(4), r.GetInt32(5) != 0, r.GetInt32(6) != 0))).ToLookup(x => x.Car, x => x.Stop);
        List<CarRace> cars = [.. lines.GroupBy(l => l.Car)
            .Select(g => new CarRace(g.Key, classes.GetValueOrDefault(g.Key), [.. g.Select(x => x.Line)], [.. stops[g.Key]]))];
        Dictionary<int, double> fuel = lines.Where(l => l.Car == me && l.Line.Green && l.Fuel is not null)
            .GroupBy(l => l.Line.Lap).ToDictionary(g => g.Key, g => g.Last().Fuel!.Value);
        FillRate? fill = race ? Briefing.FitFill(Rows(db, FillsSql, key, r => (r.GetDouble(0), r.GetDouble(1)))) : null;
        return new ScoredSession(key.Recording, key.Num, track, race, me, tankL, cars, fuel, fill);
    }

    private static List<T> Rows<T>(SqliteConnection db, string sql, Key key, Func<SqliteDataReader, T> read)
    {
        using SqliteCommand cmd = db.CreateCommand();
#pragma warning disable CA2100 // one of the constants above
        cmd.CommandText = sql;
#pragma warning restore CA2100
        cmd.Parameters.AddWithValue("$r", key.Recording);
        cmd.Parameters.AddWithValue("$s", key.SubSession);
        cmd.Parameters.AddWithValue("$n", key.Num);
        using SqliteDataReader r = cmd.ExecuteReader();
        var rows = new List<T>();
        while (r.Read())
        {
            rows.Add(read(r));
        }
        return rows;
    }
}
