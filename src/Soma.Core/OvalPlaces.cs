namespace Soma;

/// <summary>Places on an oval as he says them (his, 12-25: "it's on turn 2 ... it's on the back straight ... it's entering turn 3").</summary>
internal enum OvalSpot
{
    Turn1,
    Turn2,
    BackStraight,
    Turn3,
    Turn4,
    FrontStretch,
}

/// <summary>Where a place starts, 0–1 from the line.</summary>
internal sealed record OvalPlace(double Pct, OvalSpot Spot);

/// <summary>
/// An oval's turns and straights from its traced outline. The Track tab's corners (<see cref="Corners"/>) can't tell: they go by a
/// radius, and Talladega's turns are wider than it (none found), Michigan's are three. Here a bend is where the track turns more than
/// its average over the lap (360° a lap), which holds at any length; a dogleg or a tri-oval's front is under <see cref="MinBendDeg"/>.
/// Two bends are turns 1 and 2, then 3 and 4, each split where half its turning is done; three (Pocono) are a turn each.
/// </summary>
internal static class OvalPlaces
{
    /// <summary>A bend turning less than this is a dogleg or the tri-oval (Phoenix's 35°).</summary>
    public const double MinBendDeg = 50;

    /// <summary>Each point's turning is averaged over this share of the lap either side.</summary>
    private const double SmoothLaps = 0.015;

    /// <summary>Straighter for less than this share of the lap is still the same bend (South Boston, Lanier).</summary>
    private const double GapLaps = 0.05;

    /// <summary>Closer points have no heading worth reading (a trace starts with a few at the line).</summary>
    private const double MinStepM = 0.1;

    /// <summary>Rule 2 and 3: points read, as a trace has 400.</summary>
    private const int MaxPoints = 5000;

    /// <summary>A bend, in points: where it starts, where half its turning is done, its last point.</summary>
    private readonly record struct Bend(int From, int Middle, int To);

    /// <summary>The places in lap order; none when the outline isn't an oval of two or three bends.</summary>
    public static List<OvalPlace> Find(IReadOnlyList<double[]> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(points.Count, MaxPoints);
        if (points.Count < 40)
        {
            return [];
        }
        double[] turning = Corners.Turning(points, MinStepM);
        double way = turning.Sum() >= 0 ? 1 : -1;
        double[] bend = Corners.Smoothed([.. turning.Select(t => t * way)], (int)Math.Round(points.Count * SmoothLaps));
        List<Bend> bends = Bends(bend);
        double At(int point) => (double)(point % points.Count) / points.Count;
        List<OvalPlace> places = bends switch
        {
            [var a, var b] =>
            [
                new(At(a.From), OvalSpot.Turn1), new(At(a.Middle), OvalSpot.Turn2), new(At(a.To), OvalSpot.BackStraight),
                new(At(b.From), OvalSpot.Turn3), new(At(b.Middle), OvalSpot.Turn4), new(At(b.To), OvalSpot.FrontStretch),
            ],
            [var a, var b, var c] =>
            [
                new(At(a.From), OvalSpot.Turn1), new(At(b.From), OvalSpot.Turn2), new(At(c.From), OvalSpot.Turn3), new(At(c.To), OvalSpot.FrontStretch),
            ],
            _ => [],
        };
        return [.. places.OrderBy(p => p.Pct)];
    }

    /// <summary>The bends in lap order from the line, each found from a point that isn't in one, so none is cut at the line.</summary>
    private static List<Bend> Bends(double[] bend)
    {
        int n = bend.Length, gap = (int)(n * GapLaps);
        double average = 2 * Math.PI / n;
        int start = Array.FindIndex(bend, b => b <= average);
        var found = new List<Bend>();
        if (start < 0)
        {
            return found; // a circle
        }
        for (int i = 0; i < n; i++)
        {
            if (bend[(start + i) % n] <= average)
            {
                continue;
            }
            int last = i;
            for (int j = i + 1; j < n && j - last <= gap; j++)
            {
                last = bend[(start + j) % n] > average ? j : last;
            }
            if (Split(bend, start + i, start + last) is { } turn)
            {
                found.Add(turn);
            }
            i = last;
        }
        return [.. found.OrderBy(b => b.From % n)];
    }

    /// <summary>The bend from one point to another with its middle; null when it turns too little to be one.</summary>
    private static Bend? Split(double[] bend, int from, int to)
    {
        double total = 0, done = 0;
        for (int i = from; i <= to; i++)
        {
            total += bend[i % bend.Length];
        }
        if (total * 180 / Math.PI < MinBendDeg)
        {
            return null;
        }
        int middle = from;
        while (middle < to && done + bend[middle % bend.Length] < total / 2)
        {
            done += bend[middle % bend.Length];
            middle++;
        }
        return new Bend(from, middle, to);
    }
}
