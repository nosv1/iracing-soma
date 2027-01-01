namespace Soma.App;

/// <summary>The data behind each briefing row (his ask, 12-11: "data driven here, I want the details as much as
/// possible"): the rule, every race, lap or stop the number came from, and the worked sum. Every list is capped at
/// <see cref="MaxLines"/> lines and every line at <see cref="MaxValues"/> values (rule 3).</summary>
internal static class BriefingEvidence
{
    public const int MaxLines = 80;

    public const int MaxValues = 60;

    public static List<string> Fuel(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        List<Point> burns = f.Mine.BurnPoints;
        if (f.PerLap is not { } median || burns.Count == 0)
        {
            return [$"No {f.Condition} green laps with a fuel reading here yet."];
        }
        var lines = new List<string>
        {
            $"Rule: the median of every {f.Condition} green lap's burn here (fuel at one line less fuel at the next; off pit road, no caution, 0 to 20 L).",
            $"Median {Num.F(median, 3)} L over {BriefingFacts.Count(burns.Count, "lap")}; lowest {Num.F(burns.Min(p => p.Value), 3)}, highest {Num.F(burns.Max(p => p.Value), 3)}.",
        };
        if (f.TankL > 0)
        {
            lines.Add($"Full tank: {Num.F(f.TankL, 1)} L ÷ {Num.F(median, 3)} L = {Num.F(f.TankL / median, 1)} laps.");
        }
        lines.AddRange(BySession(burns, v => Num.F(v, 3), "L"));
        return Cap(lines);
    }

    public static List<string> LapPace(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        List<Point> times = f.Mine.TimePoints;
        if (times.Count == 0)
        {
            return [$"No {f.Condition} green laps here yet."];
        }
        List<Point> last = [.. times.TakeLast(5)];
        var lines = new List<string>
        {
            "Rule: typical = your last 5 green laps, the fastest and slowest dropped, the middle 3 averaged (fewer laps: the middle of what there is).",
            "Last 5: " + string.Join(" · ", last.Select(p => $"{Num.Lap(p.Value)} ({p.When}, lap {p.Lap})")),
            $"Typical {Num.Lap(f.Typical)}.",
        };
        Point best = times.MinBy(p => p.Value)!;
        lines.Add($"Best {Num.Lap(best.Value)}: {best.When}, lap {best.Lap}.");
        lines.Add($"Green laps over {Num.Lap(f.Mine.SlowLimitS)} ({Num.F(BriefingSource.SlowLapFactor, 2)} × your median green lap here) dropped as starts, out laps or mistakes: {f.Mine.Dropped}.");
        lines.AddRange(BySession(times, v => Num.Lap(v), ""));
        return Cap(lines);
    }

    /// <summary>The leaders' pace: theirs in his races here, else his pace less his usual gap.</summary>
    public static List<string> Leaders(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        List<RaceStats> races = [.. f.Here.Where(s => s.LeadersLapS is not null)];
        if (races.Count == 0)
        {
            return Gap(f);
        }
        var lines = new List<string>
        {
            $"Rule: in each race, the first three home in your car, each one's typical lap = the median of their {f.Condition} green laps from lap 2 (5 or more); the leaders' pace is the median over the races.",
        };
        lines.AddRange(races.Select(s => $"{s.Race.When}: {string.Join(", ", s.LeaderLaps.Select(v => Num.Lap(v)))} → average {Num.Lap(s.LeadersLapS)}; winner {Num.Lap(s.WinnerLapS)}"));
        lines.Add($"Median {Num.Lap(f.LeadersLap)}. Fastest a winner held: {Num.Lap(f.FastestLeader)}.");
        return Cap(lines);
    }

