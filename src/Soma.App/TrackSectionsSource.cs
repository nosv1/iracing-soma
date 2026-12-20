namespace Soma.App;

/// <summary>A track's sections (his, 12-20: "a standard per track"): his edited ones, else Soma's picks from every session
/// at the track, so a session is timed the same as the next one there.</summary>
internal static class TrackSectionsSource
{
    /// <summary>Rule 3: section mark rows read for a track (a line per 25 m, a few dozen used a session).</summary>
    public const int MaxMarkRows = 200_000;

    /// <summary>The track's cuts and whether they're his.</summary>
    public static (List<double> Cuts, bool Mine) For(RaceDb db, int trackId, IReadOnlyList<TrackSectionsSaved> saved)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(saved);
        return saved.LastOrDefault(s => s.TrackId == trackId) is { Pcts.Length: >= 2 } mine
            ? ([.. mine.Pcts], true)
            : (Auto(db, trackId), false);
    }

    /// <summary>Soma's picks: the section rule (<see cref="SectionFinder.Cuts(LineGrid, int, IReadOnlyList{int}, IReadOnlyList{int})"/>)
    /// over the marks of every session at the track, summed; sessions on a different length of track (a changed layout)
    /// are left out.</summary>
    public static List<double> Auto(RaceDb db, int trackId)
    {
        ArgumentNullException.ThrowIfNull(db);
        List<object?[]> rows = [.. db.Rows("""
            SELECT e.track_length_m, m.recording, m.subsession_id, m.session_num, m.laps, m.line, m.ends, m.brakes
            FROM section_marks m JOIN events e ON e.recording = m.recording AND e.subsession_id = m.subsession_id
            WHERE e.track_id = $p0 ORDER BY e.track_length_m
            """, trackId).Take(MaxMarkRows)];
        if (rows.Count == 0)
        {
            return [];
        }
        // The most common length (all of a track's sessions, unless iRacing changed it).
        LineGrid grid = rows.Select(GridOf).GroupBy(g => g.Count).MaxBy(g => g.Count())!.First();
        int[] ends = new int[grid.Count], brakes = new int[grid.Count];
        var sessions = new Dictionary<string, int>();
        foreach (object?[] r in rows.Where(r => GridOf(r).Count == grid.Count))
        {
            int line = BriefingData.Int(r[5]) ?? -1;
            if (line < 0 || line >= grid.Count)
            {
                continue;
            }
            sessions[$"{r[1]}/{r[2]}/{r[3]}"] = BriefingData.Int(r[4]) ?? 0;
            ends[line] += BriefingData.Int(r[6]) ?? 0;
            brakes[line] += BriefingData.Int(r[7]) ?? 0;
        }
        return SectionFinder.Cuts(grid, sessions.Values.Sum(), ends, brakes);
    }

    private static LineGrid GridOf(object?[] row) => LineGrid.For(BriefingData.Dbl(row[0]) ?? 0);
}
