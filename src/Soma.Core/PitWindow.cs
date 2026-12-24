namespace Soma;

/// <summary>A car crossing the line. <paramref name="Green"/>: the lap it ended was timed, off pit road, no caution.</summary>
internal sealed record CarLine(int Lap, double AtS, double? LapTimeS, bool Green, bool PitRoad);

/// <summary>A trip down pit road; <paramref name="OutAtS"/> is null while the car is still on it.</summary>
internal sealed record CarStop(double InAtS, double? OutAtS, double OutPct, double StoppedS, bool FromTrack, bool Caution)
{
    /// <summary>Stopped at least this long: a service, not a drive-through or a penalty.</summary>
    public const double ServiceS = 10;

    public bool Service => StoppedS >= ServiceS;
}

/// <summary>One car's race: its line crossings and stops, oldest first.</summary>
internal sealed record CarRace(int CarIdx, int ClassId, IReadOnlyList<CarLine> Lines, IReadOnlyList<CarStop> Stops)
{
    /// <summary>Only what was known at <paramref name="nowS"/>, so a prediction can't look ahead.</summary>
    public CarRace Until(double nowS) => this with
    {
        Lines = [.. Lines.Where(l => l.AtS <= nowS)],
        Stops = [.. Stops.Where(s => s.InAtS <= nowS)
            .Select(s => s.OutAtS <= nowS ? s : s with { OutAtS = null, StoppedS = 0 })],
    };

    /// <summary>Its typical lap (<see cref="PaceWindow"/>); null before it has one.</summary>
    public double? TypicalS(PaceWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return window.Typical(Lines.Where(l => l.Green && l.LapTimeS is > 0).OrderByDescending(l => l.Lap).Select(l => l.LapTimeS!.Value));
    }
}

/// <summary>What a stop costs at a track, measured from stops there. <paramref name="CostS"/>: seconds a stop adds up to
/// pit exit, less the time stopped (seconds: his, 12-24, pit lane doesn't scale with the lap).
/// <paramref name="OutLapShare"/>: how much slower the rest of the out lap is, a share of the car's typical lap (his, 12-24:
/// time lost a lap is a percent, tracks differ).</summary>
internal sealed record PitLane(double CostS, double OutLapShare, double ExitPct, int Stops)
{
    /// <summary>Fewer stops than this: not known.</summary>
    public const int MinStops = 3;

    /// <summary>A stop costing less or more than this isn't a clean one (a tow, a broken car).</summary>
    public const double MinCostS = 5;
    public const double MaxCostS = 90;

    /// <summary>The out lap's share before anyone has finished one here: the middle of what Glen, Monza and Ricard ran
    /// (3.6, 5.4, 5.6%; 12-24).</summary>
    public const double UsualOutLapShare = 0.05;

    /// <summary>From every clean green stop in <paramref name="cars"/>; null with fewer than <see cref="MinStops"/>.</summary>
    public static PitLane? Learn(IEnumerable<CarRace> cars, PaceWindow window)
    {
        ArgumentNullException.ThrowIfNull(cars);
        List<(double Cost, double? OutLap, double Pct)> seen = [.. cars.SelectMany(c => c.Stops.Select(s => Measure(c, s, window)))
            .Where(m => m is not null).Select(m => m!.Value)];
        if (seen.Count < MinStops)
        {
            return null;
        }
        List<double> outLaps = [.. seen.Where(m => m.OutLap is not null).Select(m => m.OutLap!.Value)];
        return new PitLane(Median(seen.Select(m => m.Cost)), outLaps.Count == 0 ? UsualOutLapShare : Median(outLaps), Median(seen.Select(m => m.Pct)), seen.Count);
    }

    /// <summary>The line he decides at: the last one crossed on track before pit entry, when pit exit comes on the next
    /// lap; null otherwise (a tow, an entry after the line).</summary>
    public static CarLine? DecisionLine(CarRace car, CarStop stop)
    {
        ArgumentNullException.ThrowIfNull(car);
        ArgumentNullException.ThrowIfNull(stop);
        CarLine? line = car.Lines.LastOrDefault(l => l.AtS < stop.InAtS && !l.PitRoad);
        return line is not null && stop.OutAtS is { } outAt && car.Lines.Count(l => l.AtS > line.AtS && l.AtS <= outAt) == 1 ? line : null;
    }

    private static (double Cost, double? OutLap, double Pct)? Measure(CarRace car, CarStop stop, PaceWindow window)
    {
        if (!stop.FromTrack || stop.Caution || stop.OutAtS is not { } outAt || stop.OutPct is < 0 or > 0.5
            || DecisionLine(car, stop) is not { } line || car.Until(line.AtS).TypicalS(window) is not { } typical)
        {
            return null;
        }
        double cost = outAt - line.AtS - (typical * (1 + stop.OutPct)) - stop.StoppedS;
        if (cost is < MinCostS or > MaxCostS)
        {
            return null;
        }
        double? outLap = car.Lines.FirstOrDefault(l => l.AtS > outAt) is { PitRoad: false } next
            ? (next.AtS - outAt - (typical * (1 - stop.OutPct))) / typical
            : null;
        return (cost, outLap, stop.OutPct);
    }

