namespace Soma;

/// <summary>Where a pit stop's loss is timed (his, 12-19: "the drive-through time should be based on the last braking
/// point before the pit lane and the first braking point after the pit lane, not the whole lap"): from <see cref="FromPct"/>
/// to <see cref="ToPct"/>, lap fractions, the stretch wrapping the line when From is past To.</summary>
internal sealed record PitStretch(double FromPct, double ToPct);

/// <summary>When a car crosses each of <see cref="Lines"/> evenly spaced timing lines (12-19), so any stretch of the lap
/// can be timed once the session says where it is. A crossing is interpolated between frames; a jump forward too big to
/// drive (a tow, a reset to the pits) or a step back records nothing.</summary>
internal sealed class TimingLines
{
    public const int Lines = 200;

    /// <summary>Rule 3: crossings kept per car (a lap is <see cref="Lines"/>).</summary>
    public const int MaxCrossings = CarTrack.MaxLaps * Lines;

    /// <summary>Further than this in one frame isn't driving (10 Hz: 5 % of a lap is 290 m at Ricard in 0.1 s).</summary>
    public const double MaxStepPct = 0.05;

    private readonly List<(int Line, double T, bool Caution, bool Pit, int Lap)> _crossings = [];
    private (double Pct, double T, int Lap)? _prev;
    private bool _caution, _pit;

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
            if (step > 0 && step <= MaxStepPct)
            {
                Record(p.Pct, p.T, step, t, p.Lap); // the lap as it stood before this frame (the count may tick in it)
            }
        }
        _prev = (pct, t, lap);
    }

    /// <summary>The line nearest a lap fraction.</summary>
    public static int LineAt(double pct) => (int)Math.Round(((pct % 1) + 1) % 1 * Lines) % Lines;

    private void Record(double fromPct, double fromT, double step, double t, int lap)
    {
        int first = (int)Math.Floor(fromPct * Lines) + 1;
        int last = (int)Math.Floor((fromPct + step) * Lines);
        for (int k = first; k <= last && _crossings.Count < MaxCrossings; k++) // at most MaxStepPct × Lines lines a frame
        {
            double at = fromT + ((t - fromT) * (((double)k / Lines) - fromPct) / step);
            _crossings.Add((k % Lines, at, _caution, _pit, k >= Lines ? lap + 1 : lap)); // past the line: the next lap
        }
    }

    /// <summary>Every pass from one line to the other, in order: its start and end times, and whether any of it was under
    /// caution or on pit road. A pass ends at the first crossing of <paramref name="to"/> after a crossing of
    /// <paramref name="from"/>; a later crossing of <paramref name="from"/> before it restarts the pass.</summary>
    public List<(double FromT, double ToT, bool Caution, bool Pit)> Passes(int from, int to) =>
        [.. LapPasses(from, to).Select(p => (p.FromT, p.ToT, p.Caution, p.Pit))];

    /// <summary><see cref="Passes"/> with the lap each started in (the lap being driven, counted as iRacing completes them).</summary>
    public List<(double FromT, double ToT, bool Caution, bool Pit, int FromLap)> LapPasses(int from, int to)
    {
        var passes = new List<(double, double, bool, bool, int)>();
        (double T, bool Caution, bool Pit, int Lap)? start = null;
        foreach ((int line, double t, bool caution, bool pit, int lap) in _crossings)
        {
            if (line == from)
            {
                start = (t, caution, pit, lap);
            }
            else if (start is { } s)
            {
                start = (s.T, s.Caution || caution, s.Pit || pit, s.Lap);
                if (line == to)
                {
                    passes.Add((s.T, t, start.Value.Caution, start.Value.Pit, s.Lap));
                    start = null;
                }
            }
        }
        return passes;
    }
}

/// <summary>His braking points in a session (12-19): where the brake goes on (over <see cref="StraightBins.BrakeOn"/>
/// after being off) on track, green, off pit road, counted per timing line.</summary>
internal sealed class BrakePoints
{
    /// <summary>A braking point is one he used this many times or more.</summary>
    public const int MinUses = 3;

    private readonly int[] _uses = new int[TimingLines.Lines];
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
            _uses[TimingLines.LineAt(tick.LapPct)]++;
        }
        _braking = on;
    }

    private static double Wrap(double pct) => ((pct % 1) + 1) % 1;

    /// <summary>The stretch for a pit lane from <paramref name="entryPct"/> to <paramref name="exitPct"/>: the last braking
    /// point before the entry and the first after the exit, each within half a lap; the entry or exit itself without one.</summary>
    public PitStretch Stretch(double entryPct, double exitPct)
    {
        // The lines at or before the entry and at or after the exit, so the stretch holds all of pit road (the Glen: T1's
        // braking point, 0.040, is just before pit exit, 0.041).
        int entry = (int)Math.Floor(Wrap(entryPct) * TimingLines.Lines) % TimingLines.Lines;
        int exit = (int)Math.Ceiling(Wrap(exitPct) * TimingLines.Lines) % TimingLines.Lines;
        int from = entry, to = exit;
        for (int k = 0; k < TimingLines.Lines / 2; k++) // rule 2: half a lap each way
        {
            if (_uses[(entry - k + TimingLines.Lines) % TimingLines.Lines] >= MinUses)
            {
                from = (entry - k + TimingLines.Lines) % TimingLines.Lines;
                break;
            }
        }
        for (int k = 0; k < TimingLines.Lines / 2; k++)
        {
            if (_uses[(exit + k) % TimingLines.Lines] >= MinUses)
            {
                to = (exit + k) % TimingLines.Lines;
                break;
            }
        }
        return new PitStretch((double)from / TimingLines.Lines, (double)to / TimingLines.Lines);
    }
}
