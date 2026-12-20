namespace Soma;

/// <summary>Where a pit stop's loss is timed (his, 12-19: "the drive-through time should be based on the last braking
/// point before the pit lane and the first braking point after the pit lane, not the whole lap"): from <see cref="FromPct"/>
/// to <see cref="ToPct"/>, lap fractions, the stretch wrapping the line when From is past To.</summary>
internal sealed record PitStretch(double FromPct, double ToPct);

/// <summary>The timing lines of a track (his, 12-20: "usually those braking markers are spaced every 50 meters, so plus
/// or minus 50 meters is ideal, so then your lines can be every 25 meters"): evenly spaced, <see cref="SpacingM"/> apart
/// or as near as a whole number round the lap allows, so a line is the same distance at every track. Line 0 is the
/// start/finish line.</summary>
internal sealed class LineGrid
{
    public const double SpacingM = 25;

    /// <summary>Rule 3: lines per lap (50 km of track).</summary>
    public const int MaxCount = 2_000;

    /// <summary>Lines on a track too short to hold more, or one whose length isn't known (its lines are then
    /// <see cref="SpacingM"/> apart on paper).</summary>
    public const int MinCount = 4;
    public const int UnknownCount = 200;

    private LineGrid(int count, double lengthM) => (Count, LengthM) = (count, lengthM);

    public int Count { get; }

    /// <summary>The lap's length, m (on paper for a track whose length isn't known).</summary>
    public double LengthM { get; }

    public double MetresApart => LengthM / Count;

    /// <summary>The lines for a track <paramref name="lengthM"/> long.</summary>
    public static LineGrid For(double lengthM) =>
        double.IsFinite(lengthM) && lengthM > 0
            ? new LineGrid(Math.Clamp((int)Math.Round(lengthM / SpacingM), MinCount, MaxCount), lengthM)
            : new LineGrid(UnknownCount, UnknownCount * SpacingM);

    /// <summary>The line nearest a lap fraction.</summary>
    public int LineAt(double pct) => Wrap((int)Math.Round(Wrap01(pct) * Count));

    /// <summary>A line's place on the lap, 0–1 from the line.</summary>
    public double PctOf(int line) => (double)Wrap(line) / Count;

    /// <summary>Whole lines in <paramref name="metres"/>, at least one.</summary>
    public int LinesIn(double metres) => Math.Max(1, (int)Math.Round(metres / MetresApart));

    public int Wrap(int line) => ((line % Count) + Count) % Count;

    public static double Wrap01(double pct) => ((pct % 1) + 1) % 1;
}

/// <summary>A car crossing a timing line: when, whether under caution or on pit road, and the lap being driven (the out lap
/// is 0).</summary>
internal readonly record struct LineCrossing(int Line, double T, bool Caution, bool Pit, int Lap);

/// <summary>When a car crosses each timing line (12-19), so any stretch of the lap can be timed once the session says where
/// it is. A crossing is interpolated between frames; a jump forward faster than <see cref="MaxMps"/> (a tow, a reset to
/// the pits) or a step back records nothing.</summary>
internal sealed class TimingLines(LineGrid grid)
{
    /// <summary>Faster than this between frames isn't driving, m/s (12-20: was 5 % of the lap a frame, 290 m at Ricard
    /// but 1.3 km at the Nürburgring 24h; 150 m/s is 540 km/h).</summary>
    public const double MaxMps = 150;

    private readonly List<LineCrossing> _crossings = [];
    private (double Pct, double T, int Lap)? _prev;
    private bool _caution, _pit;

    public LineGrid Grid => grid;

    /// <summary>Rule 3: crossings kept per car.</summary>
    public int MaxCrossings => CarTrack.MaxLaps * grid.Count;

    public IReadOnlyList<LineCrossing> Crossings => _crossings;

    /// <summary>A car's place this frame; <paramref name="caution"/> and <paramref name="onPitRoad"/> mark the crossings
    /// made since the last frame.</summary>
    public void Update(double pct, double t, bool caution, bool onPitRoad, int lap = 0)
    {
        _caution = caution;
        _pit = onPitRoad;
        if (pct is < 0 or >= 1 || !double.IsFinite(t))
        {
            _prev = null;
            return;
        }
        if (_prev is { } p && t > p.T)
        {
            double step = pct >= p.Pct ? pct - p.Pct : pct + 1 - p.Pct;
            if (step > 0 && step < 0.5 && step * grid.LengthM / (t - p.T) <= MaxMps)
            {
                Record(p.Pct, p.T, step, t, p.Lap); // the lap as it stood before this frame (the count may tick in it)
            }
        }
        _prev = (pct, t, lap);
    }

