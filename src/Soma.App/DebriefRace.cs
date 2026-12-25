namespace Soma.App;

/// <summary>His iRating before the race, the field's strength and the line (12-25, his): the last place that still gains, 0 when even a
/// win loses. All Soma's sums.</summary>
internal sealed record DebriefRating(int Mine, int? StrengthOfField, int Line, double? Change);

/// <summary>The other cars of his class with a lap: their middle incident count, and how many had fewer than his.</summary>
internal sealed record DebriefFieldIncidents(double Middle, int Fewer, int Same, int Others);

/// <summary>His best lap in the event's qualifying, and its place in his class.</summary>
internal sealed record DebriefQualifying(double BestS, int Place, int Of, bool Wet);

/// <summary>A car of his class that was out before the end.</summary>
internal sealed record DebriefOut(string Name, int? Place, int Laps, DebriefOutWhy Why);

/// <summary>iRacing says only disconnected, disqualified or running; a car it calls running that never came round again, stopped.</summary>
internal enum DebriefOutWhy
{
    Stopped,
    Disconnected,
    Disqualified,
    NeverStarted,
}

/// <summary>What a race adds to the Debrief (12-25, his: "do each of those"): each part null or empty when races.db can't say.</summary>
internal sealed record DebriefRace(List<LapPlace> Places, DebriefRating? Rating, DebriefFieldIncidents? FieldIncidents,
    DebriefQualifying? Qualifying, List<DebriefOut> Out)
{
    private const string InSession = "recording = $p0 AND subsession_id = $p1 AND session_num = $p2";

    /// <summary>Null when the session isn't a race, or he isn't in its results.</summary>
    public static DebriefRace? Of(RaceDb db, object[] key, int me)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(key);
        if (db.Rows($"SELECT type, strength_of_field, my_irating, irating_line, irating_change_est FROM sessions WHERE {InSession}", key)
                .FirstOrDefault() is not { } s || !SessionTypes.Parse(s[0] as string ?? "").IsRace())
        {
            return null;
        }
        List<Car> field = Cars(db, key);
        if (field.Find(c => c.Idx == me) is not { } mine)
        {
            return null;
        }
        List<Car> others = [.. field.Where(c => c.Class == mine.Class && c.Idx != me)];
        DebriefRating? rating = BriefingData.Int(s[2]) is { } irating && BriefingData.Int(s[3]) is { } line
            ? new DebriefRating(irating, BriefingData.Int(s[1]), line, BriefingData.Dbl(s[4])) : null;
        return new DebriefRace(PlaceByLap.Of(Crossings(db, key, me), me), rating, Incidents(db, key, mine, others),
            Qualified(db, key, me), Outs(db, key, field, others));
    }

    /// <summary>A car's places by lap in its class; none outside a race.</summary>
    public static List<LapPlace> PlacesOf(RaceDb db, object[] key, int car)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(key);
        return db.Rows($"SELECT type FROM sessions WHERE {InSession}", key).FirstOrDefault() is { } s
            && SessionTypes.Parse(s[0] as string ?? "").IsRace() ? PlaceByLap.Of(Crossings(db, key, car), car) : [];
    }

    private sealed record Car(int Idx, int? Class, int? Place, string Name, int Laps, int Incidents, string Reason);

    /// <summary>Everyone in finishing order, those iRacing gives no place last.</summary>
    private static List<Car> Cars(RaceDb db, object[] key) =>
        [.. db.Rows($"""
            SELECT car_idx, car_class_id, finish_position, name, laps_complete, incidents, reason_out FROM drivers WHERE {InSession}
            ORDER BY finish_position IS NULL, finish_position, car_idx
            """, key).Take(DebriefSource.MaxDrivers).Select(r => new Car(BriefingData.Int(r[0]) ?? -1, BriefingData.Int(r[1]), BriefingData.Int(r[2]),
                r[3] as string is { Length: > 0 } name ? name : $"Car {r[0]}", BriefingData.Int(r[4]) ?? 0, BriefingData.Int(r[5]) ?? 0, r[6] as string ?? ""))];

    /// <summary>The class's crossings, none after a car's finish (its way back to the pits).</summary>
    private static List<ClassLap> Crossings(RaceDb db, object[] key, int car) =>
        [.. db.Rows("""
            SELECT l.car_idx, l.lap, l.crossed_at_s, l.lap_time_s FROM laps l JOIN drivers d ON d.recording = l.recording
              AND d.subsession_id = l.subsession_id AND d.session_num = l.session_num AND d.car_idx = l.car_idx
            WHERE l.recording = $p0 AND l.subsession_id = $p1 AND l.session_num = $p2 AND l.crossed_at_s IS NOT NULL
              AND (d.laps_complete IS NULL OR d.laps_complete <= 0 OR l.lap <= d.laps_complete)
              AND d.car_class_id IS (SELECT m.car_class_id FROM drivers m WHERE m.recording = $p0 AND m.subsession_id = $p1
                AND m.session_num = $p2 AND m.car_idx = $p3)
            """, [.. key, car]).Take(PlaceByLap.MaxCrossings).Select(r => new ClassLap(BriefingData.Int(r[0]) ?? -1, BriefingData.Int(r[1]) ?? 0,
                BriefingData.Dbl(r[2]) ?? 0, BriefingData.Dbl(r[3])))];

    /// <summary>Null when iRacing kept the counts to itself: then every car has 0 (his too, whatever he had).</summary>
    private static DebriefFieldIncidents? Incidents(RaceDb db, object[] key, Car mine, List<Car> others)
    {
        List<int> counts = [.. others.Where(c => c.Laps > 0).Select(c => c.Incidents)];
        if (counts.Count == 0 || (mine.Incidents == 0 && counts.TrueForAll(c => c == 0)))
        {
            return null;
        }
        int his = db.Rows($"SELECT total FROM incidents WHERE {InSession} ORDER BY at_s DESC LIMIT 1", key).FirstOrDefault() is { } last
            ? BriefingData.Int(last[0]) ?? 0 : 0;
        return new DebriefFieldIncidents(Briefing.Median([.. counts.Select(c => (double)c)]) ?? 0, counts.Count(c => c < his),
            counts.Count(c => c == his), counts.Count);
    }

    /// <summary>The last qualifying before the race, iRacing's best laps; null without a lap of his.</summary>
    private static DebriefQualifying? Qualified(RaceDb db, object[] key, int me)
    {
        if (db.Rows("""
                SELECT session_num FROM sessions WHERE recording = $p0 AND subsession_id = $p1 AND session_num < $p2 AND type LIKE '%Qualify%'
                ORDER BY session_num DESC LIMIT 1
                """, key).FirstOrDefault() is not { } session || BriefingData.Int(session[0]) is not { } num)
        {
            return null;
        }
        object[] qualifying = [key[0], key[1], num, me];
        List<(int? Car, double Best)> bests = [.. db.Rows($"""
            SELECT car_idx, best_lap_s FROM drivers WHERE {InSession} AND best_lap_s > 0 AND car_class_id IS
              (SELECT car_class_id FROM drivers WHERE {InSession} AND car_idx = $p3)
            """, qualifying).Take(DebriefSource.MaxDrivers).Select(r => (BriefingData.Int(r[0]), BriefingData.Dbl(r[1]) ?? 0))];
        if (bests.Find(b => b.Car == me) is not { Best: > 0 and { } best })
        {
            return null;
        }
        bool wet = db.Rows($"SELECT wetness, wet_tyres FROM laps WHERE {InSession} AND car_idx = $p3 AND lap_time_s > 0 ORDER BY lap_time_s LIMIT 1", qualifying)
            .FirstOrDefault() is { } lap && (DbLap.IsWet(BriefingData.Int(lap[0]) ?? 0) || BriefingData.Int(lap[1]) == 1);
        return new DebriefQualifying(best, bests.Count(b => b.Best < best) + 1, bests.Count, wet);
    }

    /// <summary>A car still going crosses the line within its own lap of the flag. Over 70 races: 1.14 of the winner's last lap at most, and
    /// 1.39 at least for one that had parked.</summary>
    private const string FlagLaps = "1.25";

    /// <summary>His class's cars out before the end: what iRacing says, else no crossing in the last <see cref="FlagLaps"/> laps before the
    /// flag, by the winner's last. Not the flag itself: the recording ends when he leaves, before slower cars come round (12-15: 27
    /// of 46 would read as out).</summary>
    private static List<DebriefOut> Outs(RaceDb db, object[] key, List<Car> field, List<Car> others)
    {
        Car? winner = field.Find(c => c.Place == 1);
        double? late = winner is null ? null : BriefingData.Dbl(db.Rows(
            $"SELECT crossed_at_s - ({FlagLaps} * lap_time_s) FROM laps WHERE {InSession} AND car_idx = $p3 AND lap = $p4", [.. key, winner.Idx, winner.Laps]).FirstOrDefault()?[0]);
        Dictionary<int, double> last = db.Rows($"SELECT car_idx, MAX(crossed_at_s) FROM laps WHERE {InSession} AND crossed_at_s IS NOT NULL GROUP BY car_idx", key)
            .Take(DebriefSource.MaxDrivers).ToDictionary(r => BriefingData.Int(r[0]) ?? -1, r => BriefingData.Dbl(r[1]) ?? 0);
        var outs = new List<DebriefOut>();
        for (int i = 0; i < others.Count; i++)
        {
            Car c = others[i];
            if (WhyOut(c, last.TryGetValue(c.Idx, out double at) ? at : null, late) is { } why)
            {
                int? place = c.Place is null ? null : field.Count(o => o.Class == c.Class && o.Place <= c.Place);
                outs.Add(new DebriefOut(c.Name, place, c.Laps, why));
            }
        }
        return outs;
    }

    private static DebriefOutWhy? WhyOut(Car car, double? lastS, double? lateS) => car switch
    {
        { Reason: "DQ" } => DebriefOutWhy.Disqualified,
        { Laps: <= 0 } => lastS is null ? DebriefOutWhy.NeverStarted : DebriefOutWhy.Stopped,
        { Reason: "Disco" } => DebriefOutWhy.Disconnected,
        _ => lastS < lateS ? DebriefOutWhy.Stopped : null,
    };
}
