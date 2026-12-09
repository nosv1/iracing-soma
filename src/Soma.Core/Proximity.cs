namespace Soma;

/// <summary>
/// A car level with the player, from lap distance alone (Chris, 12-08): iRacing's CarLeftRight
/// says clear for ~12 s after a road-course green while cars are alongside. Level = on track, off
/// pit road, centre within <see cref="LevelWithinM"/> of his along the track (under half a car
/// length: beside him, never nose to tail; 4 m caught MX-5s in line, 12-08). Lapped cars count: they are physically there. No side: iRacing gives no
/// lateral position for other cars.
/// </summary>
internal static class Proximity
{
    public const double LevelWithinM = 2.0;

    public static bool CarLevel(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        int me = frame.PlayerCarIdx;
        double length = frame.Info.Weekend.TrackLengthM;
        if (length <= 0 || me < 0 || me >= frame.CarIdxLapDistPct.Count || OnPitRoad(frame, me)
            || frame.CarIdxLapDistPct[me] < 0)
        {
            return false;
        }
        double mine = frame.CarIdxLapDistPct[me];
        for (int i = 0; i < frame.CarIdxLapDistPct.Count && i < frame.CarIdxTrackSurface.Count; i++)
        {
            if (i == me || frame.CarIdxLapDistPct[i] < 0 || OnPitRoad(frame, i)
                || (TrackSurface)frame.CarIdxTrackSurface[i] != TrackSurface.OnTrack)
            {
                continue;
            }
            double apart = Math.Abs(frame.CarIdxLapDistPct[i] - mine);
            if (Math.Min(apart, 1 - apart) * length <= LevelWithinM)
            {
                return true;
            }
        }
        return false;
    }

    private static bool OnPitRoad(Frame frame, int idx) => idx < frame.CarIdxOnPitRoad.Count && frame.CarIdxOnPitRoad[idx];
}
