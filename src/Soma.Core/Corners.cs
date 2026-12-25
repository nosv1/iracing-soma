namespace Soma;

/// <summary>Corners picked from a track outline (12-18, his: "auto pick em and I'll edit it"): where the outline bends
/// tighter than <see cref="MaxRadiusM"/> for a turn of at least <see cref="MinTurnDeg"/>, one corner at the tightest
/// point of each bend. A bend that changes direction (a chicane) is two corners. His clicks fix the rest.</summary>
internal static class Corners
{
    /// <summary>Bends wider than this radius are straights or kinks.</summary>
    public const double MaxRadiusM = 300;

    /// <summary>A bend turning less than this in all is a kink, not a corner.</summary>
    public const double MinTurnDeg = 25;

    /// <summary>Points either side averaged into a point's heading change (smooths the traced outline's wobble).</summary>
    public const int SmoothPoints = 2;

    /// <summary>Rule 3: corners on one track.</summary>
    public const int Max = 60;

    /// <summary>Each corner's place on the lap (0–1 from the line), in lap order.</summary>
    public static List<double> Find(IReadOnlyList<double[]> points, double lengthM)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lengthM);
        int n = points.Count;
        if (n < 10)
        {
            return [];
        }
        double[] bend = Smoothed(Turning(points), SmoothPoints); // radians per point, + one way, − the other
        double limit = lengthM / n / MaxRadiusM; // a point's turn at the widest corner radius
        var corners = new List<double>();
        int start = FirstStraight(bend, limit);
        if (start < 0)
        {
            return []; // all bend, no straight: nothing to tell corners apart by
        }
        int i = 0;
        while (i < n && corners.Count < Max) // rule 2: each point is passed once
        {
            int at = (start + i) % n;
            if (Math.Abs(bend[at]) <= limit)
            {
                i++;
                continue;
            }
            int sign = Math.Sign(bend[at]), j = i;
            while (j < n && Math.Abs(bend[(start + j) % n]) > limit && Math.Sign(bend[(start + j) % n]) == sign)
            {
                j++;
            }
            if (Middle(bend, start, i, j) is { } apex)
            {
                corners.Add((double)apex / n);
            }
            i = j;
        }
        corners.Sort();
        return corners;
    }

    /// <summary>A bend's middle: the point where half its turning is done (the apex of an even corner); null for a
    /// bend under <see cref="MinTurnDeg"/>. The bend is points <paramref name="from"/> to <paramref name="to"/> − 1
    /// counted from <paramref name="start"/>.</summary>
    private static int? Middle(double[] bend, int start, int from, int to)
    {
        int n = bend.Length;
        double total = 0;
        for (int j = from; j < to; j++)
        {
            total += Math.Abs(bend[(start + j) % n]);
        }
        if (total * 180 / Math.PI < MinTurnDeg)
        {
            return null;
        }
        double done = 0;
        for (int j = from; j < to; j++)
        {
            done += Math.Abs(bend[(start + j) % n]);
            if (done >= total / 2)
            {
                return (start + j) % n;
            }
        }
        return (start + to - 1) % n;
    }

    /// <summary>The heading change at each point (wrapped to ±π), from the point before to the point after.</summary>
    public static double[] Turning(IReadOnlyList<double[]> p, double minStepM = 0.01)
    {
        int n = p.Count;
        double[] turn = new double[n];
        for (int i = 0; i < n; i++)
        {
            double[] a = p[(i - 1 + n) % n], b = p[i], c = p[(i + 1) % n];
            if (Math.Abs(c[0] - b[0]) + Math.Abs(c[1] - b[1]) < minStepM || Math.Abs(b[0] - a[0]) + Math.Abs(b[1] - a[1]) < minStepM)
            {
                continue; // a repeated point (a traced map starts with a few at the line) has no heading
            }
            double d = Math.Atan2(c[1] - b[1], c[0] - b[0]) - Math.Atan2(b[1] - a[1], b[0] - a[0]);
            turn[i] = Math.Atan2(Math.Sin(d), Math.Cos(d));
        }
        return turn;
    }

    /// <summary>Each value averaged with <paramref name="half"/> either side, round the lap.</summary>
    public static double[] Smoothed(double[] v, int half)
    {
        int n = v.Length;
        double[] s = new double[n];
        for (int i = 0; i < n; i++)
        {
            double sum = 0;
            for (int k = -half; k <= half; k++)
            {
                sum += v[(i + k + n) % n];
            }
            s[i] = sum / ((2 * half) + 1);
        }
        return s;
    }

    /// <summary>A point that isn't in a bend, so a bend across the line isn't split in two; −1 when there's none.</summary>
    private static int FirstStraight(double[] bend, double limit) => Array.FindIndex(bend, b => Math.Abs(b) <= limit);
}
