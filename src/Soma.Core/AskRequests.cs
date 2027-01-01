namespace Soma;

/// <summary>A request he builds on the Ask tab (his, 12-28): the phrases that ask for it, what it's about, the car when it's
/// one by name, number or model, and the pieces said, in his order.</summary>
internal sealed record AskRequest(IReadOnlyList<string> Phrases, AskSubject About, IReadOnlyList<Piece> Pieces, string Who = "");

/// <summary>Matching his words to a request, and its answer from the race now.</summary>
internal static class AskRequests
{
    /// <summary>Longest question read.</summary>
    public const int MaxChars = 500;

    /// <summary>Rule 3: requests and phrases kept.</summary>
    public const int MaxRequests = 40, MaxPhrases = 8, MaxPhraseChars = 60;

    /// <summary>Claude's, editable (12-28): his "car ahead", and the four he had, with gap behind as gap ahead's twin.</summary>
    public static IReadOnlyList<AskRequest> Starting { get; } =
    [
        new(["car ahead"], AskSubject.CarAhead, [Piece.CarName, Piece.CarGap, Piece.CarLastLap, Piece.CarTypicalLap, Piece.CarLastStop]),
        new(["gap ahead"], AskSubject.CarAhead, [Piece.CarName, Piece.CarGap]),
        new(["gap behind"], AskSubject.CarBehind, [Piece.CarName, Piece.CarGap]),
        new(["race update"], AskSubject.Race, [Piece.RaceAround, Piece.RaceClock]),
        new(["fuel update"], AskSubject.You, [Piece.YourFuel]),
        new(["strategy update"], AskSubject.You, [Piece.YourStint]),
        new(["throw caution", "throw a caution", "full course yellow"], AskSubject.Admin, [Piece.AdminCaution], $"{AdminCommands.DefaultMacro}"),
    ];

