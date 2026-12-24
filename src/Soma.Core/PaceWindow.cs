namespace Soma;

/// <summary>
/// How a car's pace is read (Chris, 12-10). A car's typical lap: its last <see cref="Laps"/> green laps, the
/// <see cref="Trim"/> fastest and slowest dropped, the rest averaged (default: the middle 3 of 5), so one
/// traffic lap or one tow doesn't swing it. Needs <see cref="MinLaps"/> green laps.
/// Against another car (<see cref="Versus"/>): at the line, his most recent lap against their typical ("how
/// the current lap sits against the guy ahead"); for what comes next (catching before the flag, laps to
/// catch), his typical against theirs, so one lap doesn't make the projection jump. A faster car behind is
/// typical against typical throughout (<see cref="TypicalVersus"/>, his call 12-10).
/// Both counts are settings.
/// </summary>
internal sealed class PaceWindow
{
    /// <summary>His defaults (12-10); set on the page.</summary>
    public const int DefaultLaps = 5;
    public const int DefaultTrim = 1;

    /// <summary>Fewer green laps than this: no typical lap.</summary>
    public const int MinLaps = 3;

    /// <summary>Rule 2: the most laps looked at.</summary>
    public const int MaxLaps = 20;

    private int _laps = DefaultLaps;
    private int _trim = DefaultTrim;

    public int Laps
    {
        get => _laps;
        set => _laps = Math.Clamp(value, MinLaps, MaxLaps);
    }

    /// <summary>Dropped at each end; at most what leaves one lap of the window.</summary>
    public int Trim
    {
        get => _trim;
        set => _trim = Math.Clamp(value, 0, (MaxLaps - 1) / 2);
    }

    /// <summary>The car's typical lap this session, else its latest earlier session of this event's (his, 12-14: the
    /// race starts knowing everyone's pace from practice and qualifying); null when none has <see cref="MinLaps"/> green
    /// laps.</summary>
    public double? TypicalS(Car car, int sessionNum)
    {
        ArgumentNullException.ThrowIfNull(car);
        return SessionsBack(car, sessionNum).Select(s => TypicalIn(car, s)).FirstOrDefault(t => t is not null);
    }

    /// <summary>This session, then the earlier ones the car has laps in, latest first (rule 2: a handful).</summary>
    private static IEnumerable<int> SessionsBack(Car car, int sessionNum) =>
        [sessionNum, .. car.Laps.Keys.Where(k => k < sessionNum).OrderDescending()];

    /// <summary>The car's typical lap in one session; null with fewer than <see cref="MinLaps"/> green laps.</summary>
    private double? TypicalIn(Car car, int sessionNum)
    {
        if (!car.Laps.TryGetValue(sessionNum, out Dictionary<int, Lap>? laps))
        {
            return null;
        }
        return Typical(laps.Values.Where(l => l.Green && l.LapTimeS is > 0).OrderByDescending(l => l.LapNumber)
            .Select(l => l.LapTimeS!.Value));
    }

    /// <summary>The typical lap of green lap times, newest first; null with fewer than <see cref="MinLaps"/>.</summary>
    public double? Typical(IEnumerable<double> greenLapsNewestFirst)
    {
        ArgumentNullException.ThrowIfNull(greenLapsNewestFirst);
        List<double> recent = [.. greenLapsNewestFirst.Take(Laps).Order()];
        if (recent.Count < MinLaps)
        {
            return null;
        }
        // Drop as much as the window asks, but always keep at least one lap (3 of a 5-lap window: the median).
        int trim = Math.Min(Trim, (recent.Count - 1) / 2);
        return recent.Skip(trim).Take(recent.Count - (2 * trim)).Average();
    }

    /// <summary>His last lap, if it was green and timed.</summary>
    public static double? LastGreenLapS(Car car, int sessionNum)
    {
        ArgumentNullException.ThrowIfNull(car);
        return car.Laps.TryGetValue(sessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            && laps[laps.Keys.Max()] is { Green: true, LapTimeS: > 0 } last
            ? last.LapTimeS
            : null;
    }

    /// <summary>His typical lap minus <paramref name="other"/>'s (+ = he's slower); null until both have one.</summary>
    public double? TypicalVersus(Car me, Car other, int sessionNum)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(other);
        // Like with like (12-14): the latest session both have a typical lap in, this one first.
        foreach (int s in SessionsBack(me, sessionNum))
        {
            if (TypicalIn(me, s) is { } mine && TypicalIn(other, s) is { } theirs)
            {
                return mine - theirs;
            }
        }
        return null;
    }

    /// <summary>Him against <paramref name="other"/>, seconds a lap, + = he's slower. <c>Line</c>: his last lap
    /// against their typical; <c>Rate</c>: typical against typical. Null until both have a typical lap and his
    /// last lap was green.</summary>
    public (double Line, double Rate)? Versus(Car me, Car other, int sessionNum)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(other);
        return LastGreenLapS(me, sessionNum) is { } last && TypicalS(me, sessionNum) is { } mine
            && TypicalS(other, sessionNum) is { } theirs
            ? (last - theirs, mine - theirs)
            : null;
    }
}