    internal static double Median(IEnumerable<double> values)
    {
        List<double> v = [.. values.Order()];
        if (v.Count == 0)
        {
            throw new ArgumentException("no values", nameof(values));
        }
        return (v[(v.Count - 1) / 2] + v[v.Count / 2]) / 2;
    }
}

/// <summary>Whether a car in the window can be counted on to be there.</summary>
internal enum WindowCarState
{
    /// <summary>Done stopping, or not due yet.</summary>
    Sure,

    /// <summary>A full tank runs out soon: there "if he stays out" (his, 12-24).</summary>
    IfItStaysOut,
}

/// <summary>A car around him at pit exit; <paramref name="GapS"/> + = behind him.</summary>
internal sealed record WindowCar(int CarIdx, double GapS, WindowCarState State);

/// <summary>His stop: which car, asked when, how long stopped, the laps a full tank runs (null: not known) and the race's
/// laps.</summary>
internal sealed record BoxPlan(int CarIdx, double AskedAtS, double StoppedS, int? TankLaps, int RaceLaps);

/// <summary>
/// Who is around him if he boxes this lap (his design, 12-24; <see href="../../docs/backlog-ideas.md">backlog</see>, Pit
/// window traffic): when he'd be at pit exit, and every car of his class within the window there. Pure, and it only sees
/// what was known at the moment asked, so finished races can score it. Nothing says it yet.
/// </summary>
internal static class PitWindow
{
    /// <summary>His window: 10 s behind him, as a stop rarely beats its estimate; from 2 s ahead (Claude's, ?).</summary>
    public const double AheadS = 2;
    public const double BehindS = 10;

    /// <summary>A car whose full tank runs out within this many laps may stop first (Claude's, ?).</summary>
    public const int DueWithinLaps = 3;

    /// <summary>No sign of a car for this many of its laps: it isn't running.</summary>
    public const double GoneAfterLaps = 1.5;

    /// <summary>Null when he, or the pit lane, isn't known well enough.</summary>
    public static PitWindowCall? Predict(IReadOnlyList<CarRace> field, BoxPlan plan, PitLane lane, PaceWindow window)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(lane);
        double nowS = plan.AskedAtS;
        CarRace? me = field.FirstOrDefault(c => c.CarIdx == plan.CarIdx)?.Until(nowS);
        if (me is null || me.Lines.Count == 0 || me.TypicalS(window) is not { } typical)
        {
            return null;
        }
        double exitS = me.Lines[^1].AtS + (typical * (1 + lane.ExitPct)) + lane.CostS + plan.StoppedS;
        List<WindowCar> cars = [];
        foreach (CarRace car in field.Where(c => c.CarIdx != me.CarIdx && c.ClassId == me.ClassId).Select(c => c.Until(nowS)))
        {
            if (NextPass(car, lane, window, nowS) is not { } next)
            {
                continue;
            }
            // Its pass nearest to his exit.
            double gap = next.FirstS + (Math.Max(0, Math.Round((exitS - next.FirstS) / next.LapS)) * next.LapS) - exitS;
            if (gap is >= -AheadS and <= BehindS)
            {
                cars.Add(new WindowCar(car.CarIdx, gap, State(car, plan)));
            }
        }
        return new PitWindowCall(exitS, [.. cars.OrderBy(c => c.GapS)]);
    }

    /// <summary>When the car next passes pit exit on track, and every how long after that; null when it's on pit road, has
    /// no pace yet, or isn't running.</summary>
    private static (double FirstS, double LapS)? NextPass(CarRace car, PitLane lane, PaceWindow window, double nowS)
    {
        if (car.Lines.Count == 0 || car.Stops.Any(s => s.OutAtS is null) || car.TypicalS(window) is not { } typical)
        {
            return null;
        }
        // From its last line, or from pit exit when that came later (its line was in the pit lane), with a slow out lap to come.
        CarLine line = car.Lines[^1];
        double firstPass = line.AtS + (typical * lane.ExitPct);
        double seen = line.AtS;
        if (car.Stops.Count > 0 && car.Stops[^1].OutAtS is { } outAt && outAt > line.AtS)
        {
            firstPass = outAt + (typical * (1 + lane.OutLapShare));
            seen = outAt;
        }
        return nowS - seen > GoneAfterLaps * typical ? null : (firstPass, typical);
    }

    private static WindowCarState State(CarRace car, BoxPlan plan)
    {
        if (plan.TankLaps is not { } tank)
        {
            return WindowCarState.IfItStaysOut;
        }
        CarStop? last = car.Stops.LastOrDefault(s => s.Service);
        int filledAt = last is null ? 0 : car.Lines.LastOrDefault(l => l.AtS < last.OutAtS)?.Lap ?? 0;
        bool stopsAgain = plan.RaceLaps - filledAt > tank;
        return stopsAgain && filledAt + tank - car.Lines[^1].Lap <= DueWithinLaps ? WindowCarState.IfItStaysOut : WindowCarState.Sure;
    }
}

/// <summary>When he'd be at pit exit (session time), and who's in the window there, nearest ahead first.</summary>
internal sealed record PitWindowCall(double ExitAtS, IReadOnlyList<WindowCar> Cars);
