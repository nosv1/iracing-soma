using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Soma.App;

/// <summary>
/// The race database (Chris, 12-10): history/races.db at the repo root (gitignored, like the
/// recordings), one SQLite file he can query. Built from the recordings, so every race ever recorded is
/// in it; a recording is read again when <see cref="BuilderVersion"/> goes up. Every row carries the
/// recording it came from, so reading one again replaces its rows.
/// </summary>
internal sealed class RaceDb : IDisposable
{
    /// <summary>Raise when the builder changes what it writes: every recording is read again.</summary>
    public const int BuilderVersion = 13; // 2: out-laps untimed, loss for green stops only; 3: track_bins (straights); 4: box in, launch; 5: loss over the pit stretch (braking point to braking point); 6: pit-road blips under 3 s aren't stops; 7: sections and his section times; 8: timing lines 25 m apart, section marks and his line crossings (sections per track); 9: tyres by odometer, tread in the box, stops across the line, optional repair done, laps on wets; 10: each pit road visit reads its own stop (a pre-race sit in the stall had carried into the first stop); 11: his tread at each session's end (after the flag); 12: tread by strip, inner / middle / outer (table tread); 13: official events, every driver's licence (rating history)

    /// <summary>Rule 2/3: recordings looked at in one pass.</summary>
    public const int MaxRecordings = 10_000;

    /// <summary>A recording written to this recently may still be growing (a run in progress): next time.</summary>
    public static readonly TimeSpan StillWriting = TimeSpan.FromMinutes(2);

    private readonly SqliteConnection _db;

    public RaceDb(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        _db.Open();
        try
        {
            Upgrade();
        }
        catch (SqliteException)
        {
            _db.Dispose(); // a failed open doesn't hold the file (12-27: the test's cleanup found it locked)
            throw;
        }
    }

    /// <summary>The tables, the columns an older Soma's database lacks, and the views, as one write (12-27: Soma opens races.db
    /// twice at startup, the import and the practice watch; both dropped and made the rating views at once and one failed,
    /// "view irating_by_category already exists", and two adding a missing column would fail the same way). The second
    /// open waits for the first (SQLite's lock, the command timeout).</summary>
    private void Upgrade()
    {
        using SqliteTransaction tx = _db.BeginTransaction(deferred: false);
        Run(RaceDbSchema.Create);
        if (!HasColumn("events", "offline"))
        {
            Run(RaceDbSchema.AddOffline);
        }
        if (!HasColumn("stops", "box_in_s"))
        {
            Run(RaceDbSchema.AddBoxIn);
            Run(RaceDbSchema.AddLaunch);
        }
        if (!HasColumn("stops", "out_est_s"))
        {
            Run(RaceDbSchema.AddOutEst);
        }
        if (!HasColumn("stops", "opt_repair_done_s"))
        {
            Run(RaceDbSchema.AddOptDone);
        }
        if (!HasColumn("laps", "wet_tyres"))
        {
            Run(RaceDbSchema.AddWetTyres);
        }
        if (!HasColumn("sessions", "tread_end_lf"))
        {
            foreach (string add in RaceDbSchema.AddTreadEnd)
            {
                Run(add);
            }
        }
        if (!HasColumn("events", "official"))
        {
            Run(RaceDbSchema.AddOfficial);
        }
        if (!HasColumn("drivers", "licence")) // apart: a database with events but no drivers table gets drivers new
        {
            Run(RaceDbSchema.AddLicence);
        }
        Run(RaceDbSchema.RatingViews); // after the columns it reads
        tx.Commit();
    }

    /// <summary>Whether a table already has a column (a database made by an older Soma may not).</summary>
    public bool HasColumn(string table, string column)
    {
        if (!RaceDbSchema.Tables.Contains(table))
        {
            throw new ArgumentException($"not a race database table: {table}", nameof(table));
        }
        using SqliteCommand cmd = _db.CreateCommand();
#pragma warning disable CA2100 // checked against the table list above
        cmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_xinfo('{table}') WHERE name = $c";
#pragma warning restore CA2100
        cmd.Parameters.AddWithValue("$c", column);
        return cmd.ExecuteScalar() is long n && n > 0;
    }

    public void Dispose() => _db.Dispose();

