using System.Collections.Concurrent;

namespace Soma.App;

/// <summary>A track's sections for the live calls ("Debris" once per section, 01-01, his): his own from the settings at once,
/// else Soma's picks from races.db, worked out once per track off the frame thread; none until then.</summary>
internal sealed class SectionCuts(string dbPath, Func<IReadOnlyList<TrackSectionsSaved>> saved)
{
    /// <summary>Rule 3: tracks kept (as <see cref="TrackSectionsSaved.MaxTracks"/>).</summary>
    public const int MaxTracks = TrackSectionsSaved.MaxTracks;

    private readonly ConcurrentDictionary<int, IReadOnlyList<double>> _auto = new();
    private readonly ConcurrentDictionary<int, bool> _working = new();

    /// <summary>The track's section starts, shares of the lap in order; empty while Soma's are being worked out.</summary>
    public IReadOnlyList<double> For(int trackId)
    {
        if (trackId <= 0)
        {
            return [];
        }
        if (saved().LastOrDefault(s => s.TrackId == trackId) is { Pcts.Length: >= 2 } mine)
        {
            return mine.Pcts;
        }
        if (_auto.TryGetValue(trackId, out IReadOnlyList<double>? cuts))
        {
            return cuts;
        }
        if (_auto.Count < MaxTracks && _working.TryAdd(trackId, true))
        {
            _ = Task.Run(() => Work(trackId)); // failures logged in Work
        }
        return [];
    }

    private void Work(int trackId)
    {
        try
        {
            using var db = new RaceDb(dbPath);
            _auto[trackId] = TrackSectionsSource.Auto(db, trackId);
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or InvalidOperationException)
        {
            Log.Error($"sections for track {trackId} not worked out; debris said once per lap there", e);
            _auto[trackId] = [];
        }
    }
}
