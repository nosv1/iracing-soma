namespace Soma;

/// <summary>Whisper's initial prompt, the priming that took small.en from 1 to 6 of his 7 clips (voice-trials.md, run 1): the
/// words he's likely to say, as text Whisper has "already heard". Built again when a session loads, from his requests, the note
/// word, the words his known mishearings stand for, and the session's cars: makes, drivers as Soma says them, numbers.</summary>
internal static class WhisperPrompt
{
    /// <summary>Whisper keeps the last 224 tokens of a prompt and drops the start, where his phrases are; names run 2 to 3
    /// letters a token, so 600 letters stays inside it (Claude's, 12-30). Cut here, whole words, his phrases first.</summary>
    public const int MaxChars = 600;

    /// <summary>The prompt for this session: <paramref name="drivers"/> empty before one loads.</summary>
    public static string Build(IReadOnlyList<AskRequest> asks, string? noteWord, IReadOnlyList<DriverEntry> drivers)
    {
        ArgumentNullException.ThrowIfNull(asks);
        ArgumentNullException.ThrowIfNull(drivers);
        DriverEntry[] racers = [.. drivers.Where(d => d.IsRacer).Take(IrsdkVars.CarSlots)];
        IEnumerable<string> items =
        [
            .. asks.Take(AskRequests.MaxRequests).SelectMany(a => a.Phrases.Take(AskRequests.MaxPhrases)).Select(p => p.Replace("#", "3", StringComparison.Ordinal)), // a place's slot primed as one (01-01)
            Hearing.NoteWordOf(noteWord),
            .. Hearing.Mishearings.Select(m => m.Meant),
            .. racers.Select(d => d.CarName),
            .. racers.Select(d => DriverNames.Short(d.UserName)),
            Numbers(racers), // last: Whisper writes numbers as digits unprimed; dropped whole when the rest fills the prompt
        ];
        return Joined(items);
    }

    /// <summary>The cars' numbers as one sentence ("numbers 7, 42, 8"), as the Ask tab's car number piece says one; "" for none.</summary>
    private static string Numbers(DriverEntry[] racers)
    {
        string[] numbers = [.. racers.Select(d => d.CarNumber.Trim()).Where(n => n.Length > 0).Distinct(StringComparer.Ordinal)];
        return numbers.Length == 0 ? "" : $"numbers {string.Join(", ", numbers)}";
    }

    /// <summary>Each item once, as a sentence ("Gap behind."), until the next would pass <see cref="MaxChars"/>.</summary>
    private static string Joined(IEnumerable<string> items)
    {
        var said = new HashSet<string>(StringComparer.Ordinal);
        var prompt = new System.Text.StringBuilder(MaxChars);
        foreach (string item in items.Select(i => (i ?? "").Trim()).Where(i => i.Length > 0).Take(AskRequests.MaxRequests * AskRequests.MaxPhrases + 4 * IrsdkVars.CarSlots))
        {
            string normal = AskRequests.Normal(item);
            if (normal.Length == 0 || !said.Add(normal))
            {
                continue;
            }
            string sentence = $"{char.ToUpperInvariant(item[0])}{item[1..]}.";
            if (prompt.Length + sentence.Length + 1 > MaxChars)
            {
                break;
            }
            prompt.Append(prompt.Length > 0 ? " " : "").Append(sentence);
        }
        return prompt.ToString();
    }
}
