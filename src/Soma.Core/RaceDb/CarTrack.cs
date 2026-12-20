using System.Text.Json;

namespace Soma;

/// <summary>One car in one frame, as the race database reads it.</summary>
internal readonly record struct CarTick(
    int LapCompleted, double Pct, int Position, bool OnPitRoad, int Surface, double LastLapS, uint Flags, double EstS = -1);

/// <summary>What's the same for every car in a frame.</summary>
internal readonly record struct TickContext(double T, bool Caution, double TrackLengthM, double PitLimitMps = 0);

/// <summary>Conditions and (his car only) fuel and incidents at a line crossing.</summary>
internal readonly record struct LapExtras(double? FuelL, int? Incidents, double? TrackTempC, double? AirTempC, int Wetness, double? Precipitation);

/// <summary>One car through one session (12-10): its laps from the line crossings, timed by iRacing
/// where it posts a time, and its trips down pit road. Pure: frames in, rows out.</summary>
internal sealed class CarTrack(int subSessionId, int sessionNum, int carIdx)
{
    /// <summary>Rule 3: laps and stops kept per car per session.</summary>
    public const int MaxLaps = 2_000;
    public const int MaxStops = 200;

    /// <summary>Pit road for less than this isn't a visit (12-19: Southern National and Daytona had 0.2 s blips, two frames
    /// on the apron, stored as stops with a 0.0 s loss that pulled the pit-lane median down).</summary>
    public const double MinLaneS = 3;

    /// <summary>iRacing posts CarIdxLastLapTime 1-2 s after the crossing (notes 10-18); wait this long.</summary>
    public const double OfficialWaitS = 8;

    /// <summary>Under this a car on pit road counts as stopped, m/s.</summary>
    public const double StoppedMps = 0.5;

    private readonly List<LapRow> _laps = [];
    private readonly List<StopRow> _stops = [];
    private readonly TimingLines _lines = new();
    private int _maxLap = int.MinValue;
    private (double Pct, double T, int Surface)? _prev;
    private double? _lastCrossT;
    private bool _lapCaution, _lapPit;
    private int _stintStart;
    private LapRow? _pending;
    private double _officialAtCross;
    private OpenStop? _stop;
    private uint _flags;

    private sealed record OpenStop(int Lap, double InAtS, double InPct, bool FromTrack)
    {
        public double StoppedS { get; set; }
        public bool Caution { get; set; }

        /// <summary>The first halt in the box and the last move off, for box in and launch (12-11).</summary>
        public (double T, double Pct)? Halted { get; set; }
        public (double T, double Pct)? MovedOff { get; set; }
        public int Halts { get; set; }
        public bool Still { get; set; }
        public double PitLimitMps { get; set; }

        /// <summary>Metres backed up in all (an overshot box, 12-11 Pocono: 2.9 and 5.4 m, a few tenths a frame).</summary>
        public double ReversedM { get; set; }
    }

    /// <summary>Backing up more than this in one stop is a missed box: box in and launch mean nothing then, m.</summary>
    public const double ReverseM = 1.0;

    public int CarIdx => carIdx;
    public IReadOnlyList<LapRow> Laps => _laps;
    public IReadOnlyList<StopRow> Stops => _stops;

    /// <summary>The stop that closed on this frame, if any.</summary>
    public StopRow? ClosedStop { get; private set; }

    /// <summary>Flags that turned on this frame (bits of CarIdxSessionFlags).</summary>
    public uint NewFlags { get; private set; }

    public void Update(CarTick car, TickContext ctx, LapExtras extras)
    {
        ClosedStop = null;
        NewFlags = car.Flags & ~_flags;
        _flags = car.Flags;
        _lines.Update(car.Pct, ctx.T, ctx.Caution, car.OnPitRoad, car.LapCompleted + 1); // the lap being driven; the out lap is 0
        if (car.Pct < 0)
        {
            _stop = null; // not in the world: a tow or a disconnect, not a stop
            _prev = null;
            return;
        }
        _lapCaution |= ctx.Caution;
        _lapPit |= car.OnPitRoad && _stop is { } visit && ctx.T - visit.InAtS >= MinLaneS; // a blip isn't a pit lap
        PostOfficial(car, ctx.T);
        Cross(car, ctx, extras);
        TrackStop(car, ctx);
        _prev = (car.Pct, ctx.T, car.Surface);
    }

