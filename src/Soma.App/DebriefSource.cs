namespace Soma.App;

/// <summary>A session he drove, for the Debrief tab's picker (12-18, his): races, qualifying, practice and test drives.</summary>
internal sealed record DebriefSession(string Recording, long SubsessionId, int SessionNum, string Type, string Track, string Car,
    string StartedUtc, bool TestDrive, int Laps, int TrackId);

/// <summary>Where he finished a race and where he started, in his class (his, 12-25: "I have no idea what position I finished in").
/// <paramref name="Overall"/>: over every class, null in a one-class race. <paramref name="IRatingChange"/>: Soma's estimate, null without ratings.</summary>
internal sealed record DebriefFinish(int Place, int? Started, int Of, int? Overall, double? IRatingChange);

internal sealed record DebriefStop(int Lap, double? LaneS, double? StoppedS, double? FuelAddedL, int TyresChanged,
    double?[] TreadLeft, double? RepairS, double? OptRepairS)
{
    /// <summary>Optional repair done before he left (builder 9, 12-20); null before, or none on offer.</summary>
    public double? OptRepairDoneS { get; init; }

    /// <summary>Came in under a black flag that came out since the stop before (12-24: a drive-through read as a stop).</summary>
    public bool BlackFlag { get; init; }

    /// <summary>When he reached pit road, the session's clock (s); null when races.db has none.</summary>
    public double? InAtS { get; init; }
}

internal sealed record DebriefIncident(int Lap, double LapPct, int Added, int Total);

/// <summary>His pace against his class: typical (the median of timed green laps off pit road) and best, with places.</summary>
internal sealed record DebriefPace(double? MyTypicalS, int? TypicalPlace, int TypicalOf, double? ClassMiddleS, double? ClassTopS,
    double? MyBestS, int? BestPlace, int BestOf, double? ClassBestS, List<DebriefTypical> Board);

/// <summary>A car on his class's board of typical laps, quickest first (12-22, his: "this should show it as a leaderboard, i
/// do like the graph display too"): the strip and the table read the same rows. <paramref name="BestS"/>: its best lap in the
/// same laps (iRacing's session best when wet and dry aren't apart); <paramref name="Laps"/>: the green laps the typical
/// is the median of.</summary>
internal sealed record DebriefTypical(string Name, double TypicalS, double? BestS, int Laps, bool Me);

/// <summary>A driver of his class to lay his laps against (12-25), in finishing order; <paramref name="Place"/> in class, null when
/// iRacing gives none.</summary>
internal sealed record DebriefRival(int CarIdx, int? Place, string Name, int Laps);

/// <summary>His laps against one of them: every lap of both for the chart, his laps with theirs beside, and the medians by stint or third.</summary>
internal sealed record DebriefVersus(DebriefRival Rival, List<VersusLap> Mine, List<VersusLap> Theirs, List<VersusRow> Rows, VersusSplit Split)
{
    /// <summary>The other's place in class at the end of each lap (12-25); none outside a race.</summary>
    public List<LapPlace> TheirPlaces { get; init; } = [];
}