    /// <summary>Lower case, letters, digits and single spaces: how phrases and questions are compared. An apostrophe joins its
    /// word ("Lap's left" is "laps left", 12-30: Whisper wrote it so for his "laps left"). A # is a word of its own: where a
    /// place's number goes in a phrase (01-01).</summary>
    public static string Normal(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }
        var kept = new System.Text.StringBuilder(MaxChars * 3);
        foreach (char c in text.Take(MaxChars).Where(c => c is not ('\'' or '\u2019')))
        {
            kept.Append(c == Slot ? " # " : char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return string.Join(' ', kept.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Where a place's number goes in a phrase: "p# update" hears "P3 update" (01-01, his).</summary>
    public const char Slot = '#';

    /// <summary>The highest place a slot hears (iRacing's grids stay under 64).</summary>
    public const int MaxPlace = 63;

    /// <summary>The request whose phrase he said whole, its words in order (his, 12-28); the phrase of most words wins. Null when
    /// none is heard, or two requests' phrases of as many words are. A phrase with a slot hears a number there; the request comes back with it as its place (<see cref="AskRequest.Who"/>).</summary>
    public static AskRequest? Match(string? text, IReadOnlyList<AskRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        string[] heard = SpokenWords.Of(Normal(text));
        var found = requests.Take(MaxRequests)
            .SelectMany(r => r.Phrases.Take(MaxPhrases).Select(p => (Request: r, Phrase: SpokenWords.Of(Normal(p)))))
            .Where(x => x.Phrase.Length > 0)
            .Select(x => (x.Request, x.Phrase.Length, Place: SpokenWords.Find(heard, x.Phrase)))
            .Where(x => x.Place is not null)
            .OrderByDescending(x => x.Length)
            .ToList();
        if (found.Count == 0)
        {
            return null;
        }
        bool tie = found.Skip(1).Any(x => x.Length == found[0].Length && !ReferenceEquals(x.Request, found[0].Request));
        return tie ? null : found[0].Place is > 0 and { } place ? found[0].Request with { Who = $"{place}" } : found[0].Request;
    }

    /// <summary>The answer now, as one line: each piece in his order, the ones with nothing to say yet left out.</summary>
    public static string Answer(AskRequest request, Session session, Player player, (string Clock, double AroundRangeS) now)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(player);
        if (request.About == AskSubject.Admin)
        {
            return AdminCommands.Plan(request, session);
        }
        if (session.PlayerCar is null)
        {
            return "You're not in the car.";
        }
        Car? car = CarFor(request, session);
        if (car is null && AskPieces.GroupOf(request.About) == PieceGroup.Car)
        {
            return NoCar(request, session);
        }
        var ask = new AskNow(session, player, car, now.Clock, now.AroundRangeS);
        string[] said = [.. request.Pieces.Distinct().Select(AskPieces.Of).Where(e => e.Group == AskPieces.GroupOf(request.About))
            .Select(e => e.Say(ask)).OfType<string>().Select(s => s.Replace("\n", ". ", StringComparison.Ordinal).TrimEnd('.'))];
        return said.Length == 0 ? "Nothing to say yet." : string.Join(". ", said) + ".";
    }

    /// <summary>The car a request is about: a place either side of him in his class, or the one his words name.</summary>
    public static Car? CarFor(AskRequest request, Session session)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(session);
        if (session.PlayerCar is not { Position: > 0 } me)
        {
            return request.About == AskSubject.NamedCar ? Named(request.Who, session) : null;
        }
        int? place = request.About switch
        {
            AskSubject.CarAhead => me.Position - 1,
            AskSubject.CarBehind => me.Position + 1,
            AskSubject.Place => int.TryParse(request.Who, out int said) && said is > 0 and <= MaxPlace ? said : null,
            _ => null,
        };
        return request.About == AskSubject.NamedCar ? Named(request.Who, session)
            : place is { } p && session.Positions.TryGetValue(p, out int idx) ? session.Cars.GetValueOrDefault(idx) : null;
    }

    /// <summary>The one car his words name: a number as painted, a driver's name, or a car model; null for none or several.</summary>
    public static Car? Named(string? who, Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        string asked = Normal(who);
        if (asked.Length == 0)
        {
            return null;
        }
        DriverEntry[] racers = [.. (session.Info?.Drivers ?? []).Where(d => d.IsRacer && d.CarIdx != session.PlayerCar?.Idx).Take(IrsdkVars.CarSlots)];
        DriverEntry[] hits = [.. racers.Where(d => Normal(d.CarNumber) == asked)];
        hits = hits.Length > 0 ? hits : [.. racers.Where(d => $" {Normal(d.UserName)} ".Contains($" {asked} ", StringComparison.Ordinal))];
        hits = hits.Length > 0 ? hits : [.. racers.Where(d => $" {Normal(d.CarName)} ".Contains($" {asked} ", StringComparison.Ordinal))];
        return hits.Length == 1 ? session.Cars.GetValueOrDefault(hits[0].CarIdx) : null;
    }

    /// <summary>Rule 5: requests from the page or a hand-edited file, cleaned: at most <see cref="MaxRequests"/>, each with its
    /// phrases normal, unique and short, its pieces its subject's own, once each; null or none read are the starting ones.</summary>
    public static AskRequest[] Checked(IReadOnlyList<AskRequest?>? asks)
    {
        if (asks is null)
        {
            return [.. Starting];
        }
        return [.. asks.Take(MaxRequests).OfType<AskRequest>().Where(r => Enum.IsDefined(r.About)).Select(r => r with
        {
            Phrases = [.. (r.Phrases ?? []).Take(MaxPhrases * 2).Select(Normal).Where(p => p.Length is > 0 and <= MaxPhraseChars)
                .Distinct().Take(MaxPhrases)],
            Pieces = [.. (r.Pieces ?? []).Take(Enum.GetValues<Piece>().Length * 2).Where(Enum.IsDefined).Distinct()
                .Where(p => AskPieces.Of(p).Group == AskPieces.GroupOf(r.About))],
            Who = r.About switch
            {
                AskSubject.NamedCar => (r.Who ?? "").Trim() is { Length: <= MaxPhraseChars } who ? who : "",
                AskSubject.Place => int.TryParse(r.Who, out int place) && place is > 0 and <= MaxPlace ? $"{place}" : "",
                AskSubject.Admin => int.TryParse(r.Who, out int macro) && macro is >= AdminCommands.FirstMacro and <= AdminCommands.LastMacro
                    ? $"{macro}" : $"{AdminCommands.DefaultMacro}",
                _ => "",
            },
        })];
    }

    private static string NoCar(AskRequest request, Session session) => request.About switch
    {
        AskSubject.CarAhead => session.PlayerCar?.Position == 1 ? "You're leading." : "No car ahead yet.",
        AskSubject.CarBehind => "No car behind.",
        AskSubject.Place => Normal(request.Who).Length == 0 ? "Say the place, like P3 update." : $"No car in P{request.Who}.",
        _ => Normal(request.Who).Length == 0 ? "No car named." : $"No one car is {request.Who.Trim()} in this session.",
    };
}

/// <summary>Words as heard and as written compared alike (01-01): a letter run into a number split ("p3" is "p 3"), numbers said
/// as words made digits ("three" is "3", "twenty one" is "21"), so "P3 update" and "P three update" both hear "p # update".</summary>
internal static class SpokenWords
{
    private static readonly string[] Units = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"];