    /// <summary>A lap counts when the completed count passes the highest seen (tows and flicker to -1
    /// and back don't; the first value seen sets the count without a lap).</summary>
    private void Cross(CarTick car, TickContext ctx, LapExtras extras)
    {
        if (car.LapCompleted <= _maxLap)
        {
            return;
        }
        bool first = _maxLap == int.MinValue;
        _maxLap = car.LapCompleted;
        double crossT = CrossTime(car.Pct, ctx.T);
        if (first || car.LapCompleted < 1)
        {
            // Joining (first seen, e.g. in the pits): no crossing yet, so the next lap isn't timed from
            // here. The start (-1 to 0 at the green) is a real crossing: lap 1 is timed from it.
            _lastCrossT = first ? null : crossT;
            ResetLap(ctx.Caution, car.OnPitRoad);
            return;
        }
        FlushPending();
        double? fromCrossings = _lastCrossT is { } last && crossT > last ? crossT - last : null;
        _pending = new LapRow(subSessionId, sessionNum, carIdx, car.LapCompleted, crossT, fromCrossings, Official: false,
            car.Position, _lapCaution, _lapPit, car.LapCompleted - _stintStart)
        {
            FuelL = extras.FuelL, Incidents = extras.Incidents, TrackTempC = extras.TrackTempC,
            AirTempC = extras.AirTempC, Wetness = extras.Wetness, Precipitation = extras.Precipitation,
        };
        _officialAtCross = car.LastLapS;
        _lastCrossT = crossT;
        ResetLap(ctx.Caution, car.OnPitRoad);
    }

    private void ResetLap(bool caution, bool onPitRoad)
    {
        _lapCaution = caution;
        _lapPit = onPitRoad;
    }

    /// <summary>Interpolated across the wrap (his formula, notes 10-16); the frame time otherwise.</summary>
    private double CrossTime(double pct, double t) =>
        _prev is { } p && p.Pct > 0.5 && pct < 0.5 && t > p.T
            ? t - (pct * (t - p.T) / (pct + 1 - p.Pct))
            : t;

    private void PostOfficial(CarTick car, double t)
    {
        if (_pending is not { } lap)
        {
            return;
        }
        if (car.LastLapS > 0 && car.LastLapS != _officialAtCross)
        {
            _pending = lap with { LapTimeS = car.LastLapS, Official = true };
            FlushPending();
        }
        else if (t - lap.CrossedAtS > OfficialWaitS)
        {
            FlushPending();
        }
    }

    private void FlushPending()
    {
        if (_pending is { } lap && _laps.Count < MaxLaps)
        {
            _laps.Add(lap);
        }
        _pending = null;
    }

    private void TrackStop(CarTick car, TickContext ctx)
    {
        if (car.OnPitRoad && _stop is null)
        {
            bool driven = _prev is { Surface: (int)TrackSurface.OnTrack or (int)TrackSurface.ApproachingPits };
            _stop = new OpenStop(Math.Max(car.LapCompleted, 0) + 1, ctx.T, car.Pct, driven) { Caution = ctx.Caution, PitLimitMps = ctx.PitLimitMps };
            return;
        }
        if (_stop is not { } open)
        {
            return;
        }
        if (car.OnPitRoad)
        {
            open.Caution |= ctx.Caution;
            if (_prev is { } p && ctx.T > p.T)
            {
                bool still = Moved(p.Pct, car.Pct) * ctx.TrackLengthM / (ctx.T - p.T) < StoppedMps;
                open.StoppedS += still ? ctx.T - p.T : 0;
                NoteHalt(open, still, (ctx.T, car.Pct), p.Pct, ctx.TrackLengthM);
            }
            return;
        }
        _stop = null;
        if (ctx.T - open.InAtS < MinLaneS)
        {
            return; // a blip onto pit road (an apron, a line crossed), not a stop: no stop, no new stint
        }
        _stintStart = Math.Max(car.LapCompleted, 0);
        ClosedStop = new StopRow(subSessionId, sessionNum, carIdx, open.Lap, open.InAtS, ctx.T, open.StoppedS,
            open.Caution, open.FromTrack, open.InPct, car.Pct)
        {
            BoxInS = BoxIn(open, ctx),
            LaunchS = Launch(open, ctx, car.Pct),
            // iRacing's estimated-time clock at the exit (12-14), as live learning reads it; not across the line.
            OutEstS = car.EstS > 0 && car.Pct is > 0.01 and < 0.99 ? car.EstS : null,
        };
        if (_stops.Count < MaxStops)
        {
            _stops.Add(ClosedStop);
        }
    }

    private static void NoteHalt(OpenStop open, bool still, (double T, double Pct) now, double prevPct, double trackLengthM)
    {
        double back = ((prevPct - now.Pct) % 1 + 1) % 1;
        open.ReversedM += back < 0.5 ? back * trackLengthM : 0;
        if (still && !open.Still)
        {
            open.Halts++;
            open.Halted ??= now;
        }
        else if (!still && open.Still)
        {
            open.MovedOff = now;
        }
        open.Still = still;
    }

    /// <summary>Box in (12-11): pit entry to the halt, less that distance at the limit. One clean halt only.</summary>
    private static double? BoxIn(OpenStop open, TickContext ctx) =>
        Clean(open, ctx) && open.Halted is { } h ? h.T - open.InAtS - (Ahead(open.InPct, h.Pct) * ctx.TrackLengthM / open.PitLimitMps) : null;

    /// <summary>Launch (12-11): moving off to pit exit, less that distance at the limit. One clean halt only.</summary>
    private static double? Launch(OpenStop open, TickContext ctx, double exitPct) =>
        Clean(open, ctx) && open.MovedOff is { } m ? ctx.T - m.T - (Ahead(m.Pct, exitPct) * ctx.TrackLengthM / open.PitLimitMps) : null;

