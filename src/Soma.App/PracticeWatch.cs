using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Soma.App;

/// <summary>What the practice watch reads from the running Soma: the recording being written, the loaded session, whether
/// it's practice, the settings, and where to send a call.</summary>
internal sealed record PracticeWatchInputs(
    Func<string?> Recording, Func<LiveCombo?> Live, Func<bool> InPractice, Func<SomaSettings> Settings, Action<EventFact> Tell);

/// <summary>Live practice (his ask, 12-11: "this needs to be live, and I need it to tell me when an unknown thing becomes
/// known, and then what's next in the practice"). Every tick: the recording being written is read into races.db (marked
/// unfinished, so it's read again once finished), the loaded track and car are briefed again, and any line that turned
/// Known is said with the next thing to get. Practice sessions only.</summary>
internal sealed class PracticeWatch(string dbPath, BriefingSource briefing, PracticeWatchInputs inputs)
{
    /// <summary>How often the recording is read (each read parses it from the start).</summary>
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(30);

    private int _busy;
    private int _reads;
    private string _folder = "";
    private long _size = -1;
    private string _combo = "";
    private HashSet<string> _known = [];

    /// <summary>Live reads so far: the briefing tab draws again when it changes.</summary>
    public int Reads => Volatile.Read(ref _reads);

    /// <summary>One read, from a timer; a tick that comes while one is running is skipped.</summary>
    public void Tick()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }
        try
        {
            Step();
        }
        catch (Exception e) when (e is IOException or JsonException or CorruptRecordingException or SqliteException
            or InvalidOperationException)
        {
            Log.Error("practice watch: the recording wasn't read this time", e); // the next tick tries again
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

    private void Step()
    {
        if (!inputs.InPractice() || inputs.Recording() is not { } folder || inputs.Live() is not { } live)
        {
            return; // practice only: a read parses the whole recording, not worth the CPU in a race
        }
        string frames = Path.Combine(folder, "frames.txt");
        long size = File.Exists(frames) ? new FileInfo(frames).Length : -1;
        if (size <= 0 || (folder == _folder && size == _size))
        {
            return; // nothing new written
        }
        (_folder, _size) = (folder, size);
        using (var db = new RaceDb(dbPath))
        {
            db.Import(Path.GetFileName(folder), RaceLogBuilder.FromRecording(folder, live: true), finished: false);
        }
        Interlocked.Increment(ref _reads);
        BriefingReport report = briefing.Report(new BriefingAsk(live.TrackId, live.CarId, null, null), inputs.Settings());
        string combo = $"{live.TrackId}:{live.CarId}";
        PracticeProgressFact? progress = combo == _combo ? Progress(_known, report) : null; // a new track or car: the first read sets what's known
        _combo = combo;
        _known = [.. report.Rows.Where(r => r.Status == "Known").Select(r => r.What)];
        if (progress is not null)
        {
            inputs.Tell(progress);
        }
    }
}
