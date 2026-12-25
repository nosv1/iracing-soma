using System.Text.RegularExpressions;

namespace Soma.App;

/// <summary>Words Kokoro says wrong, put right as a line is rendered (12-25, his: "pronouncing McLaren as M C Laren"). The words on the page
/// and in the log stay as they are. Only for words heard or checked wrong; the phonemes are Kokoro's own letters.</summary>
internal static partial class Pronunciation
{
    /// <summary>A word, then its phonemes for a British and an American voice; null where the voice has it right.</summary>
    private static readonly (string Word, string? British, string? American)[] Words =
    [
        ("Aston", "ˈastən", "ˈæstən"), // was "uh-STON"
        ("Ligier", "lˈiːʒɪA", "lˈiʒiA"), // was "LIDGE-ear"
        ("Mercedes", null, "məɹsˈAdiz"), // was "mer-SEDS"
        ("Renault", "ɹˈɛnQ", "ɹənˈO"), // was "ren-OLT"
    ];

    /// <summary>The line as Kokoro should read it.</summary>
    public static string For(string text, bool british)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        // "McLaren" is split at its second capital and spelled, "M C Laren"; drivers too (McGraw, McMillan).
        string line = ScottishName().Replace(text, m => $"Mc{char.ToLowerInvariant(m.Value[^1])}");
        // "P15 Moose behind" was said "P Moose behind": a letter with digits on it often loses them, by the words around it. Apart, never.
        line = Place().Replace(line, "P ");
        foreach ((string word, string? gb, string? us) in Words)
        {
            if ((british ? gb : us) is { } phonemes)
            {
                line = Regex.Replace(line, $@"\b{word}\b", $"[{word}](/{phonemes}/)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            }
        }
        return line;
    }

    /// <summary>The P of a place, its number after it.</summary>
    [GeneratedRegex(@"\bP(?=\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Place();

    /// <summary>"Mc" and the capital after it.</summary>
    [GeneratedRegex(@"\bMc\p{Lu}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ScottishName();
}
