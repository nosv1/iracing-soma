namespace Soma;

/// <summary>
/// iRating change estimate, ported from the broadcast project (claude-broadcasts-iracing
/// src/broadcast/irating.py, 12-08): the community's reverse-engineered iRacing formula, an estimate,
/// not iRacing's code. Each pair of drivers gets an Elo-style chance that one finishes ahead; a
/// driver's expected score is the sum against the field; the change scales the gap between drivers
/// actually beaten and that expectation. Everyone in the field counts as a starter.
/// </summary>
internal static class IRating
{
    public const int MaxField = 64;
    private static readonly double Scale = 1600 / Math.Log(2);

    /// <summary>Chance a driver rated <paramref name="mine"/> finishes ahead of one rated <paramref name="theirs"/>.</summary>
    public static double BeatChance(double mine, double theirs)
    {
        double a = Math.Exp(-mine / Scale), b = Math.Exp(-theirs / Scale);
        double ahead = (1 - a) * b;
        return ahead / ((1 - b) * a + ahead);
    }

    public static double ExpectedScore(IReadOnlyList<int> ratings, int me)
    {
        CheckField(ratings, me);
        double sum = 0;
        for (int i = 0; i < ratings.Count; i++)
        {
            if (i != me)
            {
                sum += BeatChance(ratings[me], ratings[i]);
            }
        }
        return sum;
    }

    /// <summary>Estimated change for <paramref name="me"/> finishing at <paramref name="position"/> (1-based).</summary>
    public static double ChangeAt(IReadOnlyList<int> ratings, int me, int position)
    {
        CheckField(ratings, me);
        int field = ratings.Count;
        ArgumentOutOfRangeException.ThrowIfLessThan(position, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(position, field);
        double fudge = (field / 2.0 - position) / 100;
        return (field - position - ExpectedScore(ratings, me) - fudge) * 200 / field;
    }

    /// <summary>The worst finishing position that still gains; 0 when even a win loses.</summary>
    public static int BreakEvenPosition(IReadOnlyList<int> ratings, int me)
    {
        CheckField(ratings, me);
        int best = 0;
        for (int position = 1; position <= ratings.Count; position++)
        {
            if (ChangeAt(ratings, me, position) > 0)
            {
                best = position;
            }
        }
        return best;
    }

    /// <summary>iRacing's strength of field: the exponential average of the ratings.</summary>
    public static int StrengthOfField(IReadOnlyList<int> ratings)
    {
        ArgumentNullException.ThrowIfNull(ratings);
        ArgumentOutOfRangeException.ThrowIfZero(ratings.Count);
        double sum = ratings.Sum(r => Math.Exp(-r / Scale));
        return (int)Math.Round(Scale * Math.Log(ratings.Count / sum));
    }

    private static void CheckField(IReadOnlyList<int> ratings, int me)
    {
        ArgumentNullException.ThrowIfNull(ratings);
        if (ratings.Count < 2 || ratings.Count > MaxField)
        {
            throw new ArgumentOutOfRangeException(nameof(ratings), ratings.Count, $"field outside 2..{MaxField}");
        }
        ArgumentOutOfRangeException.ThrowIfNegative(me);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(me, ratings.Count);
        if (ratings.Any(r => r <= 0))
        {
            throw new ArgumentException("iRatings must be positive", nameof(ratings));
        }
    }
}

/// <summary>His class's field from the session YAML: racers with an iRating, his index in it.</summary>
internal sealed record FieldRatings(IReadOnlyList<int> Ratings, int Me)
{
    public int MyRank => RankOf(Ratings[Me]);

    /// <summary>A rating's place in his class's field, the best 1; equal ratings share the better place.</summary>
    public int RankOf(int rating)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rating);
        return 1 + Ratings.Count(r => r > rating);
    }

    public int StrengthOfField => IRating.StrengthOfField(Ratings);

    /// <summary>Null when he isn't a racer here or his class has fewer than two rated drivers.</summary>
    public static FieldRatings? From(SessionInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (info.Me is not { IsRacer: true } me)
        {
            return null;
        }
        List<DriverEntry> field = [.. info.Drivers
            .Where(d => d.IsRacer && d.CarClassId == me.CarClassId && d.IRating > 0)
            .Take(IRating.MaxField)];
        int mine = field.FindIndex(d => d.CarIdx == me.CarIdx);
        return mine >= 0 && field.Count >= 2 ? new FieldRatings([.. field.Select(d => d.IRating)], mine) : null;
    }
}
