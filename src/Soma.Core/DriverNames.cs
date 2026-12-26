using System.Text;

namespace Soma;

/// <summary>Drivers by name instead of position (his, 12-24: "I don't know who the hell P8 is"). His rule: the name without
/// the first name; numbers, initials and Jr / I / II go too; two with one name are said in full. In a class of several
/// cars the first call about a driver has the car, "Smith in the McLaren", then "Smith". The place comes with the
/// name the first time, and again when it isn't the one he last heard ("P8 Smith"; his, 12-24: "I don't know what position that
/// name is in, so there's no reference"). Without a name: the position.</summary>
internal sealed class DriverNames
{
    /// <summary>Rule 3: drivers remembered as met (the field), and words of a name looked at.</summary>
    private const int MaxDrivers = 64, MaxWords = 8;

    private static readonly string[] Suffixes = ["jr", "sr", "i", "ii", "iii", "iv", "v"];

    /// <summary>Makes as said; a car with none of them isn't named by its car (the street stocks).</summary>
    private static readonly string[] Makes =
    [
        "Acura", "Aston Martin", "Audi", "BMW", "Buick", "Cadillac", "Chevrolet", "Dallara", "Ferrari", "Ford", "Honda", "Hyundai",
        "Lamborghini", "Lexus", "Ligier", "Lotus", "Mazda", "McLaren", "Mercedes", "Nissan", "Pontiac", "Porsche", "Radical", "RAM",
        "Renault", "Subaru", "Toyota", "Volkswagen",
    ];

    /// <summary>A plain letter, then the ones said as it. A table: Soma runs without the system's language data, so .NET's own
    /// way of taking accents off does nothing here.</summary>
    private static readonly string[] Accented =
    [
        "aàáâãäåāăą", "cçćčĉċ", "dďđð", "eèéêëēĕėęě", "gğĝġģ", "hĥħ", "iìíîïĩīĭįı", "jĵ", "kķ", "lĺļľł", "nñńņňŋ", "oòóôõöøōŏő",
        "rŕŗř", "sśŝşšș", "tţťŧț", "uùúûüũūŭůűų", "wŵ", "yýÿŷ", "zźżž",
    ];

    /// <summary>Letters said as two.</summary>
    private static readonly Dictionary<char, string> Pairs = new() { ['ß'] = "ss", ['æ'] = "ae", ['Æ'] = "Ae", ['œ'] = "oe", ['Œ'] = "Oe", ['þ'] = "th", ['Þ'] = "Th" };

    /// <summary>The drivers named to him, each with the place last said (0: none was).</summary>
    private readonly Dictionary<int, int> _met = [];
    private int _event = -1;

    /// <summary>His own place as he last heard it; 0: not yet, or in a line cut off.</summary>
    private int _ownHeard;