    /// <summary>Recordings written into races.db by this Soma (any read, finished or live): the briefing tab draws again
    /// when it changes (12-11, his: "redraw intelligently").</summary>
    public static RaceDbChanges Changes { get; } = new();

    /// <summary>Recordings read at this builder version.</summary>
    public bool Has(string recording)
    {
        using SqliteCommand cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT builder_version FROM recordings WHERE recording = $r";
        cmd.Parameters.AddWithValue("$r", recording);
        return cmd.ExecuteScalar() is long version && version >= BuilderVersion;
    }

    /// <summary>Every recording not yet read (or read by an older builder, or read unfinished) of
    /// <paramref name="recordings"/> (<see cref="RecordingFiles.Find"/>); <paramref name="skip"/> is the one being written
    /// now. An archived one is finished; a raw one marked finished is read at once; one without the mark (a crash, or
    /// recorded before 12-11) only once its frames are <see cref="StillWriting"/> old. Returns how many were read.</summary>
    public int ImportAll(IEnumerable<string> recordings, string? skip = null, int readers = InAppReaders)
    {
        ArgumentNullException.ThrowIfNull(recordings);
        ArgumentOutOfRangeException.ThrowIfLessThan(readers, 1);
        string[] pending = [.. recordings.Take(MaxRecordings).Where(dir => !Has(Path.GetFileName(dir))
            && !(skip is not null && Path.GetFullPath(dir) == Path.GetFullPath(skip))
            && (RecordingFiles.IsArchived(dir) || RecordingArchiver.IsFinished(dir)))];
        int read = 0;
        var gate = new object(); // one writer: the database connection isn't shared between threads
        // Recordings are read in parallel (12-19, his: a rebuild of 91 recordings took 17 minutes on one core); each is
        // written to the database as it's done.
        Parallel.ForEach(pending, new ParallelOptions { MaxDegreeOfParallelism = readers }, dir =>
        {
            try
            {
                RaceLog log = RaceLogBuilder.FromRecording(dir);
                lock (gate)
                {
                    Import(Path.GetFileName(dir), log);
                    read++;
                }
            }
            catch (Exception e) when (e is CorruptRecordingException or IOException or JsonException or SqliteException
                or InvalidDataException)
            {
                Log.Error($"race database: recording skipped: {dir}", e);
            }
        });
        return read;
    }

    /// <summary>Recordings read at once while Soma runs (iRacing may be running too: 4 of 16 threads here); the
    /// stand-alone --build-db uses <see cref="BuildReaders"/>.</summary>
    public const int InAppReaders = 4;

    /// <summary>Recordings read at once by --build-db: all but a few of the machine's threads.</summary>
    public static int BuildReaders => Math.Max(1, Environment.ProcessorCount - 4);

    /// <summary>One recording's rows, replacing any it had, in one transaction. Not <paramref name="finished"/>: read
    /// while still recording (12-11, live practice), stored at version 0 so the finished recording is read again.</summary>
    public void Import(string recording, RaceLog log, bool finished = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recording);
        ArgumentNullException.ThrowIfNull(log);
        using SqliteTransaction tx = _db.BeginTransaction();
        foreach (string table in RaceDbSchema.Tables)
        {
            Run($"DELETE FROM {table} WHERE recording = $p0", recording);
        }
        RaceDbWrite.All(this, recording, log);
        Run("INSERT OR REPLACE INTO recordings (recording, builder_version, read_utc) VALUES ($p0, $p1, $p2)",
            recording, finished ? BuilderVersion : 0, DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        tx.Commit();
        Changes.Add();
    }

    /// <summary>A statement with positional values $p0, $p1, ...; null is NULL, bool is 0/1.</summary>
    public void Run(string sql, params object?[] values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentNullException.ThrowIfNull(values);
        using SqliteCommand cmd = _db.CreateCommand();
#pragma warning disable CA2100 // the SQL is Soma's own constants; values go in as parameters
        cmd.CommandText = sql;
#pragma warning restore CA2100
        for (int i = 0; i < values.Length; i++)
        {
            object value = values[i] switch
            {
                null => DBNull.Value,
                bool b => b ? 1 : 0,
                { } v => v,
            };
            cmd.Parameters.AddWithValue($"$p{i}", value);
        }
        int changed = cmd.ExecuteNonQuery();
        if (changed < 0 && sql.StartsWith("INSERT", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"race database: insert wrote nothing: {sql}");
        }
    }

