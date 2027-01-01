namespace Soma;

/// <summary>What a question clip turned out to be once Whisper heard it.</summary>
internal enum HeardKind
{
    /// <summary>No words: a tap of the key, or silence. Nothing is said back.</summary>
    Nothing,

    /// <summary>Started with his note word (his, 12-30): kept, shown and saved, never answered.</summary>
    Note,

    /// <summary>One of his requests, heard whole.</summary>
    Request,

    /// <summary>A question that matches no request: "Say again", unless that's off.</summary>
    NoMatch,
}

/// <summary>One clip as heard: Whisper's words, what they were, the request they ask for, and a note's words without the
/// note word.</summary>
internal sealed record Heard(string Text, HeardKind Kind, AskRequest? Request = null, string Note = "");

/// <summary>His words off the question key, read (his design, 12-30): a note when they start with the note word, else the
/// request whose phrase was heard whole, after the mishearings Whisper is known for are put right.</summary>
internal static class Hearing
{
    /// <summary>His default (12-30: "note (or some other more unique sounding word)"); a setting.</summary>
    public const string DefaultNoteWord = "note";

    /// <summary>Rule 3: the note word's length, and its words ("a prefix word"; two allowed for one that sounds unlike any phrase).</summary>
    public const int MaxNoteWordChars = 20, MaxNoteWords = 2;

    /// <summary>Most words of one heard clip looked at (a 20 s clip is about 60).</summary>
    public const int MaxWords = 120;

    /// <summary>What Whisper hears for his words, and what he said: from his clips (voice-trials.md, run 1: "fuel" heard "dual"
    /// by every model, "pace" as "paste", "car behind" as "Carbine", "laps" as "Labs"; "gap behind" as "Get behind" and "race
    /// update" as "Race up there" by the smaller models; run 2, Motegi, "time left" as "Timelift"). The one place these live; applied to questions, not notes.</summary>
    public static IReadOnlyList<(string Heard, string Meant)> Mishearings { get; } =
    [
        ("dual", "fuel"),
        ("paste", "pace"),
        ("carbine", "car behind"),
        ("labs", "laps"),
        ("get behind", "gap behind"),
        ("race up there", "race update"),
        ("timelift", "time left"), // Motegi 12-29, small.en primed (12-30)
    ];

    /// <summary>The note word as matched: normal, at most <see cref="MaxNoteWords"/> words; the default when it's empty or long.</summary>
    public static string NoteWordOf(string? word)
    {
        string normal = AskRequests.Normal(word);
        bool fits = normal.Length is > 0 and <= MaxNoteWordChars && normal.Count(c => c == ' ') < MaxNoteWords;
        return fits ? normal : DefaultNoteWord;
    }

    /// <summary>The clip's words read against his requests and his note word.</summary>
    public static Heard Read(string? text, IReadOnlyList<AskRequest> asks, string? noteWord)
    {
        ArgumentNullException.ThrowIfNull(asks);
        string said = Spoken(text);
        string[] words = AskRequests.Normal(said).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return new Heard(said, HeardKind.Nothing);
        }
        string[] note = NoteWordOf(noteWord).Split(' ');
        if (words.Length >= note.Length && words.Take(note.Length).SequenceEqual(note, StringComparer.Ordinal))
        {
            return new Heard(said, HeardKind.Note, Note: AfterWords(said, note.Length));
        }
        AskRequest? request = AskRequests.Match(Fixed(string.Join(' ', words)), asks);
        return request is null ? new Heard(said, HeardKind.NoMatch) : new Heard(said, HeardKind.Request, request);
    }

    /// <summary>Normal words with <see cref="Mishearings"/> put right, each where its words appear whole and in order.</summary>
    public static string Fixed(string? normal)
    {
        List<string> words = [.. AskRequests.Normal(normal).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(MaxWords)];
        foreach ((string heard, string meant) in Mishearings)
        {
            string[] from = heard.Split(' '), to = meant.Split(' ');
            for (int i = 0; i + from.Length <= words.Count && words.Count < MaxWords * 2; i++)
            {
                if (words.Skip(i).Take(from.Length).SequenceEqual(from, StringComparer.Ordinal))
                {
                    words.RemoveRange(i, from.Length);
                    words.InsertRange(i, to);
                    i += to.Length - 1;
                }
            }
        }
        return string.Join(' ', words);
    }

    /// <summary>What Soma heard, for What Soma said: the words, then what they were.</summary>
    public static string Line(Heard heard)
    {
        ArgumentNullException.ThrowIfNull(heard);
        return heard.Kind switch
        {
            HeardKind.Nothing => "(asked aloud; no words heard)",
            HeardKind.Note => $"Note: {(heard.Note.Length > 0 ? heard.Note : "(nothing after the note word)")}",
            HeardKind.Request => $"\"{heard.Text}\" → {RequestName(heard.Request!)}",
            _ => $"\"{heard.Text}\" → no request has those words",
        };
    }

    /// <summary>A request by its first phrase, as the Ask tab lists it.</summary>
    public static string RequestName(AskRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Phrases.Count > 0 ? AskRequests.Normal(request.Phrases[0]) : "a request with no phrase";
    }

    /// <summary>Whisper's text without its marks for no speech ("[BLANK_AUDIO]", "(wind blowing)"), trimmed.</summary>
    public static string Spoken(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }
        var kept = new System.Text.StringBuilder(Math.Min(text.Length, AskRequests.MaxChars));
        int depth = 0;
        foreach (char c in text.Take(AskRequests.MaxChars))
        {
            depth += c is '[' or '(' ? 1 : 0;
            if (depth == 0)
            {
                kept.Append(c);
            }
            depth = c is ']' or ')' ? Math.Max(0, depth - 1) : depth;
        }
        return string.Join(' ', kept.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The text after its first <paramref name="count"/> words, with the comma or stop Whisper put after them gone.</summary>
    private static string AfterWords(string text, int count)
    {
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string rest = string.Join(' ', words.Skip(count)).TrimStart(',', '.', ':', ';', '-', ' ');
        return rest.Length > 0 ? char.ToUpperInvariant(rest[0]) + rest[1..] : "";
    }
}
