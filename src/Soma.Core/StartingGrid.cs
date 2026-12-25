namespace Soma;

/// <summary>A car's place in iRacing's qualifying list (YAML QualifyResultsInfo), 1-based, over all and in its class;
/// <paramref name="FastestTimeS"/> is -1 without a time.</summary>
internal sealed record QualifiedEntry(int CarIdx, int Position, int ClassPosition, double FastestTimeS = -1);

/// <summary>What the order on the page is.</summary>
internal enum GridOrder
{
    /// <summary>Nobody has qualified yet, or the event has no qualifying (iRacing then gives no list, ever): by iRating.</summary>
    ByIRating,

    /// <summary>Qualifying as it stands.</summary>
    Provisional,

    /// <summary>The race session is open: the grid.</summary>
    Set,
}

/// <summary>One driver on it. <paramref name="Place"/>: in his class, null when iRacing hasn't placed him (joined after qualifying,
/// or no list yet). <paramref name="IRating"/> 0: none. <paramref name="ChangeHere"/>: his own iRating change if he finishes in
/// this row's place, an estimate; null without ratings.</summary>
internal sealed record GridRow(int? Place, string Name, int IRating, double? QualiS, bool Me, int RacedBefore, double? ChangeHere)
{
    /// <summary>His place by iRating in the class (his, 12-25), counted as Expected is; null without a rating.</summary>
    public int? Rank { get; init; }

    /// <summary>Places the grid has him ahead of that (+) or behind it (-): <see cref="Rank"/> − <see cref="Place"/>; null
    /// without either.</summary>
    public int? AheadOfRank => Rank - Place;

    /// <summary>Licence and safety rating, "A 2.85" (his, 12-25); null when he has none here.</summary>
    public string? Licence { get; init; }
}

/// <summary>The grid in the briefing (his, 12-25: "like the qualifying order and the starting position and all that once we know it ...
/// iRating line, current, iRating expected position"): his class's field in order, and the numbers Soma says on the grid. The
/// numbers are <see cref="FieldRatings"/>', the calls' own, so the page and the voice can't differ.
/// iRacing's qualifying list is the grid (12-25, checked on 47 recorded races: the same order as the cars stood, but for the two
/// in a row, side by side); drivers without a time are in it. Before the green iRacing gives no car a position.</summary>
internal sealed record StartingGrid(GridOrder Order, IReadOnlyList<GridRow> Rows)
{
    /// <summary>His place in his class; null until iRacing has one.</summary>
    public int? MyPlace { get; init; }

    /// <summary>His place among every class; null in a one-class race.</summary>
    public int? OverallPlace { get; init; }

    /// <summary>Every rated number is null together: a field with fewer than two ratings (<see cref="FieldRatings.From"/>).</summary>
    public int? MyIRating { get; init; }

    public int? StrengthOfField { get; init; }

    /// <summary>His rank by iRating: where he's expected to finish.</summary>
    public int? Expected { get; init; }

    /// <summary>The worst finish that still gains; 0 when even a win loses.</summary>
    public int? IRatingLine { get; init; }

    /// <summary>The field in the loaded event; null without a race in it, or when he isn't driving.</summary>
    /// <param name="info">The session YAML.</param>
    /// <param name="sessionNum">The session under way: the order is the grid once that's the race.</param>
    /// <param name="familiar">Drivers he has raced before.</param>
    public static StartingGrid? From(SessionInfo info, int sessionNum, IReadOnlyList<FamiliarDriver> familiar)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(familiar);
        if (info.Me is not { IsRacer: true } me || !info.Sessions.Any(s => SessionTypes.Parse(s.SessionType).IsRace()))
        {
            return null;
        }
        Dictionary<int, QualifiedEntry> placed = info.Qualified.GroupBy(q => q.CarIdx).ToDictionary(g => g.Key, g => g.First());
        GridOrder order = OrderOf(info, sessionNum);
        List<DriverEntry> field = [.. info.Drivers.Where(d => d.IsRacer && d.CarClassId == me.CarClassId).Take(IRating.MaxField)];
        QualifiedEntry? PlaceOf(DriverEntry d) => order == GridOrder.ByIRating ? null : placed.GetValueOrDefault(d.CarIdx);
        field = [.. field.OrderBy(d => PlaceOf(d)?.ClassPosition ?? int.MaxValue).ThenByDescending(d => d.IRating)];
        FieldRatings? ratings = FieldRatings.From(info);
        Dictionary<int, int> raced = familiar.GroupBy(f => f.UserId).ToDictionary(g => g.Key, g => g.First().Times);
        List<GridRow> rows = [.. field.Select((d, i) => new GridRow(
            PlaceOf(d)?.ClassPosition, RaceHistory.SpokenName(d.UserName), d.IRating,
            PlaceOf(d) is { FastestTimeS: > 0 and var time } ? time : null, d.CarIdx == me.CarIdx, raced.GetValueOrDefault(d.UserId),
            ChangeAt(ratings, PlaceOf(d)?.ClassPosition ?? i + 1))
        {
            Rank = d.IRating > 0 ? ratings?.RankOf(d.IRating) : null,
            Licence = SafetyRating.Shown(d.LicString),
        })];
        bool multiclass = info.Drivers.Any(d => d.IsRacer && d.CarClassId != me.CarClassId);
        return new StartingGrid(order, rows)
        {
            MyPlace = PlaceOf(me)?.ClassPosition,
            OverallPlace = multiclass ? PlaceOf(me)?.Position : null,
            MyIRating = ratings?.Ratings[ratings.Me],
            StrengthOfField = ratings?.StrengthOfField,
            Expected = ratings?.MyRank,
            IRatingLine = ratings is null ? null : IRating.BreakEvenPosition(ratings.Ratings, ratings.Me),
        };
    }

    private static double? ChangeAt(FieldRatings? field, int place) =>
        field is not null && place <= field.Ratings.Count ? IRating.ChangeAt(field.Ratings, field.Me, place) : null;

    /// <summary>iRacing lists everyone before the first time is set, which isn't an order yet: a list with no times counts only in the
    /// race session (nobody set one, and that's how they line up).</summary>
    private static GridOrder OrderOf(SessionInfo info, int sessionNum)
    {
        if (info.Qualified.Count == 0)
        {
            return GridOrder.ByIRating;
        }
        if (info.FindSession(sessionNum) is { } now && SessionTypes.Parse(now.SessionType).IsRace())
        {
            return GridOrder.Set;
        }
        return info.Qualified.Any(q => q.FastestTimeS > 0) ? GridOrder.Provisional : GridOrder.ByIRating;
    }
}