    /// <summary>The call windows at a track (Chris, 12-10): his calm counts per stretch summed over every
    /// recorded session there, any car, at the counted flat-out limit nearest <paramref name="flatDegS"/>.</summary>
    public List<StraightWindow> Straights(int trackId, double flatDegS)
    {
        (int[] laps, int[] calm) = Bins(trackId, flatDegS);
        return StraightWindows.Find(laps, calm, StraightWindows.DefaultMinShare, StraightWindows.DefaultJoinBins);
    }

    /// <summary>His clean and calm laps per stretch at a track, summed over every recording there.</summary>
    public (int[] Laps, int[] Calm) Bins(int trackId, double flatDegS)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(trackId);
        int k = NearestLimit(flatDegS);
        int[] laps = new int[StraightBins.Bins];
        int[] calm = new int[StraightBins.Bins];
        using SqliteCommand cmd = _db.CreateCommand();
#pragma warning disable CA2100 // the column comes from the fixed list of limits
        cmd.CommandText = $"""
            SELECT b.bin, SUM(b.laps), SUM(b.calm_{StraightBins.FlatLimitsDegS[k]:0}) FROM track_bins b
            JOIN events e ON e.recording = b.recording AND e.subsession_id = b.subsession_id
            WHERE e.track_id = $t GROUP BY b.bin
            """;
#pragma warning restore CA2100
        cmd.Parameters.AddWithValue("$t", trackId);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read())
        {
            int bin = r.GetInt32(0);
            if (bin is >= 0 and < StraightBins.Bins)
            {
                (laps[bin], calm[bin]) = (r.GetInt32(1), r.GetInt32(2));
            }
        }
        return (laps, calm);
    }

    /// <summary>Index of the counted flat-out limit closest to <paramref name="flatDegS"/>.</summary>
    public static int NearestLimit(double flatDegS)
    {
        IReadOnlyList<double> limits = StraightBins.FlatLimitsDegS;
        int best = 0;
        for (int k = 1; k < limits.Count; k++)
        {
            if (Math.Abs(limits[k] - flatDegS) < Math.Abs(limits[best] - flatDegS))
            {
                best = k;
            }
        }
        return best;
    }

    /// <summary>Rule 3: rows one query returns.</summary>
    public const int MaxRows = 100_000;

    /// <summary>Rows of a read query (Soma's own SQL; values as $p0, $p1...), at most <see cref="MaxRows"/>.</summary>
    public List<object?[]> Rows(string sql, params object[] values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentNullException.ThrowIfNull(values);
        if (!sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("read queries only", nameof(sql));
        }
        using SqliteCommand cmd = _db.CreateCommand();
#pragma warning disable CA2100 // the SQL is Soma's own constants; values go in as parameters
        cmd.CommandText = sql;
#pragma warning restore CA2100
        for (int i = 0; i < values.Length; i++)
        {
            cmd.Parameters.AddWithValue($"$p{i}", values[i]);
        }
        var rows = new List<object?[]>();
        using SqliteDataReader r = cmd.ExecuteReader();
        while (rows.Count < MaxRows && r.Read())
        {
            object?[] row = new object?[r.FieldCount];
            for (int c = 0; c < r.FieldCount; c++)
            {
                row[c] = r.IsDBNull(c) ? null : r.GetValue(c);
            }
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>One number from a query, for tests and the build summary.</summary>
    public long Count(string table)
    {
        if (!RaceDbSchema.Tables.Contains(table) && table != "recordings")
        {
            throw new ArgumentException($"not a race database table: {table}", nameof(table));
        }
        using SqliteCommand cmd = _db.CreateCommand();
#pragma warning disable CA2100 // checked against the table list above
        cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
#pragma warning restore CA2100
        return cmd.ExecuteScalar() is long n ? n : 0;
    }
}

/// <summary>A count of recordings written into races.db, safe across threads (startup, the recorder and the practice
/// watch all write).</summary>
internal sealed class RaceDbChanges
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Add() => Interlocked.Increment(ref _count);
}
