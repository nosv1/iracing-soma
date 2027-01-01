namespace Soma;

/// <summary>How bad a clash is: refused can't be saved; the rest are said under the box (his, 12-28: "warn by default").</summary>
internal enum AskCheckKind
{
    Refused,
    Inside,
    SoundsLike,
}

/// <summary>One clash with a phrase being typed, in words for the Ask tab.</summary>
internal sealed record AskCheck(AskCheckKind Kind, string Text);

/// <summary>A phrase checked against every other as he types it (his, 12-28: "we need to check it against the other call
/// requests to see if there's potential conflict"), and against this session's drivers, numbers and cars.</summary>
internal static class AskChecks
{
    /// <summary>Two phrases sound alike when they're the same words but one, and that one is this many letters off ("lap"
    /// and "gap"). Claude's, 12-28; by letters until Soma's phonemes do it ("car" and "gap", two off, don't).</summary>
    public const int SoundsLikeLetters = 1;

    /// <summary>Rule 3: clashes listed.</summary>
    public const int MaxChecks = 12;

    /// <summary>The clashes of <paramref name="draft"/> as a phrase of request <paramref name="index"/>; one that starts with
    /// <paramref name="noteWord"/> would be heard as a note (12-30).</summary>
    public static List<AskCheck> Of(string? draft, int index, IReadOnlyList<AskRequest> asks, IReadOnlyList<DriverEntry> drivers, string? noteWord = null)
    {
        ArgumentNullException.ThrowIfNull(asks);
        ArgumentNullException.ThrowIfNull(drivers);
        string phrase = AskRequests.Normal(draft);
        if (phrase.Length == 0)
        {
            return [];
        }
        List<AskCheck> found = [];
        if (noteWord is not null && NoteClash(phrase, Hearing.NoteWordOf(noteWord)) is { } note)
        {
            found.Add(note);
        }
        for (int i = 0; i < Math.Min(asks.Count, AskRequests.MaxRequests); i++)
        {
            foreach (string other in asks[i].Phrases.Take(AskRequests.MaxPhrases).Select(AskRequests.Normal))
            {
                if (Against(phrase, other, i == index, NameOf(asks[i])) is { } check)
                {
                    found.Add(check);
                }
            }
        }
        found.AddRange(Drivers(phrase, drivers));
        return [.. found.Take(MaxChecks)];
    }

    /// <summary>The note word against every phrase (his, 12-30: "some other more unique sounding word"): a phrase that starts with
    /// it is heard as a note, and a word of a phrase a letter off it may be.</summary>
    public static List<AskCheck> OfNoteWord(string? noteWord, IReadOnlyList<AskRequest> asks)
    {
        ArgumentNullException.ThrowIfNull(asks);
        string word = Hearing.NoteWordOf(noteWord);
        return [.. asks.Take(AskRequests.MaxRequests).SelectMany(a => a.Phrases.Take(AskRequests.MaxPhrases).Select(AskRequests.Normal))
            .Distinct().Select(p => NoteClash(p, word)).OfType<AskCheck>().Take(MaxChecks)];
    }

    /// <summary>A phrase starting with the note word, or with a word a letter off one of its words.</summary>
    private static AskCheck? NoteClash(string phrase, string noteWord)
    {
        if ($"{phrase} ".StartsWith($"{noteWord} ", StringComparison.Ordinal))
        {
            return new(AskCheckKind.Inside, $"\"{phrase}\" starts with the note word \"{noteWord}\": it would be kept as a note, not answered.");
        }
        string? near = phrase.Split(' ').FirstOrDefault(w => noteWord.Split(' ').Any(n => n.Length > 2 && Letters(w, n) <= SoundsLikeLetters));
        return near is null ? null
            : new(AskCheckKind.SoundsLike, $"\"{near}\" in \"{phrase}\" is close to the note word \"{noteWord}\": Whisper may hear one for the other.");
    }

    /// <summary>Whether any clash refuses the phrase.</summary>
    public static bool Refuses(IEnumerable<AskCheck> checks) => checks.Any(c => c.Kind == AskCheckKind.Refused);

    private static AskCheck? Against(string phrase, string other, bool same, string name)
    {
        if (other.Length == 0)
        {
            return null;
        }
        if (phrase == other)
        {
            return new(AskCheckKind.Refused, same ? "Already one of this request's phrases." : $"Already asks for {name}.");
        }
        if ($" {other} ".Contains($" {phrase} ", StringComparison.Ordinal))
        {
            return new(AskCheckKind.Inside, $"Inside \"{other}\": the longer one wins, so \"{other}\" still asks for {name}.");
        }
        if ($" {phrase} ".Contains($" {other} ", StringComparison.Ordinal))
        {
            return same ? null : new(AskCheckKind.Inside, $"\"{other}\" ({name}) is inside it: the longer one wins, so this asks for this request.");
        }
        return SoundAlike(phrase, other)
            ? new(AskCheckKind.SoundsLike, $"Close to \"{other}\" ({name}): Whisper may hear one for the other.")
            : null;
    }

    /// <summary>The same words but one, that one <see cref="SoundsLikeLetters"/> off.</summary>
    private static bool SoundAlike(string a, string b)
    {
        string[] x = a.Split(' '), y = b.Split(' ');
        if (x.Length != y.Length)
        {
            return false;
        }
        int[] differ = [.. Enumerable.Range(0, x.Length).Where(i => x[i] != y[i])];
        return differ.Length == 1 && Letters(x[differ[0]], y[differ[0]]) <= SoundsLikeLetters;
    }

    /// <summary>A word of the phrase that is, or is a letter off, a driver's name, a car number or a make in this session.</summary>
    private static IEnumerable<AskCheck> Drivers(string phrase, IReadOnlyList<DriverEntry> drivers)
    {
        HashSet<string> words = [.. drivers.Where(d => d.IsRacer).Take(IrsdkVars.CarSlots)
            .SelectMany(d => $"{AskRequests.Normal(d.UserName)} {AskRequests.Normal(d.CarNumber)} {AskRequests.Normal(d.CarName)}".Split(' '))
            .Where(w => w.Length > 2 || w.All(char.IsDigit))];
        return phrase.Split(' ').Distinct()
            .Select(w => (Word: w, Hit: words.FirstOrDefault(n => w == n || (w.Length > 3 && Letters(w, n) <= SoundsLikeLetters))))
            .Where(x => x.Hit is not null)
            .Select(x => new AskCheck(AskCheckKind.SoundsLike, x.Word == x.Hit
                ? $"\"{x.Word}\" is a driver, number or car in this session."
                : $"\"{x.Word}\" is close to \"{x.Hit}\", a driver or car in this session."));
    }

    private static string NameOf(AskRequest request) => request.Phrases.Count > 0 ? $"\"{AskRequests.Normal(request.Phrases[0])}\"" : "a request with no phrase";

    /// <summary>Edits from one to the other (Levenshtein), two rows at a time; phrases are short (rule 3: <see cref="AskRequests.MaxPhraseChars"/>).</summary>
    public static int Letters(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        a = a.Length > AskRequests.MaxPhraseChars ? a[..AskRequests.MaxPhraseChars] : a;
        b = b.Length > AskRequests.MaxPhraseChars ? b[..AskRequests.MaxPhraseChars] : b;
        int[] before = [.. Enumerable.Range(0, b.Length + 1)], now = new int[b.Length + 1];
        for (int i = 1; i <= a.Length; i++)
        {
            now[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                now[j] = Math.Min(Math.Min(before[j] + 1, now[j - 1] + 1), before[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }
            (before, now) = (now, before);
        }
        return before[b.Length];
    }
}
