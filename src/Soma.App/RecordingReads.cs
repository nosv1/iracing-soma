namespace Soma.App;

/// <summary>What a page reads from a session's recording when he picks it (the Setups tab, the Debrief's weather), kept once
/// read. Only the page's one request loop uses this.</summary>
internal sealed class RecordingReads<T>(Func<string, string?> folderOf, Func<string, SessionKey, T> read)
{
    /// <summary>Rule 3: sessions kept once read.</summary>
    private const int MaxKept = 32;

    /// <summary>Archived recordings don't change, so theirs are read once.</summary>
    private readonly Dictionary<SessionKey, T> _kept = [];

    public T Get(SessionKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_kept.TryGetValue(key, out T? kept))
        {
            return kept;
        }
        string dir = folderOf(key.Recording) ?? throw new ArgumentException($"recording {key.Recording} isn't on this PC");
        T value = read(dir, key);
        if (RecordingFiles.IsArchived(dir))
        {
            if (_kept.Count >= MaxKept)
            {
                _kept.Clear();
            }
            _kept[key] = value;
        }
        return value;
    }
}