internal sealed record DebriefReport(DebriefSession Session, double? TrackLengthM, double? TankL, List<DebriefLap> Laps,
    List<DebriefRun> Runs, List<DebriefStop> Stops, List<DebriefIncident> Incidents, DebriefPace Pace, double FuelCostSPerKg)
{
    /// <summary>His pace in the wet laps, when the session had both (12-20, E7: <see cref="Pace"/> is then the dry laps');
    /// null when it was all one or the other.</summary>
    public DebriefPace? PaceWet { get; init; }

    /// <summary><see cref="FuelCostSPerKg"/> is measured from his fuel plans at this track and car (12-19), not the panel's
    /// placeholder; the page says which (12-22).</summary>
    public bool FuelCostMeasured { get; init; }

    /// <summary>His incidents this session, the Incidents tile's count (<see cref="DebriefSource.HisIncidents"/>).</summary>
    public int IncidentsTotal { get; init; }

    /// <summary>His tread at the session's last reading, % (LF, RF, LR, RR; builder 11, 12-23): after the flag in a race, the
    /// set as it finished. Null before builder 11.</summary>
    public double?[]? TreadEnd { get; init; }

    /// <summary>His tyres lap by lap (12-28, his): laps on the set and the tread left, from the readings; one per lap in
    /// <see cref="DebriefReport.Laps"/>.</summary>
    public List<TyreAgeLap> Tyres { get; init; } = [];

    public double SlowPercent { get; init; } = Debrief.DefaultSlowPercent;

    /// <summary>The track's sections (12-20: his, or Soma's picks from every session there), his times through them this
    /// session, and each run's windows (12-19); no times before builder 8.</summary>
    public List<DebriefSection> Sections { get; init; } = [];

    /// <summary>The sections are his, edited on the Track tab.</summary>
    public bool SectionsMine { get; init; }

    public List<DebriefSectionLap> SectionLaps { get; init; } = [];

    public List<DebriefSectionRun> SectionRuns { get; init; } = [];

    /// <summary>His class's other drivers with a lap (12-25); none in a test drive.</summary>
    public List<DebriefRival> Rivals { get; init; } = [];

    /// <summary>Null when it isn't a race, or he has no finishing place.</summary>
    public DebriefFinish? Finish { get; init; }

    /// <summary>What only a race has (12-25); null in any other session.</summary>
    public DebriefRace? Race { get; init; }
}

/// <summary>The Debrief's weather (12-25, his), read from the recording: races.db has no wind.</summary>
internal sealed class WeatherSource(Func<string, string?> folderOf)
{
    private readonly RecordingReads<List<WeatherSample>> _samples = new(folderOf,
        (dir, key) => WeatherReader.Read(dir, key.SubsessionId, key.SessionNum));

    /// <summary>Lined up with the debrief's runs and sections; null when he never drove in the session.</summary>
    public SessionWeather? Report(SessionKey key, DebriefReport debrief)
    {
        ArgumentNullException.ThrowIfNull(debrief);
        return SessionWeather.Of(_samples.Get(key), debrief.Runs, debrief.Sections);
    }
}

/// <summary>The Debrief tab's data from races.db (12-18, his: "a page that fills in from session data").</summary>
internal sealed class DebriefSource(string dbPath)
{
    /// <summary>Rule 3: sessions the picker lists, newest first.</summary>
    public const int MaxSessions = 500;

    /// <summary>Rule 3: drivers read for one session's board (iRacing's grids stay under 64).</summary>
    public const int MaxDrivers = 64;

    private const string SessionsSql = """
        SELECT s.recording, s.subsession_id, s.session_num, s.type, e.track, e.track_config, e.car, e.started_utc,
               (SELECT COUNT(*) FROM laps l WHERE l.recording = s.recording AND l.subsession_id = s.subsession_id
                  AND l.session_num = s.session_num AND l.car_idx = e.my_car_idx) AS my_laps, e.track_id
        FROM sessions s JOIN events e ON e.recording = s.recording AND e.subsession_id = s.subsession_id
        """;

    public List<DebriefSession> Sessions()
    {
        using var db = new RaceDb(dbPath);
        return [.. db.Rows(SessionsSql + " ORDER BY e.started_utc DESC, s.session_num DESC").Select(SessionOf).Where(s => s.Laps > 0).Take(MaxSessions)];
    }