    private static bool Clean(OpenStop open, TickContext ctx) =>
        open.FromTrack && open.Halts == 1 && open.ReversedM <= ReverseM && open.PitLimitMps > 0 && ctx.TrackLengthM > 0;

    private static double Ahead(double from, double to) => ((to - from) % 1 + 1) % 1;

    /// <summary>Forward distance as a fraction of a lap; a step back (a reset) counts as none.</summary>
    private static double Moved(double from, double to)
    {
        double step = ((to - from) % 1 + 1) % 1;
        return step < 0.5 ? step : 0;
    }

    /// <summary>His car's stop with what only his car reports (fuel, tyres, repairs, wear).</summary>
    public void ReplaceLastStop(StopRow stop)
    {
        ArgumentNullException.ThrowIfNull(stop);
        if (_stops.Count == 0 || _stops[^1].InAtS != stop.InAtS)
        {
            throw new InvalidOperationException($"car {carIdx}: no stop at {stop.InAtS} to replace");
        }
        _stops[^1] = stop;
    }

    /// <summary>End of the session: the last lap kept, and each green stop's loss over the pit stretch (12-19, his: from
    /// the last braking point before pit road to the first after it) against this car's median green pass through it off
    /// pit road. Under caution a stop costs places, not lap time, so its loss is left null; so is a stop without a stretch,
    /// a pass through it, or a green pass to compare.</summary>
    public void Finish(PitStretch? stretch)
    {
        FlushPending();
        if (stretch is null || _stops.Count == 0)
        {
            return;
        }
        var passes = _lines.Passes(TimingLines.LineAt(stretch.FromPct), TimingLines.LineAt(stretch.ToPct));
        double? usual = Median([.. passes.Where(p => !p.Caution && !p.Pit).Select(p => p.ToT - p.FromT)]);
        for (int i = 0; i < _stops.Count; i++)
        {
            StopRow stop = _stops[i];
            var through = passes.FirstOrDefault(p => p.FromT <= stop.InAtS && p.ToT >= stop.OutAtS);
            bool timed = usual is not null && stop.FromTrack && !stop.Caution && through.ToT > 0;
            _stops[i] = stop with { LossS = timed ? through.ToT - through.FromT - usual : null };
        }
    }

    /// <summary>This car's time through each section (12-19), every pass from a section's start to the next's, listed
    /// with the lap it starts in; the last section runs across the line to the first.</summary>
    public List<LapSectionRow> SectionTimes(IReadOnlyList<double> cuts)
    {
        ArgumentNullException.ThrowIfNull(cuts);
        var rows = new List<LapSectionRow>();
        for (int k = 0; k < cuts.Count && cuts.Count >= 2 && k < SectionFinder.MaxSections; k++)
        {
            int from = TimingLines.LineAt(cuts[k]), to = TimingLines.LineAt(cuts[(k + 1) % cuts.Count]);
            foreach (var p in _lines.LapPasses(from, to).Take(MaxLaps))
            {
                rows.Add(new LapSectionRow(subSessionId, sessionNum, carIdx, p.FromLap, k, p.ToT - p.FromT, Clean: !p.Pit && !p.Caution));
            }
        }
        return rows;
    }

    private static double? Median(double[] values)
    {
        Array.Sort(values);
        return values.Length == 0 ? null
            : values.Length % 2 == 1 ? values[values.Length / 2]
            : (values[(values.Length / 2) - 1] + values[values.Length / 2]) / 2;
    }

    public double? MedianGreenLapS()
    {
        double[] green = [.. _laps.Where(l => l is { Caution: false, PitRoad: false, Lap: > 1, LapTimeS: > 0 })
            .Select(l => l.LapTimeS!.Value).Order()];
        return green.Length == 0 ? null
            : green.Length % 2 == 1 ? green[green.Length / 2]
            : (green[(green.Length / 2) - 1] + green[green.Length / 2]) / 2;
    }

    /// <summary>The car's values from a frame's per-car arrays; null when the frame lacks them.</summary>
    public static CarTick? Read(JsonElement root, int idx)
    {
        if (RawJson.IntAt(root, IrsdkVars.CarIdxLapCompleted, idx) is not { } laps || RawJson.DoubleAt(root, IrsdkVars.CarIdxLapDistPct, idx) is not { } pct)
        {
            return null;
        }
        return new CarTick(laps, pct, RawJson.IntAt(root, IrsdkVars.CarIdxPosition, idx) ?? 0,
            RawJson.BoolAt(root, IrsdkVars.CarIdxOnPitRoad, idx), RawJson.IntAt(root, IrsdkVars.CarIdxTrackSurface, idx) ?? -1,
            RawJson.DoubleAt(root, "CarIdxLastLapTime", idx) ?? -1, unchecked((uint)(RawJson.LongAt(root, "CarIdxSessionFlags", idx) ?? 0)),
            RawJson.DoubleAt(root, IrsdkVars.CarIdxEstTime, idx) ?? -1);
    }
}
