namespace Soma.App;

/// <summary>What Soma said, newest last, for the settings page (Chris, 12-09), with his questions asked on the key (12-27).
/// The chat that answered typed questions went 12-28 (his: "a half-baked thought"); the Ask tab shows every answer. The
/// spotter and engineer threads add; the page's poll reads.</summary>
internal sealed class CallLog
{
    /// <summary>Rule 3: lines kept (a race says a few hundred; the page shows the latest).</summary>
    public const int MaxCalls = 200;

    /// <summary>His lines: a question asked on the key.</summary>
    public const string You = "you";

    private readonly Queue<SaidCall> _calls = new();
    private readonly Lock _lock = new();

    public void Add(string who, string text, double? sessionTimeS, RaceClock? clock = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(who);
        ArgumentNullException.ThrowIfNull(text);
        lock (_lock)
        {
            if (_calls.Count >= MaxCalls)
            {
                _calls.Dequeue();
            }
            _calls.Enqueue(new SaidCall(DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), who, text, sessionTimeS is { } s ? Math.Round(s, 1) : null, clock?.Label() ?? ""));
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

/// <summary>One line: wall-clock time, who (spotter, engineer, you, soma), the words, session time (none for the chat's
/// lines), and his lap and what was left then ("Lap 5 · 12:34 left").</summary>
internal sealed record SaidCall(string At, string Who, string Text, double? SessionS, string Clock);