    /// <summary>His fastest clean laps at a track, fastest first, to redraw its map from (01-01, his): green, off pit road, past
    /// lap 1, in his car; at most <paramref name="max"/>.</summary>
    public List<MapLap> MapLaps(int trackId, int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(trackId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(max);
        using var db = new RaceDb(dbPath);
        return [.. db.Rows("""
            SELECT l.recording, l.session_num, l.crossed_at_s, l.lap_time_s FROM laps l
            JOIN events e ON e.recording = l.recording AND e.subsession_id = l.subsession_id
            WHERE e.track_id = $p0 AND l.car_idx = e.my_car_idx AND l.lap > 1 AND l.lap_time_s > 0 AND l.crossed_at_s > 0
              AND l.pit_road = 0 AND l.caution = 0
            ORDER BY l.lap_time_s LIMIT $p1
            """, trackId, Math.Min(max, TrackMaps.MaxRedrawLaps))
            .Select(r => (Recording: r[0] as string ?? "", Num: BriefingData.Int(r[1]) ?? 0, At: BriefingData.Dbl(r[2]) ?? 0, Lap: BriefingData.Dbl(r[3]) ?? 0))
            .Select(r => new MapLap(r.Recording, r.Num, r.At - r.Lap, r.At, r.Lap))];
    }

    /// <summary>Every track in races.db as "track · config" (the Track tab lists them before their map is traced, 12-19).</summary>
    public List<(int Id, string Name)> Tracks()
    {
        using var db = new RaceDb(dbPath);
        return [.. db.Rows("SELECT DISTINCT track_id, track, track_config FROM events WHERE track_id > 0")
            .Take(TrackMaps.MaxOptions)
            .Select(r => (BriefingData.Int(r[0]) ?? 0, r[2] is string config && config.Length > 0 ? $"{r[1]} · {config}" : r[1] as string ?? ""))];
    }

    private static DebriefSession SessionOf(object?[] r) => new(
        (string)r[0]!, Convert.ToInt64(r[1], System.Globalization.CultureInfo.InvariantCulture), BriefingData.Int(r[2]) ?? 0,
        r[3] as string ?? "", r[5] is string config && config.Length > 0 ? $"{r[4]} · {config}" : r[4] as string ?? "",
        r[6] as string ?? "", r[7] as string ?? "",
        Convert.ToInt64(r[1], System.Globalization.CultureInfo.InvariantCulture) == 0, BriefingData.Int(r[8]) ?? 0,
        BriefingData.Int(r[9]) ?? 0);

    /// <summary>Soma's sections for a track (12-20), from every session there.</summary>
    public List<double> AutoSections(int trackId)
    {
        using var db = new RaceDb(dbPath);
        return TrackSectionsSource.Auto(db, trackId);
    }

    /// <summary>One session's debrief; null when races.db doesn't have it.</summary>
    public DebriefReport? Report(string recording, long subsessionId, int sessionNum, double fuelCostSPerKg,
        double slowPercent = Debrief.DefaultSlowPercent, RunPlanRules? rules = null, Func<int, double[]>? turns = null, IReadOnlyList<TrackSectionsSaved>? sections = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recording);
        ArgumentOutOfRangeException.ThrowIfNegative(sessionNum);
        using var db = new RaceDb(dbPath);
        object[] key = [recording, subsessionId, sessionNum];
        if (db.Rows(SessionsSql + " WHERE s.recording = $p0 AND s.subsession_id = $p1 AND s.session_num = $p2", key).FirstOrDefault() is not { } row
            || db.Rows("SELECT my_car_idx, track_length_m, fuel_max_l, track_id, car_id FROM events WHERE recording = $p0 AND subsession_id = $p1",
                recording, subsessionId).FirstOrDefault() is not { } ev)
        {
            return null;
        }
        int me = BriefingData.Int(ev[0]) ?? -1;
        bool fuelCostMeasured = false;
        // His fuel plans' measured cost at this track and car over the placeholder (12-19), as the briefing does.
        if (rules is not null && BriefingSource.MeasuredFuelCost(db, BriefingData.Int(ev[3]) ?? 0, BriefingData.Int(ev[4]) ?? 0, rules, slowPercent) is { } measured)
        {
            fuelCostSPerKg = Math.Max(0, measured);
            fuelCostMeasured = true;
        }
        List<DebriefLap> laps = Laps(db, key, me);
        int trackId = BriefingData.Int(ev[3]) ?? 0;
        double[] turnPcts = turns?.Invoke(trackId) ?? [];
        List<DebriefRun> runs = Debrief.Runs(laps, fuelCostSPerKg, slowPercent);
        // The track's sections, his or Soma's (12-20), timed from his line crossings this session.
        (List<double> cuts, bool mine) = TrackSectionsSource.For(db, trackId, sections ?? []);
        List<DebriefSection> trackSections = DebriefSections.Of(cuts, turnPcts);
        List<DebriefSectionLap> sectionLaps = DebriefSections.Laps(Crossings(db, key, me),
            LineGrid.For(BriefingData.Dbl(ev[1]) ?? 0), trackSections);
        List<DebriefStop> stops = Stops(db, key, me);
        double?[]? treadEnd = TreadEnd(db, key);
        return new DebriefReport(SessionOf(row), BriefingData.Dbl(ev[1]), BriefingData.Dbl(ev[2]), laps, runs,
            stops, Incidents(db, key), Pace(db, key, me, laps, Both(laps) ? false : null), fuelCostSPerKg)
        {
            PaceWet = Both(laps) ? Pace(db, key, me, laps, wet: true) : null,
            FuelCostMeasured = fuelCostMeasured,
            IncidentsTotal = HisIncidents(db, key),
            TreadEnd = treadEnd,
            Tyres = TyreAge.Of([.. laps.Select(l => l.Lap)], TreadReadings(stops, treadEnd, laps, FirstLineS(db, key, me))),
            SlowPercent = slowPercent,
            Sections = trackSections,
            SectionsMine = mine,
            SectionLaps = sectionLaps,
            SectionRuns = DebriefSections.Windows(runs, sectionLaps, trackSections.Count, slowPercent),
            Rivals = Rivals(db, key, me),
            Finish = Finish(db, key, me),
            Race = DebriefRace.Of(db, key, me),
        };
    }