    public static List<string> BeforeGreen(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        (double laps, _, bool here) = f.BeforeGreen;
        List<RaceStats> races = f.GreenRaces;
        var lines = new List<string>
        {
            "Rule: fuel at the start, less fuel at your first line, less one green lap (the median of your first 5 green burns from lap 2), in laps of fuel.",
        };
        if (races.Count == 0)
        {
            lines.Add($"No {f.Kind} races with fuel readings: the default {Num.F(laps, 1)} laps for a {f.Kind} (12-11, from your races then).");
            return lines;
        }
        if (!here)
        {
            lines.Add($"None here: your races on {f.Kind}s instead.");
        }
        lines.AddRange(races.Select(s => GreenLine(s, here)));
        lines.Add($"Median {Num.F(laps, 2)} laps.");
        return Cap(lines);
    }

    /// <summary>Drive-throughs are the track's: his green stops, every car's until he has 3 (pit lane at the limit).</summary>
    public static List<string> PitLane(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var lines = new List<string> { "Drive-through: pit lane at the limit with no stop, from your green stops here; every car's until you have 3 (their repairs aren't known)." };
        lines.AddRange(f.DriveThroughs.Select(p => $"{p.When}: {Num.F(p.Value, 1)} s"));
        if (f.DriveThrough is { } d)
        {
            lines.Add($"Median {Num.F(d, 1)} s over {BriefingFacts.Count(f.DriveThroughs.Count, "stop")}.");
        }
        lines.Add(f.Box.Count > 0
            ? $"A stop adds into the box {Num.F(f.BoxInS ?? 0, 1)} s and the launch {Num.F(f.LaunchS ?? 0, 1)} s (this car: Box in and out), then the fill."
            : "Into the box and the launch aren't measured for this car, so a stop's total waits for them.");
        return Cap(lines);
    }

    public static List<string> Fill(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var lines = new List<string> { "Your fuel-only stops in this car, at any track (no tyres, no repairs): litres added and seconds stopped." };
        lines.AddRange(f.FillStops.Select(s => $"{s.When}: {Num.F(s.Litres, 1)} L in {Num.F(s.StoppedS, 1)} s"));
        lines.Add(f.Fill is { } fill
            ? $"Fit: the median of every pair's seconds per litre (pairs 1 L or more apart) = {Num.F(1 / fill.LitresPerS, 3)} s a litre, {Num.F(fill.LitresPerS, 1)} L/s; the fixed part is the median left over, {Num.F(fill.FixedS, 1)} s."
            : "No fit: it needs 2 stops at least 1 L apart.");
        return Cap(lines);
    }

    public static List<string> Box(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var lines = new List<string> { "Your clean stops in this car, at any track (driven in, one halt, no reversing): the time beyond the same distance at the pit limit, into the box and out of it." };
        lines.AddRange(f.Box.Select(b => $"{b.When}: into the box {Num.F(b.BoxInS, 1)} s, launch {Num.F(b.LaunchS, 1)} s"));
        if (f.Box.Count > 0)
        {
            lines.Add($"Medians: into the box {Num.F(f.BoxInS ?? 0, 1)} s, launch {Num.F(f.LaunchS ?? 0, 1)} s.");
        }
        return Cap(lines);
    }

    public static List<string> PastRaces(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        return Cap([.. f.Here.Select(s => $"{s.Race.When}: " + BriefingRows.Result(s)
            + (s.MyLapS is { } m ? $"; your typical {Num.Lap(m)}" : "") + (s.WinnerLapS is { } w ? $", the winner's {Num.Lap(w)}" : ""))]);
    }

