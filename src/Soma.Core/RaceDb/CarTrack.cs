using System.Text.Json;

namespace Soma;

/// <summary>One car in one frame, as the race database reads it.</summary>
internal readonly record struct CarTick(
    int LapCompleted, double Pct, int Position, bool OnPitRoad, int Surface, double LastLapS, uint Flags);

/// <summary>What's the same for every car in a frame.</summary>
internal readonly record struct TickContext(double T, bool Caution, double TrackLengthM);

/// <summary>Conditions and (his car only) fuel and incidents at a line crossing.</summary>
internal readonly record struct LapExtras(double? FuelL, int? Incidents, double? TrackTempC, double? AirTempC, int Wetness, double? Precipitation);

/// <summary>One car through one session (12-10): its laps from the line crossings, timed by iRacing
/// where it posts a time, and its trips down pit road. Pure: frames in, rows out.</summary>
internal sealed class CarTrack(int subSessionId, int sessionNum, int carIdx)
{
    /// <summary>Rule 3: laps and stops kept per car per session.</summary>
    public const int MaxLaps = 2_000;
    public const int MaxStops = 200;

    /// <summary>iRacing posts CarIdxLastLapTime 1-2 s after the crossing (notes 10-18); wait this long.</summary>
    public const double OfficialWaitS = 8;

    /// <summary>Under this a car on pit road counts as stopped, m/s.</summary>
    public const double StoppedMps = 0.5;

    private readonly List<LapRow> _laps = [];
    private readonly List<StopRow> _stops = [];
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
    }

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
        if (car.Pct < 0)
        {
            _stop = null; // not in the world: a tow or a disconnect, not a stop
            _prev = null;
            return;
        }
        _lapCaution |= ctx.Caution;
        _lapPit |= car.OnPitRoad;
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
            _stop = new OpenStop(Math.Max(car.LapCompleted, 0) + 1, ctx.T, car.Pct, driven) { Caution = ctx.Caution };
            return;
        }
        if (_stop is not { } open)
        {
            return;
        }
        if (car.OnPitRoad)
        {
            open.Caution |= ctx.Caution;
            if (_prev is { } p && ctx.T > p.T && Moved(p.Pct, car.Pct) * ctx.TrackLengthM / (ctx.T - p.T) < StoppedMps)
            {
                open.StoppedS += ctx.T - p.T;
            }
            return;
        }
        _stop = null;
        _stintStart = Math.Max(car.LapCompleted, 0);
        ClosedStop = new StopRow(subSessionId, sessionNum, carIdx, open.Lap, open.InAtS, ctx.T, open.StoppedS,
            open.Caution, open.FromTrack, open.InPct, car.Pct);
        if (_stops.Count < MaxStops)
        {
            _stops.Add(ClosedStop);
        }
    }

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

    /// <summary>End of the session: the last lap kept, and each green stop's loss against the median green
    /// lap. Under caution a stop costs places, not lap time, so its loss is left null.</summary>
    public void Finish()
    {
        FlushPending();
        if (MedianGreenLapS() is not { } median)
        {
            return;
        }
        for (int i = 0; i < _stops.Count; i++)
        {
            _stops[i] = _stops[i] with { LossS = _stops[i].Caution ? null : Loss(_stops[i], median) };
        }
    }

    public double? MedianGreenLapS()
    {
        double[] green = [.. _laps.Where(l => l is { Caution: false, PitRoad: false, Lap: > 1, LapTimeS: > 0 })
            .Select(l => l.LapTimeS!.Value).Order()];
        return green.Length == 0 ? null
            : green.Length % 2 == 1 ? green[green.Length / 2]
            : (green[(green.Length / 2) - 1] + green[green.Length / 2]) / 2;
    }

    /// <summary>The laps the stop overlapped, timed, less that many median green laps. Null when a lap
    /// is missing or untimed, or the stop wasn't driven in.</summary>
    private double? Loss(StopRow stop, double medianS)
    {
        if (!stop.FromTrack)
        {
            return null;
        }
        LapRow[] touched = [.. _laps.Where(l => l.LapTimeS is > 0 && l.CrossedAtS - l.LapTimeS!.Value < stop.OutAtS && l.CrossedAtS > stop.InAtS)];
        bool covered = touched.Length > 0 && touched.Min(l => l.CrossedAtS - l.LapTimeS!.Value) <= stop.InAtS
            && touched.Max(l => l.CrossedAtS) >= stop.OutAtS
            && touched.Max(l => l.Lap) - touched.Min(l => l.Lap) + 1 == touched.Length;
        return covered ? touched.Sum(l => l.LapTimeS!.Value) - (touched.Length * medianS) : null;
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
            RawJson.DoubleAt(root, "CarIdxLastLapTime", idx) ?? -1, unchecked((uint)(RawJson.LongAt(root, "CarIdxSessionFlags", idx) ?? 0)));
    }
}
