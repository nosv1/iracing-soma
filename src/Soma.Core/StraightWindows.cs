namespace Soma;

/// <summary>A straight on the lap, from <see cref="Start"/> to <see cref="End"/> (shares of the lap from the
/// line; <see cref="End"/> is below <see cref="Start"/> when it runs across the line).</summary>
internal readonly record struct StraightWindow(double Start, double End)
{
    /// <summary>Its share of the lap.</summary>
    public double Length => End > Start ? End - Start : End + 1 - Start;
}

/// <summary>
/// Straight counts per stretch (<see cref="StraightBins"/>, summed over his races at a track) into the
/// windows a call can be said in (Chris, 12-10). A stretch is straight when he was straight there on at
/// least <c>minShare</c> of his clean laps; a gap of fewer than <c>joinBins</c> stretches between two
/// straights is joined (one twitch doesn't split a straight). Stretches never seen on a clean lap are not straight.
/// </summary>
internal static class StraightWindows
{
    /// <summary>Calm on at least half his clean laps.</summary>
    public const double DefaultMinShare = 0.5;

    /// <summary>Gaps under 1% of the lap are joined.</summary>
    public const int DefaultJoinBins = 4;

    /// <summary>His pick (12-10, rule A, after the Spa yaw map): flat out and turning under 14 °/s is calm.</summary>
    public const double DefaultFlatDegS = 14;

    public static List<StraightWindow> Find(IReadOnlyList<int> laps, IReadOnlyList<int> straight, double minShare, int joinBins)
    {
        ArgumentNullException.ThrowIfNull(laps);
        ArgumentNullException.ThrowIfNull(straight);
        if (laps.Count != StraightBins.Bins || straight.Count != StraightBins.Bins)
        {
            throw new ArgumentException($"need {StraightBins.Bins} stretches");
        }
        ArgumentOutOfRangeException.ThrowIfNegative(joinBins);
        const int n = StraightBins.Bins;
        bool[] isStraight = new bool[n];
        for (int b = 0; b < n; b++)
        {
            isStraight[b] = laps[b] > 0 && straight[b] >= minShare * laps[b];
        }
        int start = Array.FindIndex(isStraight, b => b);
        if (start < 0)
        {
            return [];
        }
        if (Array.TrueForAll(isStraight, b => b))
        {
            return [new StraightWindow(0, 1)];
        }
        // Start at a stretch where straight begins, so every run read from there is whole.
        int first = Enumerable.Range(0, n).First(b => isStraight[b] && !isStraight[(b + n - 1) % n]);
        return Windows(Join(Runs(isStraight, first), joinBins), n);
    }

    /// <summary>Alternating runs (straight or not, first stretch, length) from <paramref name="first"/>, once round the lap.</summary>
    private static List<(bool Straight, int From, int Length)> Runs(bool[] isStraight, int first)
    {
        int n = isStraight.Length;
        var runs = new List<(bool, int, int)>(n);
        int from = first;
        int length = 0;
        for (int i = 0; i < n; i++)
        {
            int b = (first + i) % n;
            if (length > 0 && isStraight[b] != isStraight[from])
            {
                runs.Add((isStraight[from], from, length));
                (from, length) = (b, 0);
            }
            length++;
        }
        runs.Add((isStraight[from], from, length));
        return runs;
    }

    /// <summary>Straights with a short gap between them become one. Runs start with a straight and alternate,
    /// so every gap has a straight on each side; the last gap sits between the last straight and the first.</summary>
    private static List<(int From, int Length)> Join(List<(bool Straight, int From, int Length)> runs, int joinBins)
    {
        var joined = new List<(int From, int Length)>(runs.Count);
        bool gapJoined = false;
        foreach ((bool straight, int from, int length) in runs)
        {
            if (straight && gapJoined)
            {
                joined[^1] = (joined[^1].From, joined[^1].Length + length);
            }
            else if (straight)
            {
                joined.Add((from, length));
            }
            else if (length < joinBins)
            {
                joined[^1] = (joined[^1].From, joined[^1].Length + length);
            }
            gapJoined = !straight && length < joinBins;
        }
        if (gapJoined && joined.Count > 1)
        {
            // The gap across the line was short: the last straight runs on into the first.
            joined[0] = (joined[^1].From, joined[^1].Length + joined[0].Length);
            joined.RemoveAt(joined.Count - 1);
        }
        return joined;
    }

    private static List<StraightWindow> Windows(List<(int From, int Length)> straights, int n)
    {
        var windows = new List<StraightWindow>(straights.Count);
        foreach ((int from, int length) in straights)
        {
            windows.Add(length >= n
                ? new StraightWindow(0, 1)
                : new StraightWindow((double)(from % n) / n, (double)((from + length) % n) / n));
        }
        return [.. windows.OrderBy(w => w.Start)];
    }
}
