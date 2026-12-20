namespace Soma;

/// <summary>What a session says about where sections go (12-20): on one timing line, how many of his long flat-out runs
/// ended there and how many times he started braking there, with the laps he drove on track in the session. A track's
/// sections are found from these summed over all its sessions, so they hold still from one session to the next.</summary>
internal sealed record SectionMarkRow(int SubSessionId, int SessionNum, int Laps, int Line, int Ends, int Brakes);

/// <summary>His car crossing a timing line (12-20): any stretch of the lap is timed from these, so sections can be moved
/// without reading the recordings again.</summary>
internal sealed record LapLineRow(int SubSessionId, int SessionNum, int CarIdx, int Lap, int Line, double AtS, bool Caution, bool Pit);

/// <summary>Sections cut where long flat-out runs end (his, 12-19: "we can split sections at the end of long flat out
/// bits, ofc exits of corners determine how fast a straight is"), just before the earliest braking for the corner that
/// follows; never at the line ("for timing's sake, no matter where the line is, it's still once a lap"). From his own
/// throttle and brake: a run of <see cref="LongS"/> or more at <see cref="FlatThrottle"/> or more, green and off pit
/// road, ends somewhere he uses on half his laps. Distances are metres (12-20), so a rule means the same at every track.</summary>
internal sealed class SectionFinder(LineGrid grid)
{
    public const double FlatThrottle = 0.95;

    /// <summary>His 12-19 pick from the Ricard laps: 4 s flat out is a long run.</summary>
    public const double LongS = 4;

    /// <summary>A run's end counts once he has ended runs there on at least half his laps, and at least this often
    /// (ends within <see cref="GroupM"/>): a lift he makes now and then isn't the end of a flat-out run (12-19,
    /// Ricard: T7 and T10 lifts on a few of 20 laps made 8 sections, not 6).</summary>
    public const int MinUses = 3;

    /// <summary>Run ends this close are the same place, m (his, 12-20: braking boards are 50 m apart).</summary>
    public const double GroupM = 50;

    /// <summary>The braking after a run's end is looked for this far back and this far on, m (a lift and coast before
    /// the brakes).</summary>
    public const double BrakeBackM = 50;

    public const double BrakeOnM = 150;

    /// <summary>Rule 3: sections in a lap.</summary>
    public const int MaxSections = 40;

    private readonly int[] _ends = new int[grid.Count];
    private readonly int[] _brakes = new int[grid.Count];
    private double? _flatFromT;
    private double _flatPct = -1;
    private bool _braking = true;
    private double _lastPct = -1;
    private int _laps;

    public void Add(PlayerTick tick, double t)
    {
        if (double.IsNaN(tick.Brake) || double.IsNaN(tick.Throttle) || !double.IsFinite(t))
        {
            return;
        }
        bool usable = tick.LapPct >= 0 && !tick.OnPitRoad && !tick.Caution;
        if (usable && _lastPct > 0.9 && tick.LapPct < 0.1)
        {
            _laps++; // across the line on track
        }
        _lastPct = usable ? tick.LapPct : -1;
        bool on = tick.Brake > StraightBins.BrakeOn;
        if (usable && tick.Throttle >= FlatThrottle && !on)
        {
            _flatFromT ??= t;
            _flatPct = tick.LapPct;
        }
        else
        {
            if (_flatFromT is { } from && t - from >= LongS && _flatPct >= 0)
            {
                _ends[grid.LineAt(_flatPct)]++;
            }
            _flatFromT = null;
        }
        if (on && !_braking && usable)
        {
            _brakes[grid.LineAt(tick.LapPct)]++;
        }
        _braking = on;
    }

    /// <summary>The session's marks: the lines with an end or a braking.</summary>
    public List<SectionMarkRow> Marks(int subSessionId, int sessionNum) =>
        [.. Enumerable.Range(0, grid.Count).Where(k => _ends[k] > 0 || _brakes[k] > 0)
            .Select(k => new SectionMarkRow(subSessionId, sessionNum, _laps, k, _ends[k], _brakes[k]))];

    /// <summary>This session's own cuts.</summary>
    public List<double> Cuts() => Cuts(grid, _laps, _ends, _brakes);

    /// <summary>Where the sections start, lap fractions in order: one cut a line before the earliest braking near each
    /// place long runs end (the end itself with no braking near); empty under two. <paramref name="ends"/> and
    /// <paramref name="brakes"/> are per line of <paramref name="grid"/>, over <paramref name="laps"/> laps (one session's,
    /// or a track's sessions summed).</summary>
    public static List<double> Cuts(LineGrid grid, int laps, IReadOnlyList<int> ends, IReadOnlyList<int> brakes)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(ends);
        ArgumentNullException.ThrowIfNull(brakes);
        if (ends.Count != grid.Count || brakes.Count != grid.Count)
        {
            throw new ArgumentException($"marks for {ends.Count} and {brakes.Count} lines, the grid has {grid.Count}");
        }
        int back = grid.LinesIn(BrakeBackM), on = grid.LinesIn(BrakeOnM);
        var cuts = new SortedSet<int>();
        foreach (int end in Ends(grid, laps, ends))
        {
            int cut = end;
            for (int k = -back; k <= on; k++) // rule 2: a fixed window
            {
                if (brakes[grid.Wrap(end + k)] > 0)
                {
                    cut = grid.Wrap(end + k - 1);
                    break;
                }
            }
            cuts.Add(cut);
        }
        return cuts.Count < 2 ? [] : [.. cuts.Take(MaxSections).Select(grid.PctOf)];
    }

    /// <summary>The places long runs end: groups of lines with ends, each used on half the laps and
    /// <see cref="MinUses"/> times or more, at the group's most used line. The scan starts at an empty line so a group
    /// across the line stays whole.</summary>
    private static List<int> Ends(LineGrid grid, int laps, IReadOnlyList<int> ends)
    {
        int n = grid.Count, group = grid.LinesIn(GroupM), need = Math.Max(MinUses, laps / 2);
        int start = Enumerable.Range(0, n).FirstOrDefault(k => ends[k] == 0, -1);
        var found = new List<int>();
        if (start < 0)
        {
            return found; // ends on every line: no flat-out run anywhere distinct
        }
        int gap = group + 1, best = -1, total = 0;
        for (int i = 1; i <= n; i++) // rule 2: once round the lap
        {
            int line = grid.Wrap(start + i);
            if (ends[line] > 0)
            {
                if (gap > group)
                {
                    (best, total) = (line, 0); // a new place
                }
                total += ends[line];
                best = ends[line] > ends[best] ? line : best;
                gap = 0;
            }
            else if (++gap > group && best >= 0)
            {
                AddIf(found, best, total >= need);
                best = -1;
            }
        }
        AddIf(found, best, best >= 0 && total >= need);
        return found;
    }

    private static void AddIf(List<int> found, int line, bool used)
    {
        if (used)
        {
            found.Add(line);
        }
    }
}
