namespace Soma;

/// <summary>The fastest class's race lap from the loaded session (his, 01-01: "i dont ever need to input it unless soma doesn't
/// know it"; "use the latest best gtp lap ... just update it in real time for the current session"): the field's best lap in the
/// latest session with one, <see cref="RacePercent"/> slower. The best sets the class; the percent is how much slower that
/// class's top three ran in the race than its pole, measured 01-01 in his four multiclass races with a qualifying session (the
/// Glen twice 1.7 and 1.9 %, Ricard 2.3 %, Motegi 2.1 %; his pick, 2 %). Read live, never stored.</summary>
/// <param name="BestS">The field's fastest lap in <paramref name="Session"/>.</param>
/// <param name="RacePercent">How much slower a race lap is, in percent.</param>
/// <param name="ClassName">The class that set it, as iRacing names it; "" when the list has none.</param>
/// <param name="Session">The session it was set in ("Practice", "Open Qualify", "Race"); "Qualifying" from iRacing's grid list.</param>
internal sealed record FastestClassLap(double BestS, double RacePercent, string ClassName, string Session)
{
    public const double DefaultRacePercent = 2;

    /// <summary>The fastest class's race lap.</summary>
    public double LapS => BestS * (1 + (RacePercent / 100));

    /// <summary>From the session info: the latest session with a lap time, else iRacing's qualifying list; null in a field of
    /// one class (its leaders' pace is his class's) or before anyone has a time.</summary>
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
        if (Best(info) is not var (carIdx, best, session))
        {
            return null;
        }
        string name = info.Drivers.FirstOrDefault(d => d.CarIdx == carIdx)?.CarClassName ?? "";
        return new FastestClassLap(best, racePercent, name, session);
    }

    /// <summary>The fastest time and its car in the latest session that has one, else in the qualifying list; null with none.</summary>
    private static (int CarIdx, double BestS, string Session)? Best(SessionInfo info)
    {
        foreach (SessionEntry session in info.Sessions.OrderByDescending(s => s.SessionNum))
        {
            if ((session.Results ?? []).Where(r => r.FastestTimeS > 0).MinBy(r => r.FastestTimeS) is { } r)
            {
                return (r.CarIdx, r.FastestTimeS, session.SessionType);
            }
        }
        return info.Qualified.Where(q => q.FastestTimeS > 0).MinBy(q => q.FastestTimeS) is { } q
            ? (q.CarIdx, q.FastestTimeS, "Qualifying")
            : null;
    }
}
