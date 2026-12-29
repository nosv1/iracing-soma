namespace Soma;

/// <summary>A reading of his tread as races.db keeps it: at a stop (the tyres that came in, as iRacing reports them in the box)
/// or at the session's end. <paramref name="AfterLap"/>: his laps done when it was read (a stop's lap; 0 before his first
/// crossing; the end: his last lap). <paramref name="TreadPct"/>: LF, RF, LR, RR, the mean of each tyre's three strips, null
/// where none was read (a drive-through). <paramref name="TyresChanged"/>: tyres iRacing saw changed at the stop.</summary>
internal sealed record TreadReading(int AfterLap, IReadOnlyList<double?> TreadPct, int TyresChanged);

/// <summary>A lap's tyres (his, 12-28: "show the tire age per lap. Because just because I pit doesn't mean I took new tires").
/// <paramref name="LapsOnSet"/>: laps on the oldest tyre, this one included. <paramref name="TreadPct"/>: tread left on the most
/// worn tyre at the lap's end, straight between readings; null past the last reading. <paramref name="NewTyres"/>: tyres that
/// went on just before this lap (4: a new set). <paramref name="Assumed"/>: the session's first set was taken as new, with no
/// reading before his first lap. <paramref name="Tyres"/>: each tyre's estimate, LF, RF, LR, RR.</summary>
internal sealed record TyreAgeLap(int Lap, int LapsOnSet, double? TreadPct, int NewTyres, bool Assumed, IReadOnlyList<double?> Tyres);

/// <summary>Tyre age lap by lap, from the readings. A new tyre is told by the readings, not by a visit to pit road: tread never
/// grows, so a reading above the one before means a new tyre went on at a stop between them (Motegi 12-28, a reset in the garage
/// at lap 31 gave a new set with no tyres changed: 70 % in, 94 % at the end); or iRacing saw it changed. Between two readings the
/// tread is taken as falling in a straight line (his, 12-28: "just assume it's linear").</summary>
internal static class TyreAge
{
    public const int Tyres = 4;

    /// <summary>Rule 3: readings one session holds (a stop each, and the end).</summary>
    public const int MaxReadings = 500;

    /// <summary>A new tyre's tread, %.</summary>
    public const double NewPct = 100;

    /// <summary>A reading this much over the one before it is a new tyre: tread never grows; iRacing's numbers are floats, and the
    /// smallest real wear seen over laps is 0.2 (the Ricard race 12-25, 99.8 to 99.6 over six laps). Claude's pick, 12-28.</summary>
    public const double RisePct = 0.1;

    /// <summary>A reading the same as the one before over laps driven is iRacing's held value, not a new one: tread falls every lap
    /// (Pocono 12-09, the lap-75 stop showed lap 70's numbers).</summary>
    private const double SamePct = 1e-9;

