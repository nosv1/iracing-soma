namespace Soma;

/// <summary>What he can ask for (his, 12-27: "wire up the normal calls to words i'd use ... gap to car ahead, race update,
/// strategy update, fuel update ... phrases instead of specific questions to get a fuller picture with less input"). Each
/// answer is a call he already has, said now.</summary>
internal enum Request
{
    /// <summary>The gap call, for the car a place ahead.</summary>
    GapAhead,

    /// <summary>Who's around him (the report after a stop) and the race clock.</summary>
    Race,

    /// <summary>The fuel call: fuel against the laps left, and what to do.</summary>
    Fuel,

    /// <summary>The stint call: to the stop, or fueled to the end.</summary>
    Strategy,
}

/// <summary>A plain line in an answer: the clock, or why there's nothing to say.</summary>
internal sealed record PlainFact(string Text) : EventFact
{
    public override string ToSpeech() => Text;
}

/// <summary>His words to a <see cref="Request"/>, and the answer from the race as it stands. Words, not sentences: the first
/// rule that a word of his matches wins, in this order, so "fuel update" is fuel and not the race.</summary>
internal static class Requests
{
    /// <summary>Longest question read.</summary>
    public const int MaxChars = 500;

    private static readonly (Request Request, string[] Words)[] Rules =
    [
        (Request.Fuel, ["fuel", "gas", "litres", "liters"]),
        (Request.Strategy, ["strategy", "plan", "stint", "stop", "box", "pit"]),
        (Request.GapAhead, ["gap", "ahead", "front"]),
        (Request.Race, ["race", "update", "where", "position", "situation"]), // not "around": "lap time around Sebring" isn't one
    ];

    /// <summary>Each request as the page and the chat name it, in his order (12-27: "gap to car ahead, race update, strategy
    /// update, fuel update"), with the words that ask for it.</summary>
    public static IReadOnlyList<(Request Request, string Name, string[] Words)> Known { get; } =
    [
        (Request.GapAhead, "Gap ahead", WordsOf(Request.GapAhead)),
        (Request.Race, "Race update", WordsOf(Request.Race)),
        (Request.Fuel, "Fuel update", WordsOf(Request.Fuel)),
        (Request.Strategy, "Strategy update", WordsOf(Request.Strategy)),
    ];

    private static string[] WordsOf(Request request) => Array.Find(Rules, r => r.Request == request).Words
        ?? throw new InvalidOperationException($"no words for {request}");

    /// <summary>The request his words ask for; null when none matches (noted for the question list).</summary>
    public static Request? Match(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxChars)
        {
            return null;
        }
        string[] words = text.ToLowerInvariant().Split([' ', ',', '.', '?', '!', '\'', '"', '-'], StringSplitOptions.RemoveEmptyEntries);
        foreach ((Request request, string[] keys) in Rules)
        {
            if (words.Any(w => keys.Contains(w)))
            {
                return request;
            }
        }
        return null;
    }

    /// <summary>The calls that answer it, now; a plain line when there's nothing to measure yet. <paramref name="clock"/>: the
    /// race clock as the page shows it ("Lap 5 · 12:34 left"), for the race update.</summary>
    public static List<EventFact> Answer(Request request, Session session, Player player, (double AroundRangeS, string Clock) now)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(player);
        if (session.PlayerCar is null)
        {
            return [new PlainFact("You're not in the car")];
        }
        return request switch
        {
            Request.GapAhead => [GapAhead(session)],
            Request.Race => Race(session, now),
            Request.Fuel => [player.Fuel.Now(session) as EventFact ?? new PlainFact("No fuel number yet: it needs a green lap")],
            Request.Strategy => [player.Fuel.StintNow(session) as EventFact ?? new PlainFact("No stint yet: it needs a green lap")],
            _ => [new PlainFact("I can't answer that yet")],
        };
    }

    private static EventFact GapAhead(Session session)
    {
        Car me = session.PlayerCar!;
        if (me.Position <= 1)
        {
            return me.Position == 1 ? new PlainFact("You're leading") : new PlainFact("No place yet");
        }
        if (!session.Positions.TryGetValue(me.Position - 1, out int ahead) || session.Cars.GetValueOrDefault(ahead) is not { } car
            || me.GetGapTo(car) is not { } gap)
        {
            return new PlainFact($"No gap to P{me.Position - 1} yet");
        }
        return new GapFact(me.Position - 1, Math.Abs(gap), ahead);
    }

    private static List<EventFact> Race(Session session, (double AroundRangeS, string Clock) now)
    {
        List<EventFact> said = [AroundFact.Now(session, now.AroundRangeS) as EventFact ?? new PlainFact($"You're P{session.PlayerCar!.Position}, in the pits")];
        if (now.Clock.Length > 0)
        {
            said.Add(new PlainFact(now.Clock));
        }
        return said;
    }
}
