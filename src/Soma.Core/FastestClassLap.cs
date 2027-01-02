namespace Soma;

/// <summary>The fastest class's race lap from qualifying (his, 01-01: "i dont ever need to input it unless soma doesn't know
/// it"): the overall pole, <see cref="RacePercent"/> slower. Pole sets the class; the percent is how much slower that class's
/// top three ran in the race than its pole, measured 01-01 in his four multiclass races with a qualifying session (the Glen
/// twice 1.7 and 1.9 %, Ricard 2.3 %, Motegi 2.1 %; his pick, 2 %).</summary>
/// <param name="PoleS">The fastest qualifying lap in the field.</param>
/// <param name="RacePercent">How much slower a race lap is, in percent.</param>
internal sealed record FastestClassLap(double PoleS, double RacePercent)
{
    public const double DefaultRacePercent = 2;

    /// <summary>The fastest class's race lap.</summary>
    public double LapS => PoleS * (1 + (RacePercent / 100));

    /// <summary>From the session's qualifying times, once any is set (iRacing's qualifying list, else the qualifying session's
    /// results); null in a field of one class (its leaders' pace is his class's) or with no time yet.</summary>
    public static FastestClassLap? From(SessionInfo? info, double racePercent)
    {
        if (info is null || !double.IsFinite(racePercent) || racePercent < 0)
        {
            return null;
        }
        if (info.Drivers.Where(d => d.IsRacer).Select(d => d.CarClassId).Distinct().Take(2).Count() < 2)
        {
            return null;
        }
        double pole = Pole(info);
        return pole > 0 ? new FastestClassLap(pole, racePercent) : null;
    }

    /// <summary>The fastest qualifying time, 0 when none is set: the grid's list, else the latest qualifying session's results.</summary>
    private static double Pole(SessionInfo info)
    {
        double[] grid = [.. info.Qualified.Select(q => q.FastestTimeS).Where(t => t > 0)];
        if (grid.Length > 0)
        {
            return grid.Min();
        }
        SessionEntry? quali = info.Sessions.LastOrDefault(s => s.SessionType.Contains("Qualify", StringComparison.Ordinal)
            && s.Results is { Count: > 0 });
        double[] times = [.. (quali?.Results ?? []).Select(r => r.FastestTimeS).Where(t => t > 0)];
        return times.Length > 0 ? times.Min() : 0;
    }
}