    /// <summary>His laps against another driver of his class (his, 12-25); null when races.db doesn't have the session or that car isn't
    /// one of its <see cref="DebriefReport.Rivals"/>.</summary>
    public DebriefVersus? Against(string recording, long subsessionId, int sessionNum, int carIdx)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recording);
        ArgumentOutOfRangeException.ThrowIfNegative(sessionNum);
        using var db = new RaceDb(dbPath);
        object[] key = [recording, subsessionId, sessionNum];
        if (db.Rows("SELECT my_car_idx FROM events WHERE recording = $p0 AND subsession_id = $p1", recording, subsessionId).FirstOrDefault() is not { } ev
            || BriefingData.Int(ev[0]) is not { } me || Rivals(db, key, me).Find(r => r.CarIdx == carIdx) is not { } rival)
        {
            return null;
        }
        List<VersusLap> mine = VersusLaps(db, key, me), theirs = VersusLaps(db, key, carIdx);
        return new DebriefVersus(rival, mine, theirs, Versus.Rows(mine, theirs),
            Versus.Split(mine, theirs, VersusStops(db, key, me), VersusStops(db, key, carIdx)))
        {
            TheirPlaces = DebriefRace.PlacesOf(db, key, carIdx),
        };
    }

    /// <summary>His place at the end and at the start, counted in his class (iRacing's starting place is over every class).</summary>
    private static DebriefFinish? Finish(RaceDb db, object[] key, int me)
    {
        List<object?[]> field = [.. db.Rows("""
            SELECT car_idx, car_class_id, start_position, finish_position FROM drivers
            WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2
            """, key).Take(MaxDrivers)];
        if (db.Rows("SELECT type, finish_class_position, irating_change_est FROM sessions WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2", key)
                .FirstOrDefault() is not { } session
            || !SessionTypes.Parse(session[0] as string ?? "").IsRace() || BriefingData.Int(session[1]) is not (> 0 and { } place)
            || field.Find(d => BriefingData.Int(d[0]) == me) is not { } mine)
        {
            return null;
        }
        List<object?[]> cls = [.. field.Where(d => BriefingData.Int(d[1]) == BriefingData.Int(mine[1]))];
        int? started = BriefingData.Int(mine[2]) is > 0 and { } start ? cls.Count(d => BriefingData.Int(d[2]) is > 0 and { } s && s <= start) : null;
        return new DebriefFinish(place, started, cls.Count, cls.Count < field.Count ? BriefingData.Int(mine[3]) : null, BriefingData.Dbl(session[2]));
    }

    /// <summary>His class in finishing order (those iRacing gives no place last), without him; the place counts him.</summary>
    private static List<DebriefRival> Rivals(RaceDb db, object[] key, int me) =>
        [.. db.Rows($"""
            SELECT d.car_idx, d.finish_position, d.name, (SELECT COUNT(*) FROM laps l WHERE l.recording = $p0 AND l.subsession_id = $p1
              AND l.session_num = $p2 AND l.car_idx = d.car_idx) FROM drivers d
            WHERE d.recording = $p0 AND d.subsession_id = $p1 AND d.session_num = $p2 AND d.car_class_id IS {Class}
            ORDER BY d.finish_position IS NULL, d.finish_position, d.name
            """, [.. key, me]).Take(MaxDrivers).Select((r, i) => new DebriefRival(BriefingData.Int(r[0]) ?? -1,
                BriefingData.Int(r[1]) is null ? null : i + 1, r[2] as string is { Length: > 0 } name ? name : $"Car {r[0]}", BriefingData.Int(r[3]) ?? 0))
            .Where(r => r.CarIdx != me && r.Laps > 0)];

    private static List<VersusStop> VersusStops(RaceDb db, object[] key, int car) =>
        [.. db.Rows("""
            SELECT lap, in_at_s, COALESCE(out_at_s, in_at_s + lane_s, in_at_s), COALESCE(stopped_s, 0) FROM stops WHERE recording = $p0
              AND subsession_id = $p1 AND session_num = $p2 AND car_idx = $p3 AND in_at_s IS NOT NULL ORDER BY in_at_s
            """, [.. key, car]).Take(Debrief.MaxLaps).Select(r => new VersusStop(BriefingData.Int(r[0]) ?? 0, BriefingData.Dbl(r[1]) ?? 0,
                BriefingData.Dbl(r[2]) ?? 0, BriefingData.Dbl(r[3]) ?? 0))];

    /// <summary>A car's laps in time order; in a race, none after its finish (Langley 12-25: the winner's lap 36 of 35, 23.5 s, is his way
    /// back to the pits).</summary>
    private static List<VersusLap> VersusLaps(RaceDb db, object[] key, int car)
    {
        List<VersusLap> laps = [.. db.Rows("""
            SELECT lap, crossed_at_s, lap_time_s, pit_road, caution, stint_lap FROM laps WHERE recording = $p0 AND subsession_id = $p1
              AND session_num = $p2 AND car_idx = $p3 AND crossed_at_s IS NOT NULL
              AND lap <= COALESCE((SELECT d.laps_complete FROM drivers d JOIN sessions s ON s.recording = d.recording AND s.subsession_id = d.subsession_id
                AND s.session_num = d.session_num WHERE d.recording = $p0 AND d.subsession_id = $p1 AND d.session_num = $p2 AND d.car_idx = $p3
                AND s.type = 'Race' AND d.laps_complete > 0), lap)
            ORDER BY crossed_at_s
            """, [.. key, car]).Take(Debrief.MaxLaps).Select(r => new VersusLap(BriefingData.Int(r[0]) ?? 0, BriefingData.Dbl(r[1]) ?? 0,
                BriefingData.Dbl(r[2]), BriefingData.Int(r[3]) == 1, BriefingData.Int(r[4]) == 1, BriefingData.Int(r[5]) ?? 0))];
        double tow = TowLap.UnderS(laps.Select(l => l.TimeS));
        return [.. laps.Select(l => l.TimeS < tow ? l with { TimeS = null } : l)];
    }

    private static List<DebriefLap> Laps(RaceDb db, object[] key, int me)
    {
        List<DebriefLap> laps = [.. db.Rows("""
            SELECT lap, lap_time_s, pit_road, caution, stint_lap, fuel_l, incidents, wetness, wet_tyres FROM laps
            WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2 AND car_idx = $p3 ORDER BY lap
            """, [.. key, me]).Take(Debrief.MaxLaps)
            .Select(r => LapOf(r) with { Wet = DbLap.IsWet(BriefingData.Int(r[7]) ?? 0) || BriefingData.Int(r[8]) == 1 })]; // or on wets (E4)
        double tow = TowLap.UnderS(laps.Select(l => l.TimeS));
        return [.. laps.Select(l => l.TimeS < tow ? l with { TimeS = null } : l)]; // towed: a lap, but not a time
    }

    /// <summary>A lap row (lap, lap_time_s, pit_road, caution, stint_lap, fuel_l, incidents) as the Debrief reads it; the
    /// briefing's run plans read the same (12-19).</summary>
    public static DebriefLap LapOf(object?[] r)
    {
        ArgumentNullException.ThrowIfNull(r);
        return new DebriefLap(BriefingData.Int(r[0]) ?? 0, BriefingData.Dbl(r[1]), BriefingData.Int(r[2]) == 1, BriefingData.Int(r[3]) == 1,
            BriefingData.Int(r[4]) ?? 0, BriefingData.Dbl(r[5]), BriefingData.Int(r[6]) ?? 0);
    }

    /// <summary>His timing line crossings in the session, in time order (12-20).</summary>
    private static List<LineCrossing> Crossings(RaceDb db, object[] key, int me) =>
        [.. db.Rows("""
            SELECT line, at_s, caution, pit, lap FROM lap_lines
            WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2 AND car_idx = $p3 ORDER BY at_s
            """, [.. key, me]).Take(CarTrack.MaxLaps * LineGrid.MaxCount).Select(r => new LineCrossing(BriefingData.Int(r[0]) ?? -1,
            BriefingData.Dbl(r[1]) ?? 0, BriefingData.Int(r[2]) == 1, BriefingData.Int(r[3]) == 1, BriefingData.Int(r[4]) ?? 0))];

    private static List<DebriefStop> Stops(RaceDb db, object[] key, int me) =>
        [.. db.Rows("""
            SELECT lap, lane_s, stopped_s, fuel_added_l, tyres_changed, wear_lf, wear_rf, wear_lr, wear_rr, repair_s, opt_repair_s,
              opt_repair_done_s, in_at_s,
              EXISTS (SELECT 1 FROM flags f WHERE f.recording = $p0 AND f.subsession_id = $p1 AND f.session_num = $p2 AND f.car_idx = $p3
                AND f.flag = 'black' AND f.at_s < stops.in_at_s AND f.at_s > COALESCE((SELECT MAX(b.in_at_s) FROM stops b
                WHERE b.recording = $p0 AND b.subsession_id = $p1 AND b.session_num = $p2 AND b.car_idx = $p3 AND b.in_at_s < stops.in_at_s), -1))
              FROM stops
            WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2 AND car_idx = $p3 ORDER BY in_at_s
            """, [.. key, me]).Take(Debrief.MaxLaps).Select(r => new DebriefStop(BriefingData.Int(r[0]) ?? 0, BriefingData.Dbl(r[1]),
            BriefingData.Dbl(r[2]), BriefingData.Dbl(r[3]), BriefingData.Int(r[4]) ?? 0,
            [BriefingData.Dbl(r[5]), BriefingData.Dbl(r[6]), BriefingData.Dbl(r[7]), BriefingData.Dbl(r[8])], BriefingData.Dbl(r[9]), BriefingData.Dbl(r[10]))
            {
                OptRepairDoneS = BriefingData.Dbl(r[11]),
                InAtS = BriefingData.Dbl(r[12]),
                BlackFlag = BriefingData.Int(r[13]) == 1,
            })];

    /// <summary>When he first crossed the line in the session; null before he has.</summary>
    private static double? FirstLineS(RaceDb db, object[] key, int me) =>
        db.Rows("""
            SELECT MIN(crossed_at_s) FROM laps WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2 AND car_idx = $p3
            """, [.. key, me]).FirstOrDefault() is { } r ? BriefingData.Dbl(r[0]) : null;

    /// <summary>His tread readings in time order: each stop's (the tyres that came in), then the session's last, after his last lap.</summary>
    private static List<TreadReading> TreadReadings(List<DebriefStop> stops, double?[]? end, List<DebriefLap> laps, double? firstLineS)
    {
        List<TreadReading> readings = [.. stops.Take(TyreAge.MaxReadings - 1).Select(s =>
            new TreadReading(TyreAge.ReadAfter(Math.Max(0, s.Lap), s.InAtS, firstLineS), s.TreadLeft, s.TyresChanged))];
        if (end is { Length: TyreAge.Tyres } && laps.Count > 0)
        {
            readings.Add(new TreadReading(laps.Max(l => l.Lap), end, 0));
        }
        return readings;
    }

    private static double?[]? TreadEnd(RaceDb db, object[] key) =>
        db.Rows("""
            SELECT tread_end_lf, tread_end_rf, tread_end_lr, tread_end_rr FROM sessions
            WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2
            """, key).FirstOrDefault() is { } r && BriefingData.Dbl(r[0]) is not null
            ? [BriefingData.Dbl(r[0]), BriefingData.Dbl(r[1]), BriefingData.Dbl(r[2]), BriefingData.Dbl(r[3])]
            : null;

    /// <summary>His incidents this session (12-26, left from the incidents fix): the session's count, or the last total Soma logged
    /// when that's higher. The log can miss the count (12-08's second server: a lone qualifying counted 1, nothing logged); two
    /// older practices' counts read 0 with 2 and 3 logged. The tile and the count against the field both read it.</summary>
    internal static int HisIncidents(RaceDb db, object[] key)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(key);
        const string inSession = "recording = $p0 AND subsession_id = $p1 AND session_num = $p2";
        int session = db.Rows($"SELECT incidents FROM sessions WHERE {inSession}", key).FirstOrDefault() is { } s ? BriefingData.Int(s[0]) ?? 0 : 0;
        int logged = db.Rows($"SELECT total FROM incidents WHERE {inSession} ORDER BY at_s DESC LIMIT 1", key).FirstOrDefault() is { } l
            ? BriefingData.Int(l[0]) ?? 0 : 0;
        return Math.Max(session, logged);
    }

    private static List<DebriefIncident> Incidents(RaceDb db, object[] key) =>
        [.. db.Rows("""
            SELECT lap, lap_pct, added, total FROM incidents
            WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2 ORDER BY at_s
            """, key).Take(Debrief.MaxLaps).Select(r => new DebriefIncident(BriefingData.Int(r[0]) ?? 0, BriefingData.Dbl(r[1]) ?? 0,
            BriefingData.Int(r[2]) ?? 0, BriefingData.Int(r[3]) ?? 0))];

    /// <summary>The session had wet laps and dry ones.</summary>
    private static bool Both(List<DebriefLap> laps) => laps.Any(l => l.Wet) && laps.Any(l => !l.Wet);

    private const string Class = """
        (SELECT car_class_id FROM drivers WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2 AND car_idx = $p3)
        """;

    /// <summary>A lap in the asked condition ($p4: null any, 1 wet, 0 dry): the track wet, or (his) on wets (12-20, E7).</summary>
    private static readonly string Condition = $"""
        AND ($p4 IS NULL OR (l.wetness >= {DbLap.FirstWet} OR COALESCE(l.wet_tyres, 0) = 1) = $p4)
        """;

    /// <summary>His class's green laps in the condition: car and time.</summary>
    private static List<(int Car, double Time)> ClassLaps(RaceDb db, object[] key, int me, bool? wet) =>
        [.. db.Rows($"""
            SELECT l.car_idx, l.lap_time_s FROM laps l JOIN drivers d ON d.recording = l.recording AND d.subsession_id = l.subsession_id
              AND d.session_num = l.session_num AND d.car_idx = l.car_idx
            WHERE l.recording = $p0 AND l.subsession_id = $p1 AND l.session_num = $p2 AND l.pit_road = 0 AND l.caution = 0
              AND l.lap_time_s > 0 AND d.car_class_id IS {Class} {Condition}
            """, [.. key, me, wet is { } w ? (w ? 1 : 0) : DBNull.Value]).Select(r => (BriefingData.Int(r[0]) ?? -1, BriefingData.Dbl(r[1]) ?? 0))];

    /// <summary>His class's best laps: iRacing's for the whole session, else each car's best green lap in the condition.</summary>
    private static List<(int Car, double Best)> ClassBests(RaceDb db, object[] key, int me, bool? wet, List<(int Car, double Time)> times) =>
        wet is null
            ? [.. db.Rows($"""
                SELECT car_idx, best_lap_s FROM drivers WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2
                  AND best_lap_s > 0 AND car_class_id IS {Class} ORDER BY best_lap_s
                """, [.. key, me]).Select(r => (BriefingData.Int(r[0]) ?? -1, BriefingData.Dbl(r[1]) ?? 0))]
            : [.. times.GroupBy(t => t.Car).Select(g => (g.Key, Best([.. g.Select(t => t.Time)]))).OrderBy(b => b.Item2)];

    /// <summary>The quickest lap that wasn't a tow.</summary>
    private static double Best(List<double> times)
    {
        double tow = TowLap.UnderS(times.Select(t => (double?)t));
        return times.Where(t => t >= tow).Min();
    }

    /// <summary>His class only (12-13, his: other classes are awareness, never a place). <paramref name="wet"/>: only wet or dry
    /// laps (12-20), null all of them.</summary>
    private static DebriefPace Pace(RaceDb db, object[] key, int me, List<DebriefLap> allLaps, bool? wet)
    {
        List<DebriefLap> laps = wet is { } w ? [.. allLaps.Where(l => l.Wet == w)] : allLaps;
        List<(int Car, double Time)> times = ClassLaps(db, key, me, wet);
        Dictionary<int, double?> typical = times.GroupBy(t => t.Car)
            .ToDictionary(g => g.Key, g => Debrief.TypicalS([.. g.Select(t => t.Time)]));
        List<double> typicals = [.. typical.Values.OfType<double>().Order()];
        List<(int Car, double Best)> bests = ClassBests(db, key, me, wet, times);
        // A test drive may list nobody in drivers: his own laps, the same rule.
        double? mine = typical.GetValueOrDefault(me)
            ?? Debrief.TypicalS([.. laps.Where(l => l is { TimeS: > 0, PitRoad: false, Caution: false }).Select(l => l.TimeS!.Value)]);
        double? myBest = bests.FirstOrDefault(b => b.Car == me) is { Best: > 0 } b0 ? b0.Best
            : laps.Where(l => l is { TimeS: > 0, PitRoad: false }).Select(l => l.TimeS).Min();
        List<DebriefTypical> board = Board(typical, times, bests, Names(db, key), me);
        if (mine is { } mt && !board.Any(r => r.Me))
        {
            // A test drive may list nobody in drivers: his row from his own laps.
            board.Add(new DebriefTypical("You", mt, myBest, laps.Count(l => l is { TimeS: > 0, PitRoad: false, Caution: false }), Me: true));
            board.Sort((a, b) => a.TypicalS.CompareTo(b.TypicalS));
        }
        return new DebriefPace(mine, mine is { } m ? typicals.Count(t => t < m) + 1 : null, typicals.Count,
            Briefing.Median(typicals), typicals.Count > 0 ? typicals[0] : null,
            myBest, myBest is { } mb ? bests.Count(b => b.Best < mb) + 1 : null, bests.Count,
            bests.Count > 0 ? bests[0].Best : null, board);
    }

    /// <summary>The session's drivers by car, for the board's names.</summary>
    private static Dictionary<int, string> Names(RaceDb db, object[] key) =>
        db.Rows("""
            SELECT car_idx, name FROM drivers WHERE recording = $p0 AND subsession_id = $p1 AND session_num = $p2
            """, key).Take(MaxDrivers).Select(r => (Car: BriefingData.Int(r[0]) ?? -1, Name: r[1] as string))
            .Where(d => d.Name is { Length: > 0 }).GroupBy(d => d.Car).ToDictionary(g => g.Key, g => g.First().Name!);

    /// <summary>Every car of his class with a typical lap, quickest first, with its best and the laps counted.</summary>
    private static List<DebriefTypical> Board(Dictionary<int, double?> typical, List<(int Car, double Time)> times,
        List<(int Car, double Best)> bests, Dictionary<int, string> names, int me)
    {
        ArgumentNullException.ThrowIfNull(typical);
        ArgumentNullException.ThrowIfNull(names);
        Dictionary<int, double> best = bests.GroupBy(b => b.Car).ToDictionary(g => g.Key, g => g.Min(b => b.Best));
        Dictionary<int, int> counted = times.GroupBy(t => t.Car).ToDictionary(g => g.Key, g => g.Count());
        return [.. typical.Where(t => t.Value is not null).Select(t => new DebriefTypical(
                names.GetValueOrDefault(t.Key) ?? $"Car {t.Key}", t.Value!.Value,
                best.TryGetValue(t.Key, out double b) ? b : null, counted.GetValueOrDefault(t.Key), t.Key == me))
            .OrderBy(r => r.TypicalS)];
    }
}
