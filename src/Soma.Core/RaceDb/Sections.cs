namespace Soma;

/// <summary>A section of the lap in one session (his, 12-19), numbered from the first after the line; the last one
/// wraps the line when it holds it.</summary>
internal sealed record SectionRow(int SubSessionId, int SessionNum, int Section, double FromPct, double ToPct);

/// <summary>His time through a section, listed with the lap it starts in; clean when it touched neither pit road nor a
/// caution.</summary>
internal sealed record LapSectionRow(int SubSessionId, int SessionNum, int CarIdx, int Lap, int Section, double TimeS, bool Clean);

/// <summary>Sections cut where long flat-out runs end (his, 12-19: "we can split sections at the end of long flat out
/// bits, ofc exits of corners determine how fast a straight is"), just before the earliest braking for the corner that
/// follows; never at the line ("for timing's sake, no matter where the line is, it's still once a lap"). From his own
/// throttle and brake in the session: a run of <see cref="LongS"/> or more at <see cref="FlatThrottle"/> or more,
/// green and off pit road, ends somewhere he uses <see cref="MinUses"/> times or more.</summary>
internal sealed class SectionFinder
{
    public const double FlatThrottle = 0.95;

    /// <summary>His 12-19 pick from the Ricard laps: 4 s flat out is a long run.</summary>
    public const double LongS = 4;

    /// <summary>A run's end counts once he has ended runs there on at least half his laps, and at least this often
    /// (lines within <see cref="GroupLines"/>): a lift he makes now and then isn't the end of a flat-out run (12-19,
    /// Ricard: T7 and T10 lifts on a few of 20 laps made 8 sections, not 6).</summary>
    public const int MinUses = 3;

    /// <summary>Run ends this many timing lines apart are the same place (a lift varies by a few metres).</summary>
    public const int GroupLines = 3;

    /// <summary>The braking after a run's end is looked for this many lines back and on (about 3 % of a lap ahead).</summary>
    public const int BrakeBackLines = 3;

    public const int BrakeOnLines = 6;

    /// <summary>Rule 3: sections in a lap.</summary>
    public const int MaxSections = 40;

    private readonly int[] _ends = new int[TimingLines.Lines];
    private readonly int[] _brakes = new int[TimingLines.Lines];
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
                _ends[TimingLines.LineAt(_flatPct)]++;
            }
            _flatFromT = null;
        }
        if (on && !_braking && usable)
        {
            _brakes[TimingLines.LineAt(tick.LapPct)]++;
        }
        _braking = on;
    }

    /// <summary>Where the sections start, lap fractions in order: one cut a line before the earliest braking after each
    /// place his long runs end (the end itself with no braking near); empty under two.</summary>
    public List<double> Cuts()
    {
        var cuts = new SortedSet<int>();
        foreach (int end in Ends())
        {
            int cut = end;
            for (int k = -BrakeBackLines; k <= BrakeOnLines; k++) // rule 2: a fixed window
            {
                if (_brakes[Wrap(end + k)] > 0)
                {
                    cut = Wrap(end + k - 1);
                    break;
                }
            }
            cuts.Add(cut);
        }
        return cuts.Count < 2 ? [] : [.. cuts.Take(MaxSections).Select(c => (double)c / TimingLines.Lines)];
    }

    /// <summary>The places his long runs end: groups of lines with ends, each used <see cref="MinUses"/> times or more,
    /// at the group's most used line. The scan starts at an empty line so a group across the line stays whole.</summary>
    private List<int> Ends()
    {
        int n = TimingLines.Lines, start = Array.FindIndex(_ends, c => c == 0);
        var ends = new List<int>();
        if (start < 0)
        {
            return ends; // ends on every line: no flat-out run anywhere distinct
        }
        int gap = GroupLines + 1, best = -1, total = 0;
        for (int i = 1; i <= n; i++) // rule 2: once round the lap
        {
            int line = Wrap(start + i);
            if (_ends[line] > 0)
            {
                if (gap > GroupLines)
                {
                    (best, total) = (line, 0); // a new place
                }
                total += _ends[line];
                best = _ends[line] > _ends[best] ? line : best;
                gap = 0;
            }
            else if (++gap > GroupLines && best >= 0)
            {
                Close(ends, best, total);
                best = -1;
            }
        }
        if (best >= 0)
        {
            Close(ends, best, total);
        }
        return ends;
    }

    private void Close(List<int> ends, int best, int total)
    {
        if (total >= Math.Max(MinUses, _laps / 2))
        {
            ends.Add(best);
        }
    }

    private static int Wrap(int line) => ((line % TimingLines.Lines) + TimingLines.Lines) % TimingLines.Lines;
}
