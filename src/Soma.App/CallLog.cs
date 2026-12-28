namespace Soma.App;

/// <summary>What Soma said, newest last, for the settings page (Chris, 12-09), and since 12-27 the chat (his: "a way to
/// directly interact with soma without having to speak to it"): his questions, typed or asked aloud, and Soma's written
/// answers. The spotter and engineer threads add; the page's poll reads.</summary>
internal sealed class CallLog
{
    /// <summary>Rule 3: lines kept (a race says a few hundred; the page shows the latest).</summary>
    public const int MaxCalls = 200;

    /// <summary>His side of the chat.</summary>
    public const string You = "you";

    /// <summary>A written answer (his, 12-27: "text for text, speech for speech").</summary>
    public const string Soma = "soma";

    /// <summary>The answer to a typed question no words match (<see cref="Requests.Match"/>): it's noted, so the list grows,
    /// and the ones it knows are named (he doesn't know the words yet, 12-27).</summary>
    public static readonly string NotYet = "I can't answer that yet; it's noted. I know: "
        + string.Join(", ", Requests.Known.Select(k => k.Name.ToLowerInvariant())) + ".";

    /// <summary>Longest typed question taken.</summary>
    public const int MaxQuestion = 500;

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
