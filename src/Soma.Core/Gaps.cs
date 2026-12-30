namespace Soma;

/// <summary>Live time gaps (12-09: a caught call said "10.1" where the relative showed less; the gap
/// had been measured at the line, said at spot 1 halfway round). iRacing's CarIdxEstTime, what the
/// relative uses: the time from the line to each car's spot on a reference lap. Falls back to the
/// distance apart at his lap pace when a recording lacks it.</summary>
internal static class Gaps
{
    /// <summary>iRacing's estimated lap time went back while the car went forward: a step in its table, not the car's speed
    /// (12-20, the Glen: 0.02 s back at 102 kph read as slow, "Wait"). A car rolling backwards has both going back.</summary>
    public static bool EstimateSlipped(double lastEstS, double estS, double lastDist, double dist) => estS < lastEstS && dist > lastDist;

    /// <summary>Seconds <paramref name="ahead"/> leads <paramref name="behind"/> in the race (laps
    /// included); null when unknown.</summary>
    public static double? LiveS(Session session, Car ahead, Car behind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ahead);
        ArgumentNullException.ThrowIfNull(behind);
        double laps = ahead.RaceDistance - behind.RaceDistance;
        double estLap = session.Info?.EstLapTimeS ?? 0;
        if (ahead.EstTimeS is { } a && behind.EstTimeS is { } b && estLap > 0)
        {
            // Which side of the line goes by track position: side by side, the two estimates can
            // disagree by a hair, which once read as a whole lap (12-09, "133.6 seconds" at Spa).
            double onTrack = ahead.LapDist >= behind.LapDist ? Math.Max(0, a - b) : a + estLap - b;
            double frac = (((ahead.LapDist - behind.LapDist) % 1) + 1) % 1;
            // Lap 1 mixes cars on lap -1 and 0 around the line: no whole laps between anyone then.
            double whole = ahead.EventLapsCompleted < 0 || behind.EventLapsCompleted < 0 ? 0 : Math.Round(laps - frac);
            return Math.Max(0, onTrack) + (whole * estLap);
        }
        return Pace(session) is { } pace ? laps * pace : null;
    }

    /// <summary>Seconds <paramref name="car"/> is ahead of <paramref name="me"/> on the road, as iRacing's relative: the nearer way
    /// round, within half a lap (+ ahead, - behind), on iRacing's estimated clock, else by lap distance at his pace (the pit wall,
    /// 12-30). Null when unknown.</summary>
    public static double? RoadS(Session session, Car car, Car me)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(car);
        ArgumentNullException.ThrowIfNull(me);
        if (car.LapDist < 0 || me.LapDist < 0)
        {
            return null;
        }
        double estLap = session.Info?.EstLapTimeS ?? 0;
        if (car.EstTimeS is { } theirs && me.EstTimeS is { } mine && estLap > 0)
        {
            double ahead = (((theirs - mine) % estLap) + estLap) % estLap;
            return ahead > estLap / 2 ? ahead - estLap : ahead;
        }
        double share = (((car.LapDist - me.LapDist) % 1) + 1) % 1;
        return Pace(session) is { } pace ? (share > 0.5 ? share - 1 : share) * pace : null;
    }

    /// <summary>A car's place on iRacing's estimated clock as a share of its lap, corners and all. The clock runs to the
    /// car's own class's lap (the Glen, 12-15: a prototype's went from 87.9 s to 0 at the line, his car's from over 100), so
    /// seconds of two classes don't compare; shares do. Null without the clock or a lap.</summary>
    public static double? ClockShare(Session session, Car car)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(car);
        double lapS = session.ClassLapS(car) ?? session.Info?.EstLapTimeS ?? 0;
        return car.EstTimeS is { } est && lapS > 0 ? est / lapS : null;
    }

    /// <summary>His last lap, else his best: the fallback pace.</summary>
    public static double? Pace(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PlayerCar is not { } me)
        {
            return null;
        }
        double? last = me.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            ? laps[laps.Keys.Max()].LapTimeS
            : null;
        double? pace = last ?? me.BestLap(session.SessionNum)?.LapTimeS;
        return pace is > 0 ? pace : null;
    }
}