    private static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    /// <summary><paramref name="normal"/>'s words (<see cref="AskRequests.Normal"/>), split and made digits.</summary>
    public static string[] Of(string normal)
    {
        ArgumentNullException.ThrowIfNull(normal);
        string[] split = [.. normal.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(AskRequests.MaxChars).SelectMany(Split)];
        var words = new List<string>(split.Length);
        for (int i = 0; i < split.Length; i++)
        {
            int tens = Array.IndexOf(Tens, split[i]), unit = i + 1 < split.Length ? Array.IndexOf(Units, split[i + 1]) : -1;
            if (tens >= 2 && unit is >= 1 and <= 9)
            {
                words.Add($"{(tens * 10) + unit}");
                i++;
                continue;
            }
            int one = Array.IndexOf(Units, split[i]);
            words.Add(tens >= 2 ? $"{tens * 10}" : one >= 0 ? $"{one}" : split[i]);
        }
        return [.. words];
    }

    /// <summary>Where <paramref name="phrase"/> is heard whole, in order: its slot's number, 0 with no slot; null when it isn't.</summary>
    public static int? Find(string[] heard, string[] phrase)
    {
        ArgumentNullException.ThrowIfNull(heard);
        ArgumentNullException.ThrowIfNull(phrase);
        for (int start = 0; start + phrase.Length <= heard.Length; start++)
        {
            int? place = At(heard, phrase, start);
            if (place is not null)
            {
                return place;
            }
        }
        return null;
    }

    private static int? At(string[] heard, string[] phrase, int start)
    {
        int place = 0;
        for (int j = 0; j < phrase.Length; j++)
        {
            string word = heard[start + j];
            if (phrase[j] == "#" && int.TryParse(word, out int n) && n is > 0 and <= AskRequests.MaxPlace && word.All(char.IsAsciiDigit))
            {
                place = n;
            }
            else if (phrase[j] != word)
            {
                return null;
            }
        }
        return place;
    }

    /// <summary>"p3" as "p", "3"; "3rd" stays whole.</summary>
    private static IEnumerable<string> Split(string word)
    {
        int digits = word.Length;
        while (digits > 0 && char.IsAsciiDigit(word[digits - 1]))
        {
            digits--;
        }
        return digits > 0 && digits < word.Length && word[..digits].All(char.IsLetter) ? [word[..digits], word[digits..]] : [word];
    }
}

/// <summary>The Ask tab's admin commands (01-01, his: "can we make it a voice command? Like, throw caution?"): iRacing's chat
/// macro in <see cref="AskRequest.Who"/> holds the admin command (!yellow$: the $ sends it), Soma fires it when he says the
/// phrase. Live only, and never in an official race, where he isn't the admin and the chat is everyone's.</summary>
internal static class AdminCommands
{
    /// <summary>iRacing's chat macros, as its options number them.</summary>
    public const int FirstMacro = 1, LastMacro = 15;

    /// <summary>The last slot, least likely to hold his own macros (Claude's).</summary>
    public const int DefaultMacro = 15;

    /// <summary>What Soma says when it has sent it.</summary>
    public const string Thrown = "Caution thrown";

    /// <summary>What the request will do, for the Ask tab (nothing is sent).</summary>
    public static string Plan(AskRequest request, Session session)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(session);
        string macro = Macro(request) is { } slot ? $"Fires iRacing chat macro {slot}; put !yellow$ in it." : "No chat macro set.";
        return session.Info?.Weekend.IsOfficial == true ? $"Not in an official race. {macro}" : macro;
    }

    /// <summary>Heard on the key: sends the macro through <paramref name="send"/> (null: a replay, nothing sent) and says so.</summary>
    public static string Run(AskRequest request, Session? session, Func<int, bool>? send)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Pieces.Contains(Piece.AdminCaution))
        {
            return "Nothing to do.";
        }
        if (send is null)
        {
            return "Not live, nothing sent.";
        }
        if (session?.Info?.Weekend.IsOfficial == true)
        {
            return "Not in an official race.";
        }
        if (Macro(request) is not { } slot)
        {
            return "No chat macro set.";
        }
        return send(slot) ? $"{Thrown}." : "Caution not sent.";
    }

    private static int? Macro(AskRequest request) =>
        int.TryParse(request.Who, out int slot) && slot is >= FirstMacro and <= LastMacro ? slot : null;
}
