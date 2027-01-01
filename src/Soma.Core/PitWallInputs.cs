namespace Soma;

/// <summary>His inputs on the pit wall (12-30, his: "lets get some gas/brake/wheel inputs on the pit wall screen too ... and gear
/// indicator i suppose as well"): a sample each tenth of a second of session time, the recording's own rate, from the first frame
/// given; a gap in the recording repeats the frame after it, as <see cref="PitWallSpan"/>'s seconds do. Each column as the page
/// reads it: throttle and brake 0 to 100, the wheel in whole degrees (+ = left), the gear, km/h, the ABS working (1) or not (0).
/// Null where the recording lacks the var (throttle, brake and speed read 0 there, as <see cref="Frame"/> has them). Rule 3:
/// <see cref="MaxSamples"/>.</summary>
internal sealed class PitWallInputs
{
    public const double StepS = 0.1;

    /// <summary>Rule 3: as many tenths as the span has seconds.</summary>
    public const int MaxSamples = PitWallSpan.MaxFrames * 10;

    /// <summary>Session times read off a recording carry float dust (1747.20000000321): this much is the same tenth.</summary>
    private const double Dust = 1e-6;

    private readonly List<int?> _throttle = [], _brake = [], _steerDeg = [], _gear = [], _kph = [], _abs = [];
    private long _t0Tenths = -1;

    /// <summary>The first sample's session time; null before one.</summary>
    public double? T0S => _t0Tenths < 0 ? null : _t0Tenths / 10.0;

    /// <summary>The wheel's lock (the most it turns either way), whole degrees; null when no frame said it.</summary>
    public int? LockDeg { get; private set; }

    public int Count => _throttle.Count;
    public IReadOnlyList<int?> Throttle => _throttle;
    public IReadOnlyList<int?> Brake => _brake;
    public IReadOnlyList<int?> SteerDeg => _steerDeg;
    public IReadOnlyList<int?> Gear => _gear;
    public IReadOnlyList<int?> Kph => _kph;
    public IReadOnlyList<int?> Abs => _abs;

    /// <summary>The frame fills every tenth up to its time that has none yet.</summary>
    public void Add(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        double t = frame.SessionTime;
        if (!double.IsFinite(t) || t < 0)
        {
            return;
        }
        if (_t0Tenths < 0)
        {
            _t0Tenths = (long)Math.Ceiling((t * 10) - Dust);
        }
        if (double.IsFinite(frame.SteeringMaxRad) && frame.SteeringMaxRad > 0)
        {
            LockDeg = Degrees(frame.SteeringMaxRad);
        }
        for (int i = 0; i < MaxSamples && Count < MaxSamples && ((_t0Tenths + Count) / 10.0) <= t + Dust; i++)
        {
            Sample(frame);
        }
    }

    private void Sample(Frame frame)
    {
        _throttle.Add(Percent(frame.Throttle));
        _brake.Add(Percent(frame.Brake));
        _steerDeg.Add(double.IsFinite(frame.SteeringRad) ? Degrees(frame.SteeringRad) : null);
        _gear.Add(frame.Gear);
        _kph.Add(double.IsFinite(frame.SpeedMs) ? (int)Math.Round(Math.Max(0, frame.SpeedMs) * 3.6) : null);
        _abs.Add(frame.AbsActive is { } on ? (on ? 1 : 0) : null);
    }

    /// <summary>0 to 1 as 0 to 100; null when it isn't a number.</summary>
    internal static int? Percent(double share) => double.IsFinite(share) ? (int)Math.Round(Math.Clamp(share, 0, 1) * 100) : null;

    /// <summary>Whole degrees, within ten turns either way (no wheel turns more; a bad value can't overflow).</summary>
    private static int Degrees(double radians) => (int)Math.Round(Math.Clamp(radians * 180 / Math.PI, -3600, 3600));
}
