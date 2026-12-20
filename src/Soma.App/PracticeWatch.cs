using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Soma.App;

/// <summary>What the practice watch reads from the running Soma: the recording being written, the loaded session, whether
/// it's practice, the settings, and where to send a call.</summary>
internal sealed record PracticeWatchInputs(
    Func<string?> Recording, Func<LiveCombo?> Live, Func<(SessionType Type, SessionState State, int SubSessionId)> Session,
    Func<SomaSettings> Settings, Action<EventFact> Tell);


/// <summary>How a read he asked for went (the page's Refresh, 12-19).</summary>
internal enum LiveRead
{
    /// <summary>The recording being written went into races.db.</summary>
    Read,
    /// <summary>Nothing written since the last read.</summary>
    NothingNew,
    /// <summary>No recording, or no track and car loaded yet.</summary>
    NoSession,
    /// <summary>A read was already running; its data lands anyway.</summary>
    Busy,
}

/// <summary>Live practice (his ask, 12-11: "this needs to be live, and I need it to tell me when an unknown thing becomes
/// known, and then what's next in the practice"). At each read: the recording being written goes into races.db (marked
/// unfinished, so it's read again once finished), the loaded track and car are briefed again, and in practice any line
/// that turned Known is said with the next thing to get. Reads come when he settles (in his box or out of the car,
/// <see cref="ReadMoment"/>) or presses Refresh, never on a timer (12-19, his: the 30 s read in practice caused lag).</summary>
internal sealed class PracticeWatch(string dbPath, BriefingSource briefing, PracticeWatchInputs inputs)
{
    private int _busy;
    private int _reads;
    private string _folder = "";
    private long _size = -1;
    private string _combo = "";
    private HashSet<string> _known = [];

    /// <summary>Live reads so far: the briefing tab draws again when it changes.</summary>
    public int Reads => Volatile.Read(ref _reads);

    /// <summary>When the recording last went into races.db; null before the first read.</summary>
    public DateTime? LastReadUtc => Volatile.Read(ref _lastReadTicks) is var t and > 0 ? new DateTime(t, DateTimeKind.Utc) : null;

    /// <summary>At each read, with the recording's folder: the track map is traced from it when the track has none
    /// (backlog, "track map from a live lap"). Before the races.db write, which is what the pages redraw on, so they find
    /// the map.</summary>
    public Action<string>? OnRead { get; init; }

    private long _lastReadTicks;

    /// <summary>One read (12-19, his: "I just need that data to be available on demand rather than switching tabs or
    /// leaving a session or restarting the app"): when he settles, or presses Refresh; any session.</summary>
    public LiveRead ReadNow()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return LiveRead.Busy;
        }
        try
        {
            return Step();
        }
        catch (Exception e) when (e is IOException or JsonException or CorruptRecordingException or SqliteException
            or InvalidOperationException)
        {
            Log.Error("practice watch: the recording wasn't read this time", e); // the next moment (or Refresh) tries again
            return LiveRead.NothingNew;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>The lines that turned Known since <paramref name="before"/> (Thin or Missing then), and the first thing
    /// practice can still get; null when nothing turned Known.</summary>
    public static PracticeProgressFact? Progress(IReadOnlySet<string> before, BriefingReport report)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(report);
        List<string> now = [.. report.Rows.Where(r => r.Status == "Known" && !before.Contains(r.What)).Select(r => r.What)];
        return now.Count == 0 ? null : new PracticeProgressFact(now, report.Todo.Select(t => Spoken(t.What)).OfType<string>().FirstOrDefault());
    }

    /// <summary>A practice to-do as said; null for one that's done on the page, not by driving (spots).</summary>
    public static string? Spoken(string todo) => todo switch
    {
        "Clean laps" => "5 clean green laps",
        "Pit test" => "a lap through pit lane at the limit, no stop",
        "Stop test" => "a fuel-only stop or two, driven into the box, different amounts",
        _ => null,
    };

    private LiveRead Step()
    {
        SessionType type = inputs.Session().Type;
        if (inputs.Recording() is not { } folder || inputs.Live() is not { } live)
        {
            return LiveRead.NoSession;
        }
        string frames = Path.Combine(folder, "frames.txt");
        long size = File.Exists(frames) ? new FileInfo(frames).Length : -1;
        if (size <= 0 || (folder == _folder && size == _size))
        {
            return LiveRead.NothingNew;
        }
        (_folder, _size) = (folder, size);
        OnRead?.Invoke(folder);
        using (var db = new RaceDb(dbPath))
        {
            db.Import(Path.GetFileName(folder), RaceLogBuilder.FromRecording(folder, live: true), finished: false);
        }
        Interlocked.Increment(ref _reads);
        Volatile.Write(ref _lastReadTicks, DateTime.UtcNow.Ticks);
        Log.Info($"recording read into races.db ({type}): {folder}");
        Brief(live, type);
        return LiveRead.Read;
    }

    /// <summary>The loaded track and car briefed again; in practice, any line that turned Known is said.</summary>
    private void Brief(LiveCombo live, SessionType type)
    {
        BriefingReport report = briefing.Report(new BriefingAsk(live.TrackId, live.CarId, null, null), inputs.Settings());
        string combo = $"{live.TrackId}:{live.CarId}";
        PracticeProgressFact? progress = combo == _combo ? Progress(_known, report) : null; // a new track or car: the first read sets what's known
        _combo = combo;
        _known = [.. report.Rows.Where(r => r.Status == "Known").Select(r => r.What)];
        if (progress is not null && type == SessionType.Practice)
        {
            inputs.Tell(progress);
        }
    }
}