    private void Record(double fromPct, double fromT, double step, double t, int lap)
    {
        int n = grid.Count;
        int first = (int)Math.Floor(fromPct * n) + 1;
        int last = (int)Math.Floor((fromPct + step) * n);
        for (int k = first; k <= last && _crossings.Count < MaxCrossings; k++) // under half a lap of lines a frame
        {
            double at = fromT + ((t - fromT) * (((double)k / n) - fromPct) / step);
            _crossings.Add(new LineCrossing(k % n, at, _caution, _pit, k >= n ? lap + 1 : lap)); // past the line: the next lap
        }
    }

    /// <summary>Every pass from one line to the other, in order: its start and end times, and whether any of it was under
    /// caution or on pit road.</summary>
    public List<(double FromT, double ToT, bool Caution, bool Pit)> Passes(int from, int to) =>
        [.. LapPasses(_crossings, from, to).Select(p => (p.FromT, p.ToT, p.Caution, p.Pit))];

    /// <summary>Every pass from one line to the other in <paramref name="crossings"/> (in time order), with the lap each
    /// started in. A pass ends at the first crossing of <paramref name="to"/> after a crossing of <paramref name="from"/>;
    /// a later crossing of <paramref name="from"/> before it restarts the pass.</summary>
    public static List<(double FromT, double ToT, bool Caution, bool Pit, int FromLap)> LapPasses(
        IReadOnlyList<LineCrossing> crossings, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(crossings);
        var passes = new List<(double, double, bool, bool, int)>();
        (double T, bool Caution, bool Pit, int Lap)? start = null;
        foreach (LineCrossing c in crossings)
        {
            if (c.Line == from)
            {
                start = (c.T, c.Caution, c.Pit, c.Lap);
            }
            else if (start is { } s)
            {
                start = (s.T, s.Caution || c.Caution, s.Pit || c.Pit, s.Lap);
                if (c.Line == to)
                {
                    passes.Add((s.T, c.T, start.Value.Caution, start.Value.Pit, s.Lap));
                    start = null;
                }
            }
        }
        return passes;
    }
}

/// <summary>His braking points in a session (12-19): where the brake goes on (over <see cref="StraightBins.BrakeOn"/>
/// after being off) on track, green, off pit road, counted per timing line.</summary>
internal sealed class BrakePoints(LineGrid grid)
{
    /// <summary>A braking point is one he used this many times or more.</summary>
    public const int MinUses = 3;

    private readonly int[] _uses = new int[grid.Count];
    private bool _braking = true; // the first frame isn't a brake going on

    public void Add(PlayerTick tick)
    {
        if (double.IsNaN(tick.Brake))
        {
            return; // no pedal reading this frame
        }
        bool on = tick.Brake > StraightBins.BrakeOn;
        if (on && !_braking && tick.LapPct >= 0 && !tick.OnPitRoad && !tick.Caution)
        {
            _uses[grid.LineAt(tick.LapPct)]++;
        }
        _braking = on;
    }

    /// <summary>The stretch for a pit lane from <paramref name="entryPct"/> to <paramref name="exitPct"/>: the last braking
    /// point before the entry and the first after the exit, each within half a lap; the entry or exit itself without one.</summary>
    public PitStretch Stretch(double entryPct, double exitPct)
    {
        // The lines at or before the entry and at or after the exit, so the stretch holds all of pit road (the Glen: T1's
        // braking point, 0.040, is just before pit exit, 0.041).
        int entry = grid.Wrap((int)Math.Floor(LineGrid.Wrap01(entryPct) * grid.Count));
        int exit = grid.Wrap((int)Math.Ceiling(LineGrid.Wrap01(exitPct) * grid.Count));
        int from = entry, to = exit;
        for (int k = 0; k < grid.Count / 2; k++) // rule 2: half a lap each way
        {
            if (_uses[grid.Wrap(entry - k)] >= MinUses)
            {
                from = grid.Wrap(entry - k);
                break;
            }
        }
        for (int k = 0; k < grid.Count / 2; k++)
        {
            if (_uses[grid.Wrap(exit + k)] >= MinUses)
            {
                to = grid.Wrap(exit + k);
                break;
            }
        }
        return new PitStretch(grid.PctOf(from), grid.PctOf(to));
    }
}
