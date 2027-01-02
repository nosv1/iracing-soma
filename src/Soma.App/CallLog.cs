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

    /// <summary>His questions this run, all of them (the Ask tab's Heard list, 01-01).</summary>
    public HeardLog Heard { get; } = new();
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

/// <summary>His questions on the key this run, every one (01-01, his: "need a cleaner way to see requests that didn't get
/// triggered"): the Ask tab's Heard list. Kept apart from What Soma said, whose 200 lines lose a race's early questions.</summary>
internal sealed class HeardLog
{
    /// <summary>Rule 3: questions kept (tonight's 3 h race had 24).</summary>
    public const int MaxHeard = 500;

    private readonly Queue<(HeardEntry Entry, string WavPath)> _heard = new();
    private readonly Lock _lock = new();
    private long _next = 1;

    public void Add(Heard heard, string wavPath, RaceClock? clock)
    {
        ArgumentNullException.ThrowIfNull(heard);
        ArgumentException.ThrowIfNullOrWhiteSpace(wavPath);
        string kind = heard.Kind switch
        {
            HeardKind.Request => "request",
            HeardKind.NoMatch => "noMatch",
            HeardKind.Note => "note",
            _ => "nothing",
        };
        string? matched = heard.Request is { Phrases.Count: > 0 } r ? AskRequests.Normal(r.Phrases[0]) : null;
        lock (_lock)
        {
            if (_heard.Count >= MaxHeard)
            {
                _heard.Dequeue();
            }
            var entry = new HeardEntry(_next++, DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                clock?.Label() ?? "", heard.Text, AskRequests.Normal(heard.Text), kind, matched);
            _heard.Enqueue((entry, wavPath));
        }
    }

    public HeardEntry[] Recent()
    {
        lock (_lock)
        {
            return [.. _heard.Select(h => h.Entry)];
        }
    }

    /// <summary>The clip of question <paramref name="seq"/>; null when it's gone from the list.</summary>
    public string? ClipOf(long seq)
    {
        lock (_lock)
        {
            return _heard.FirstOrDefault(h => h.Entry.Seq == seq).WavPath;
        }
    }
}

/// <summary>One question: its number this run, wall-clock time, his lap and what was left, Whisper's words and the same as a
/// phrase would be typed, what it was (request, noMatch, note, nothing) and the request it asked for (its first phrase).</summary>
internal sealed record HeardEntry(long Seq, string At, string Clock, string Text, string Words, string Kind, string? Matched);