    /// <summary>His laps done when a stop's tread was read: its lap, or 0 when it came before his first crossing (a sit in the
    /// stall before the start: the tyres he set off on).</summary>
    public static int ReadAfter(int stopLap, double? inAtS, double? firstLineS)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stopLap);
        return inAtS is { } at && (firstLineS is null || at < firstLineS) ? 0 : stopLap;
    }

    /// <summary>Each lap's tyres, for his laps in order and the session's readings in time order (the end reading last).</summary>
    public static List<TyreAgeLap> Of(IReadOnlyList<int> laps, IReadOnlyList<TreadReading> readings)
    {
        ArgumentNullException.ThrowIfNull(laps);
        ArgumentNullException.ThrowIfNull(readings);
        List<TreadReading> read = [.. readings.Take(MaxReadings)];
        if (read.Any(r => r.TreadPct.Count != Tyres))
        {
            throw new ArgumentException($"a reading needs {Tyres} tyres", nameof(readings));
        }
        TyreTrack[] tracks = [.. Enumerable.Range(0, Tyres).Select(t => TyreTrack.Of(read, t))];
        var result = new List<TyreAgeLap>();
        Fit?[] before = new Fit?[Tyres];
        foreach (int lap in laps.Take(Debrief.MaxLaps))
        {
            Fit[] fits = [.. tracks.Select(t => t.FitFor(lap))];
            double?[] tread = [.. tracks.Select(t => t.TreadAt(lap))];
            int fresh = Enumerable.Range(0, Tyres).Count(t => fits[t].Known && !ReferenceEquals(fits[t], before[t]));
            result.Add(new TyreAgeLap(lap, fits.Max(f => Math.Max(1, lap - f.AfterLap)),
                tread.All(v => v is not null) ? tread.Min() : null, fresh,
                tracks.Any(t => t.AssumedAt(lap)), tread));
            fits.CopyTo(before, 0);
        }
        return result;
    }

    /// <summary>A tyre going on after <paramref name="AfterLap"/> laps; <paramref name="Known"/>: seen new (read new, changed,
    /// or a rise), not taken as new at the session's start.</summary>
    private sealed record Fit(int AfterLap, bool Known);

    /// <summary>The tread falling in a straight line from one point to the next (<paramref name="ToLap"/> null: no reading yet).</summary>
    private sealed record Stretch(int FromLap, double FromPct, int? ToLap, double? ToPct, bool Assumed);

    /// <summary>One tyre through the session: when it went on, and its tread between readings.</summary>
    private sealed class TyreTrack(List<Fit> fits, List<Stretch> stretches)
    {
        public static TyreTrack Of(List<TreadReading> read, int tyre)
        {
            bool[] valid = Valid(read, tyre);
            bool[] fitted = Fitted(read, tyre, valid);
            var fits = new List<Fit> { new(0, false) };
            var stretches = new List<Stretch>();
            (int Lap, double Pct, bool Assumed) from = (0, NewPct, true);
            for (int j = 0; j < read.Count; j++)
            {
                if (valid[j])
                {
                    double pct = read[j].TreadPct[tyre]!.Value;
                    stretches.Add(new Stretch(from.Lap, from.Pct, read[j].AfterLap, pct, from.Assumed));
                    if (read[j].AfterLap == 0 && fits.Count == 1)
                    {
                        fits[0] = new Fit(0, pct >= NewPct - RisePct); // the tyres he set off on, read before his first lap
                    }
                    from = (read[j].AfterLap, pct, false);
                }
                if (fitted[j])
                {
                    fits.Add(new Fit(read[j].AfterLap, true));
                    from = (read[j].AfterLap, NewPct, false);
                }
            }
            stretches.Add(new Stretch(from.Lap, from.Pct, null, null, from.Assumed));
            return new TyreTrack(fits, stretches);
        }

        /// <summary>The fit this lap is on: the last that went on before it.</summary>
        public Fit FitFor(int lap) => fits.LastOrDefault(f => f.AfterLap < lap) ?? fits[0];

        public double? TreadAt(int lap) => StretchAt(lap) is { ToLap: { } to, ToPct: { } toPct } s
            ? s.FromPct + ((toPct - s.FromPct) * (lap - s.FromLap) / (to - s.FromLap)) : null;

        public bool AssumedAt(int lap) => StretchAt(lap) is { Assumed: true, ToLap: not null };

        private Stretch? StretchAt(int lap) =>
            stretches.Find(s => s.FromLap < lap && (s.ToLap is not { } to || lap <= to));
    }

    /// <summary>The readings that count for a tyre: read, and not the held value of the one before.</summary>
    private static bool[] Valid(List<TreadReading> read, int tyre)
    {
        bool[] valid = new bool[read.Count];
        (int Lap, double Pct)? last = null;
        for (int j = 0; j < read.Count; j++)
        {
            if (read[j].TreadPct[tyre] is not { } pct)
            {
                continue;
            }
            valid[j] = last is not { } l || read[j].AfterLap <= l.Lap || Math.Abs(pct - l.Pct) > SamePct;
            last = valid[j] ? (read[j].AfterLap, pct) : last;
        }
        return valid;
    }

    /// <summary>The stops a new tyre went on at: all four changed, or a rise between two readings with none changed between them
    /// (then at the last stop between them where any tyre changed, else the stop of the lower reading).</summary>
    private static bool[] Fitted(List<TreadReading> read, int tyre, bool[] valid)
    {
        bool[] fitted = [.. read.Select(r => r.TyresChanged >= Tyres)];
        int last = -1;
        for (int j = 0; j < read.Count; j++)
        {
            if (!valid[j])
            {
                continue;
            }
            if (last >= 0 && read[j].TreadPct[tyre] > read[last].TreadPct[tyre] + RisePct && !fitted[last..j].Any(f => f))
            {
                int at = Enumerable.Range(last, j - last).LastOrDefault(k => read[k].TyresChanged > 0, last);
                fitted[at] = true;
            }
            last = j;
        }
        return fitted;
    }
}
