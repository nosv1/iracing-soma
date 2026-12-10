namespace Soma;

internal enum SpotterCall
{
    CarLeft,
    CarRight,
    ThreeWide,
    TwoLeft,
    TwoRight,
    ClearLeft,
    ClearRight,
    Clear,
    StillThere,
    CarAlongside,
}

/// <summary>Turns iRacing's CarLeftRight into spoken calls. Chris's design (12-08): DRE-style
/// calls, a clear after every called overlap, "still there" while it lasts.</summary>
internal sealed class Spotter
{
    /// <summary>Clear must hold this long before "clear" (recordings: clears under 0.5 s
    /// happen, e.g. 2 of 22 overlaps on 10-19). A car back within it gets no new call.</summary>
    public const double DefaultClearHoldS = 0.3;

    /// <summary>Fewer cars alongside (not clear) must hold this long before it's called (Chris,
    /// 12-08 oval: a second car flickering at the edge of a three-wide). More cars: at once.</summary>
    public const double DefaultCountDropHoldS = 0.3;

    /// <summary>"Still there" repeats this often during one overlap.</summary>
    public const double DefaultStillThereIntervalS = 4.0;

    /// <summary>Set from the settings page while running.</summary>
    public double ClearHoldS { get; set; } = DefaultClearHoldS;

    /// <summary>Set from the settings page while running; 0 calls every change.</summary>
    public double CountDropHoldS { get; set; } = DefaultCountDropHoldS;

    /// <summary>0 or less: never say "still there".</summary>
    public double StillThereIntervalS { get; set; } = DefaultStillThereIntervalS;

    // Frame times are 1/60 s steps in floats; don't miss a boundary by a rounding error.
    private const double TimeEpsilon = 1e-6;

    private CarLeftRight _called = CarLeftRight.Clear;
    private double _lastCallTime;
    private double? _clearSince;
    private (CarLeftRight State, double Since)? _drop;
    private double _lastTime = double.NegativeInfinity;

    public static string Phrase(SpotterCall call) => call switch
    {
        SpotterCall.CarLeft => "Car left",
        SpotterCall.CarRight => "Car right",
        SpotterCall.ThreeWide => "Three wide",
        SpotterCall.TwoLeft => "Two left",
        SpotterCall.TwoRight => "Two right",
        SpotterCall.ClearLeft => "Clear left",
        SpotterCall.ClearRight => "Clear right",
        SpotterCall.Clear => "Clear",
        SpotterCall.StillThere => "Still there",
        SpotterCall.CarAlongside => "Car alongside",
        _ => throw new ArgumentOutOfRangeException(nameof(call), call, "unknown spotter call"),
    };

    /// <summary>One frame of CarLeftRight at session time <paramref name="time"/>; the call
    /// to say now, if any. Off track (garage, waiting on the grid server) is silent:
    /// iRacing reported "car right" in the garage on 10-19.</summary>
    /// <param name="carLevel">A car level with him by lap distance (Proximity): when iRacing says
    /// clear, it's "car alongside" with no side (12-08, iRacing's start window).</param>
    public SpotterCall? Update(CarLeftRight now, double time, bool onTrack = true, bool carLevel = false)
    {
        if (now == CarLeftRight.Clear && carLevel)
        {
            now = CarLeftRight.CarAlongside;
        }
        if (time < _lastTime)
        {
            Reset(); // session time restarts every session
        }
        _lastTime = time;

        // Off = not driving (garage, pit stall, spectating); unknown values count as Off.
        if (!onTrack || now == CarLeftRight.Off || !Enum.IsDefined(now))
        {
            Reset();
            return null;
        }
        if (now == CarLeftRight.Clear)
        {
            _drop = null; // clear has its own hold
            return OnClear(time);
        }

        _clearSince = null;
        if (now == _called)
        {
            _drop = null; // the car that dropped back is alongside again: nothing to say
            if (StillThereIntervalS <= 0 || time - _lastCallTime < StillThereIntervalS - TimeEpsilon)
            {
                return null;
            }
            _lastCallTime = time;
            return SpotterCall.StillThere;
        }

        if (CarsAlongside(now) < CarsAlongside(_called) && !DropHeld(now, time))
        {
            return null;
        }
        _drop = null;
        SpotterCall call = CallFor(_called, now);
        _called = now;
        _lastCallTime = time;
        return call;
    }

    private SpotterCall? OnClear(double time)
    {
        if (_called == CarLeftRight.Clear)
        {
            return null;
        }
        _clearSince ??= time;
        if (time - _clearSince.Value < ClearHoldS - TimeEpsilon)
        {
            return null;
        }
        _called = CarLeftRight.Clear;
        _clearSince = null;
        return SpotterCall.Clear;
    }

    private static SpotterCall CallFor(CarLeftRight before, CarLeftRight now) => now switch
    {
        CarLeftRight.CarLeftRight => SpotterCall.ThreeWide,
        CarLeftRight.TwoCarsLeft => SpotterCall.TwoLeft,
        CarLeftRight.TwoCarsRight => SpotterCall.TwoRight,
        CarLeftRight.CarAlongside => SpotterCall.CarAlongside,
        CarLeftRight.CarLeft => before == CarLeftRight.CarLeftRight ? SpotterCall.ClearRight : SpotterCall.CarLeft,
        CarLeftRight.CarRight => before == CarLeftRight.CarLeftRight ? SpotterCall.ClearLeft : SpotterCall.CarRight,
        _ => throw new ArgumentOutOfRangeException(nameof(now), now, "not an overlap"),
    };

    /// <summary>A drop to <paramref name="now"/> counts once it has lasted the hold.</summary>
    private bool DropHeld(CarLeftRight now, double time)
    {
        if (_drop is not { } drop || drop.State != now)
        {
            _drop = (now, time);
        }
        return time - _drop.Value.Since >= CountDropHoldS - TimeEpsilon;
    }

    private static int CarsAlongside(CarLeftRight state) => state switch
    {
        CarLeftRight.CarLeft or CarLeftRight.CarRight or CarLeftRight.CarAlongside => 1,
        CarLeftRight.CarLeftRight or CarLeftRight.TwoCarsLeft or CarLeftRight.TwoCarsRight => 2,
        _ => 0,
    };

    private void Reset()
    {
        _called = CarLeftRight.Clear;
        _clearSince = null;
        _drop = null;
        _lastCallTime = 0;
    }
}
