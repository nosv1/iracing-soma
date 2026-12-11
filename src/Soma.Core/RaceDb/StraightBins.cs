namespace Soma;

/// <summary>One frame of his car, as the straights need it. <see cref="LapPct"/> is -1 off the track.</summary>
internal readonly record struct PlayerTick(
    double LapPct, double YawRateRadS, double Brake, double Throttle, double SpeedMs, bool OnPitRoad, bool Caution, int Incidents);

/// <summary>One stretch of the lap (1/<see cref="StraightBins.Bins"/>) in one session: his clean laps
/// through it, and how many of them were calm there at each flat-out yaw limit
/// (<see cref="StraightBins.FlatLimitsDegS"/>, in order).</summary>
internal sealed record TrackBinRow(int SubSessionId, int SessionNum, int Bin, int Laps, IReadOnlyList<int> Calm);

/// <summary>
/// Where on the lap he is calm enough for a radio call (Chris, 12-10: straights as call windows; a call
/// must finish inside one, nothing said going up Eau Rouge). Calm = off the brake, and either turning
/// under <see cref="StrictDegS"/> or flat out and turning under the flat limit (his rule A, 14 °/s: Spa's
/// sector 3 sweepers open, the tight bend, Blanchimont and Eau Rouge stay closed; at Daytona the whole
/// lap is open, and the racing rule holds calls in a pack). Yaw rate, not the wheel: at Daytona his wheel sits ~5.6° on the straights, and a
/// wheel limit broke the back straight into 15 pieces. Counted per stretch of the lap over his clean laps
/// (no pit road, caution, incident, or crawling); <see cref="StraightWindows"/> turns the counts into
/// windows. Several flat limits are counted, so the limit is a setting without reading every recording again.
/// </summary>
internal sealed class StraightBins
{
    /// <summary>Stretches per lap; the same as the track maps' points per lap, so they line up.</summary>
    public const int Bins = 400;

    /// <summary>The flat-out yaw limits counted (°/s); the setting picks one. His pick: 14.</summary>
    public static readonly IReadOnlyList<double> FlatLimitsDegS = [10, 12, 13, 14, 15, 17];

    /// <summary>Turning slower than this (°/s) is calm at any throttle.</summary>
    public const double StrictDegS = 2;

    /// <summary>Throttle at or above this is flat out.</summary>
    public const double FlatThrottle = 0.95;

    /// <summary>Brake pedal above this is braking.</summary>
    public const double BrakeOn = 0.05;

    /// <summary>Slower than this (m/s) is a spin, a tow, or the grid: not a lap to learn from.</summary>
    public const double MinSpeedMs = 10;

    /// <summary>The lap going backwards by more than this share is a spin: not clean.</summary>
    private const double Backwards = 0.01;

    private readonly int[] _laps = new int[Bins];
    private readonly int[][] _calm = [new int[Bins], new int[Bins], new int[Bins], new int[Bins], new int[Bins], new int[Bins]];

    /// <summary>This lap, per stretch: the flat-out limit it needs (°/s; 0 when turning under the strict
    /// limit, +inf when braking or lifting in a turn), NaN when not seen.</summary>
    private readonly double[] _worst = new double[Bins];

    private double _lastPct = -1;
    private bool _started;
    private bool _clean;
    private int _incidents = -1;

    public StraightBins() => Array.Fill(_worst, double.NaN);

    /// <summary>Clean laps counted so far.</summary>
    public int CleanLaps { get; private set; }

    public void Add(PlayerTick t)
    {
        if (t.LapPct is < 0 or > 1 || double.IsNaN(t.YawRateRadS))
        {
            _clean = false;
            return;
        }
        if (_lastPct >= 0 && _lastPct - t.LapPct > 0.5)
        {
            CrossLine();
        }
        else if (_lastPct >= 0 && _lastPct - t.LapPct > Backwards)
        {
            _clean = false;
        }
        if (t.OnPitRoad || t.Caution || t.SpeedMs < MinSpeedMs || (_incidents >= 0 && t.Incidents != _incidents))
        {
            _clean = false;
        }
        int bin = Math.Min((int)(t.LapPct * Bins), Bins - 1);
        double turning = Needs(t);
        _worst[bin] = double.IsNaN(_worst[bin]) ? turning : Math.Max(_worst[bin], turning);
        _lastPct = t.LapPct;
        _incidents = t.Incidents;
    }

    /// <summary>Clean laps and calm laps per stretch at the flat limit numbered <paramref name="limit"/> (an index
    /// into <see cref="FlatLimitsDegS"/>), copies.</summary>
    public (int[] Laps, int[] Calm) Counts(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(limit, FlatLimitsDegS.Count);
        return ([.. _laps], [.. _calm[limit]]);
    }

    /// <summary>The counts so far, one row per stretch seen on a clean lap.</summary>
    public List<TrackBinRow> Rows(int subSessionId, int sessionNum)
    {
        var rows = new List<TrackBinRow>(Bins);
        for (int b = 0; b < Bins; b++)
        {
            if (_laps[b] > 0)
            {
                rows.Add(new TrackBinRow(subSessionId, sessionNum, b, _laps[b], [.. _calm.Select(c => c[b])]));
            }
        }
        return rows;
    }

    /// <summary>The lap just ended counts if it started at the line and stayed clean.</summary>
    private void CrossLine()
    {
        if (_started && _clean)
        {
            CleanLaps++;
            for (int b = 0; b < Bins; b++)
            {
                CountBin(b);
            }
        }
        Array.Fill(_worst, double.NaN);
        _started = true;
        _clean = true;
    }

    private void CountBin(int b)
    {
        if (double.IsNaN(_worst[b]))
        {
            return;
        }
        _laps[b]++;
        for (int k = 0; k < FlatLimitsDegS.Count; k++)
        {
            if (_worst[b] < FlatLimitsDegS[k])
            {
                _calm[k][b]++;
            }
        }
    }

    /// <summary>The flat-out limit this frame needs to count as calm: 0 when turning under the strict limit,
    /// the yaw rate when flat out, +inf when braking or turning off the throttle.</summary>
    private static double Needs(PlayerTick t)
    {
        double yawDegS = Math.Abs(t.YawRateRadS) * 180 / Math.PI;
        if (t.Brake > BrakeOn)
        {
            return double.PositiveInfinity;
        }
        if (yawDegS < StrictDegS)
        {
            return 0;
        }
        return t.Throttle >= FlatThrottle ? yawDegS : double.PositiveInfinity;
    }
}
