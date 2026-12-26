namespace Soma.App;

/// <summary>The settings pages that are open, by the id each makes when it loads (12-25): the X closes Soma (Chris, 12-08), but closing a
/// second copy ended it under a minimised window (12-09), whose timers the browser slows. Times are Environment.TickCount64.</summary>
internal sealed class OpenPages
{
    /// <summary>A closed page gets this long to come back as a new one (a reload) before Soma stops.</summary>
    public const int CloseGraceMs = 5000;

    /// <summary>A page not heard from this long isn't open. A minimised window asks about once a minute, not every 2 s. One that vanished
    /// without saying so keeps Soma up at most until the no-page stop (Program).</summary>
    public const int GoneMs = 2 * 60 * 1000;

    /// <summary>Rule 3: the oldest goes first.</summary>
    public const int MaxPages = 32;

    private const int MaxIdLength = 64;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, long> _seen = [];

    /// <summary>A page asked for the state. Without an id it's a script, not a page.</summary>
    public void Seen(string? id, long nowMs)
    {
        if (id is not { Length: > 0 and <= MaxIdLength })
        {
            return;
        }
        lock (_gate)
        {
            _seen[id] = nowMs;
            if (_seen.Count > MaxPages)
            {
                _seen.Remove(_seen.MinBy(p => p.Value).Key);
            }
        }
    }

    public void Closed(string? id)
    {
        lock (_gate)
        {
            _seen.Remove(id ?? "");
        }
    }

    /// <summary>Any page still open.</summary>
    public bool Any(long nowMs)
    {
        lock (_gate)
        {
            return _seen.Values.Any(at => nowMs - at < GoneMs);
        }
    }
}
