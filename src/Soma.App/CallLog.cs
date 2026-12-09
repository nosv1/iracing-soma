namespace Soma.App;

/// <summary>What Soma said, newest last, for the settings page (Chris, 12-09). The spotter and
/// engineer threads add; the page's poll reads.</summary>
internal sealed class CallLog
{
    /// <summary>Rule 3: calls kept (a race says a few hundred; the page shows the latest).</summary>
    public const int MaxCalls = 200;

    private readonly Queue<SaidCall> _calls = new();
    private readonly Lock _lock = new();

    public void Add(string who, string text, double sessionTimeS, RaceClock? clock = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(who);
        ArgumentNullException.ThrowIfNull(text);
        lock (_lock)
        {
            if (_calls.Count >= MaxCalls)
            {
                _calls.Dequeue();
            }
            _calls.Enqueue(new SaidCall(DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), who, text, Math.Round(sessionTimeS, 1), clock?.Label() ?? ""));
        }
    }

    public SaidCall[] Recent()
    {
        lock (_lock)
        {
            return [.. _calls];
        }
    }
}

/// <summary>One call: wall-clock time, spotter or engineer, the words, session time, and his lap
/// and what was left then ("Lap 5 · 12:34 left").</summary>
internal sealed record SaidCall(string At, string Who, string Text, double SessionS, string Clock);
