namespace Soma;

/// <summary>A completed lap. <see cref="LapTimeS"/> comes from Soma's own interpolated
/// crossings (median 0.0000 s off official at 10 Hz), so there is no wait for iRacing
/// to post it; null for a car's first crossing of the session.</summary>
internal sealed record Lap(
    int CarIdx,
    int SessionNumber,
    int LapNumber,
    double? LapTimeS,
    double SessionTime,
    double EstimatedTimestamp)
{
    /// <summary>The player's laps only (Chris, 12-09): no incident during it. Null for other
    /// cars (iRacing hides their counts live) and laps Soma didn't see whole.</summary>
    public bool? Clean { get; init; }

    /// <summary>A green lap for this car: no pit road and no caution at any point (12-09 Pocono:
    /// "Caught P5 by 62.8 seconds" compared a pit lap). Only green laps are compared.</summary>
    public bool Green { get; init; } = true;

    /// <summary>When the car crossed the line, interpolated across the lap-pct wrap:
    /// t_cross = t1 - p1 * (t1 - t0) / (p1 + 1 - p0).</summary>
    public static double EstimateTimestamp(
        double sessionTime, double prevSessionTime, double lapDist, double prevLapDist)
    {
        double tickDuration = sessionTime - prevSessionTime;
        double tickDistance = lapDist + (1 - prevLapDist);
        if (tickDuration < 0 || tickDistance <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sessionTime),
                $"not a forward crossing: dt={tickDuration}, dist={tickDistance}");
        }
        return sessionTime - (tickDuration / tickDistance * lapDist);
    }
}