    /// <summary>A timed race's laps, worked: the clock at the leaders' lap, whole laps, + 1 for the finish rule.</summary>
    public static List<string> TimedRace(BriefingFacts f, RaceLength length, RacePlan plan)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(length);
        ArgumentNullException.ThrowIfNull(plan);
        if (length.Minutes is not { } minutes || Briefing.LeadersLap(f.RaceInputs()) is not { } lead || lead <= 0)
        {
            return [];
        }
        double seconds = minutes * 60;
        List<string> lines =
        [
            $"{Num.F(minutes, 0)} min = {Num.F(seconds, 0)} s at the leaders' lap {Num.Lap(lead)}: {Num.F(seconds, 0)} ÷ {Num.F(lead, 2)} = {Num.F(seconds / lead, 2)} laps.",
            $"Whole laps {Num.F(Math.Floor(seconds / lead), 0)} + 1 (the leader crosses the line once after the clock: 6 of 6 timed races, 12-11) = {plan.Laps}.",
        ];
        if (plan.ExtraLapAtS is { } at)
        {
            lines.Add($"One more lap if the leader averages {Num.F(seconds, 0)} ÷ {plan.Laps + 1} = {Num.Lap(at)} or faster; the fastest a winner held is {Num.Lap(Briefing.FastestLeader(f.RaceInputs()))}.");
        }
        lines.AddRange(Leaders(f));
        return Cap(lines);
    }

    /// <summary>Gap: no leaders to judge here (<see cref="BriefingFacts.NoLeaders"/>), so the leaders' pace is his typical lap
    /// less his usual gap to the winner.</summary>
    private static List<string> Gap(BriefingFacts f)
    {
        List<RaceStats> races = f.GapRaces;
        var lines = new List<string>
        {
            $"{f.NoLeaders}: the leaders' pace is your typical lap less your usual gap to the winner.",
            f.Typical is { } t ? $"{Num.Lap(t)} ÷ (1 + {Num.F(f.Gap * 100, 2)} %) = {Num.Lap(t / (1 + f.Gap))}." : "Needs your typical lap here.",
            races.Count == 0
                ? $"No {(f.Kind == "road" ? "road" : "oval")} race has both laps: the default gap, {Num.F(BriefingFacts.DefaultGap * 100, 1)} % (12-11)."
                : $"Your gap: the median over {BriefingFacts.Count(races.Count, f.Kind == "road" ? "road race" : "oval race")} of your typical ÷ the winner's − 1:",
        };
        lines.AddRange(races.Select(s => $"{s.Race.When} {s.Race.Track}: you {Num.Lap(s.MyLapS)}, the winner {Num.Lap(s.WinnerLapS)}: {Num.F(((s.MyLapS!.Value / s.WinnerLapS!.Value) - 1) * 100, 2)} %"));
        return Cap(lines);
    }

    private static string GreenLine(RaceStats s, bool here)
    {
        string when = here ? s.Race.When : $"{s.Race.When} {s.Race.Track}";
        if (s.Green is not { } g)
        {
            return $"{when}: not worked out (no fuel reading at the start or at the line)";
        }
        return $"{when}: started {Num.F(g.StartL, 2)} L, {Num.F(g.AtLineL, 2)} L at the line after lap 1, a green lap {Num.F(g.LapL, 3)} L "
            + $"(median of {string.Join(", ", g.Burns.Select(b => Num.F(b, 3)))}): "
            + $"({Num.F(g.StartL, 2)} − {Num.F(g.AtLineL, 2)} − {Num.F(g.LapL, 3)}) ÷ {Num.F(g.LapL, 3)} = {Num.F(g.Laps, 2)} laps";
    }

    /// <summary>One line a session: count, median, range, then every value in order.</summary>
    private static IEnumerable<string> BySession(List<Point> points, Func<double, string> show, string unit)
    {
        string u = unit.Length > 0 ? " " + unit : "";
        foreach (IGrouping<string, Point> g in points.GroupBy(p => p.When).Take(MaxLines))
        {
            List<double> v = [.. g.Select(p => p.Value)];
            string more = v.Count > MaxValues ? $" … and {v.Count - MaxValues} more" : "";
            yield return $"{g.Key}: {BriefingFacts.Count(v.Count, "lap")}, median {show(Briefing.Median(v) ?? 0)}{u} ({show(v.Min())} to {show(v.Max())}): "
                + string.Join(", ", v.Take(MaxValues).Select(show)) + more;
        }
    }

    private static List<string> Cap(List<string> lines) =>
        lines.Count <= MaxLines ? lines : [.. lines.Take(MaxLines - 1), $"… and {lines.Count - MaxLines + 1} more"];
}