    /// <summary>Notes the car a call is about as it's made, before it waits for its moment: positions change.</summary>
    public static EventFact About(EventFact fact, Session session)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentNullException.ThrowIfNull(session);
        if (fact.CarAbout >= 0)
        {
            return fact;
        }
        int At(int position) => session.Positions.GetValueOrDefault(position, -1);
        int about = fact switch
        {
            GapFact gap => gap.CarIdx,
            CaughtFact caught => caught.Gap.CarIdx,
            BehindFact behind => behind.CarIdx,
            PullingAwayFact away => away.CarIdx,
            BlueFact blue => blue.CarIdx,
            CarPitsFact pits => pits.CarIdx,
            CarPenaltyFact penalty => penalty.CarIdx,
            WentOffFact off => off.CarIdx,
            TowedFact towed => towed.CarIdx,
            SlowestAheadFact slowest => At(slowest.Position),
            PassFact pass => At(pass.Position),
            LeaveFact leave => At(leave.Position),
            BestLapFact { Mine: false, Position: { } position } => At(position),
            FlagsChangedFact { Cause: { OtherClass: null, Position: > 0 } cause } => At(cause.Position),
            _ => -1,
        };
        return about < 0 ? fact : fact with { CarAbout = about };
    }

    /// <summary>The call with its drivers' names, as it's said. <paramref name="said"/>: false to render it ahead, which
    /// doesn't count as having met the driver.</summary>
    public EventFact Name(EventFact fact, Session session, bool said)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentNullException.ThrowIfNull(session);
        if (session.SubSessionId != _event)
        {
            _met.Clear();
            _ownHeard = 0;
            _event = session.SubSessionId;
        }
        return WithOwnPlace(WithNames(fact, session, said), session, said);
    }

    /// <summary>Calls about a car near him: they place him too when his place is news.</summary>
    private static bool TellsOwnPlace(EventFact fact) =>
        fact is PassFact or GapFact or CaughtFact or SlowestAheadFact or BehindFact or PullingAwayFact;

    /// <summary>His own place with it in a race, when it isn't the one he last heard. After a stop and after passing a car that went off,
    /// the line says it already.</summary>
    private EventFact WithOwnPlace(EventFact fact, Session session, bool said)
    {
        int own = PlaceOf(session, session.PlayerCarIdx);
        bool tells = TellsOwnPlace(fact);
        if (!session.IsRace || own <= 0 || (!tells && fact is not (AroundFact or OffGainFact)))
        {
            return fact;
        }
        bool news = own != _ownHeard;
        if (said)
        {
            _ownHeard = own;
        }
        return tells && news ? fact with { OwnPlace = own } : fact;
    }

    private EventFact WithNames(EventFact fact, Session session, bool said)
    {
        if (fact.Brief) // the place every time and no car: short, and nothing of it counts as heard
        {
            return Spoken(session, fact.CarAbout) is { } driver && PlaceOf(session, fact.CarAbout) is > 0 and var at ? fact with { Name = $"P{at} {driver}" } : fact;
        }
        switch (fact)
        {
            case AroundFact around:
                return around with { Ahead = Named(around.Ahead, session, said), Behind = Named(around.Behind, session, said) };
            case LappedAheadFact { Racing.Count: 1 or 2 } lapped:
                string?[] names = [.. lapped.Racing.Select(p => Of(session, session.Positions.GetValueOrDefault(p, -1), said))];
                return Array.TrueForAll(names, n => n is not null) ? lapped with { Name = string.Join(" and ", names) } : lapped;
            case CaughtFact caught when Of(session, caught.CarAbout, said) is { } name:
                return caught with { Name = name, Gap = caught.Gap with { Name = Spoken(session, caught.CarAbout) } };
            default:
                return NamedIfSaid(fact, session, said);
        }
    }

    /// <summary>The name counts as heard only when the line has it: "P1 to P5 group ahead" is about P5's car without naming it, and the
    /// next call then left his place out (12-25, Langley: "There was a name called, and I had no idea what position that guy was in").</summary>
    private EventFact NamedIfSaid(EventFact fact, Session session, bool said)
    {
        if (Of(session, fact.CarAbout, said: false) is not { } who)
        {
            return fact;
        }
        EventFact named = fact with { Name = who };
        if (said && named.ToSpeech().Contains(who, StringComparison.Ordinal))
        {
            _ = Of(session, fact.CarAbout, said: true);
        }
        return named;
    }

    private Neighbour? Named(Neighbour? car, Session session, bool said) =>
        car is { LapsUp: >= 0, CarIdx: >= 0 } && Of(session, car.CarIdx, said) is { } name ? car with { Who = name } : car;

    /// <summary>A call was cut off: he may not have heard its car's place or make, or his own, so they're said again.</summary>
    public void Forget(EventFact cut)
    {
        ArgumentNullException.ThrowIfNull(cut);
        _met.Remove(cut.CarAbout);
        _ownHeard = TellsOwnPlace(cut) ? 0 : _ownHeard;
    }

    /// <summary>The driver as said now: the car with it the first time, the place when it's news; null without a name.</summary>
    private string? Of(Session session, int carIdx, bool said)
    {
        if (Spoken(session, carIdx) is not { } name)
        {
            return null;
        }
        bool met = _met.TryGetValue(carIdx, out int heard);
        int place = PlaceOf(session, carIdx);
        if (said && (met || _met.Count < MaxDrivers))
        {
            _met[carIdx] = place > 0 ? place : heard;
        }
        string placed = place > 0 && place != heard ? $"P{place} {name}" : name;
        return !met && MakeOf(session, carIdx) is { } make ? $"{placed} in the {make}" : placed;
    }

    /// <summary>The car's place in his class now, as the calls count it; 0 for another class's car or with none known.</summary>
    private static int PlaceOf(Session session, int carIdx) => session.Positions.FirstOrDefault(p => p.Value == carIdx).Key;

    /// <summary>The car's make when its class has more than one car.</summary>
    private static string? MakeOf(Session session, int carIdx)
    {
        IReadOnlyList<DriverEntry> drivers = session.Info?.Drivers ?? [];
        return drivers.FirstOrDefault(d => d.CarIdx == carIdx) is { } him
            && drivers.Any(d => d.IsRacer && d.CarClassId == him.CarClassId && d.CarId != him.CarId)
            ? Array.Find(Makes, m => him.CarName.Contains(m, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    /// <summary>His rule for one car; in full when another driver here has the same name; null without one.</summary>
    private static string? Spoken(Session session, int carIdx)
    {
        IReadOnlyList<DriverEntry> drivers = session.Info?.Drivers ?? [];
        if (carIdx < 0 || drivers.FirstOrDefault(d => d.CarIdx == carIdx && !d.IsPaceCar) is not { } him || Short(him.UserName) is not { Length: > 0 } name)
        {
            return null;
        }
        bool shared = drivers.Any(d => d.CarIdx != carIdx && d.IsRacer && Short(d.UserName).Equals(name, StringComparison.OrdinalIgnoreCase));
        return shared ? string.Join(' ', Words(him.UserName)) : name;
    }

    /// <summary>"John Ryan I" is "Ryan", "Juan P. de la Cruz2" is "de la Cruz"; a name of one word is itself.</summary>
    public static string Short(string userName)
    {
        List<string> words = Words(userName);
        return string.Join(' ', words.Count > 1 ? words.Skip(1) : words);
    }

    /// <summary>The words of a name worth saying: no digits, initials or suffixes, plain letters.</summary>
    private static List<string> Words(string userName)
    {
        ArgumentNullException.ThrowIfNull(userName);
        List<string> words = [.. PlainLetters(userName).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(MaxWords)];
        List<string> kept = [.. words.Where((w, i) => w.Trim('.').Length > 1 && !(i > 0 && Suffixes.Contains(w.Trim('.', ',').ToLowerInvariant())))];
        return kept.Count > 0 ? kept : words;
    }

    /// <summary>Letters, spaces, hyphens, apostrophes and points, with accents off: what the voice reads.</summary>
    private static string PlainLetters(string name)
    {
        var plain = new StringBuilder(name.Length);
        foreach (char c in name.Where(c => !char.IsDigit(c)))
        {
            plain.Append(Pairs.GetValueOrDefault(c) ?? PlainLetter(c).ToString());
        }
        return plain.ToString();
    }

    private static char PlainLetter(char c)
    {
        if (!char.IsLetter(c))
        {
            return c is '-' or '\'' or '.' ? c : ' ';
        }
        char lower = char.ToLowerInvariant(c);
        char plain = Array.Find(Accented, row => row.Contains(lower, StringComparison.Ordinal)) is { } found ? found[0] : lower;
        return char.IsUpper(c) ? char.ToUpperInvariant(plain) : plain;
    }
}
