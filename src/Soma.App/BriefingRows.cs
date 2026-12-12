namespace Soma.App;

/// <summary>The briefing's rows (Chris, 12-10 mock; his 12-11 math). Known: enough to trust; Thin: a number from
/// little data or from another track; Missing: nothing yet.</summary>
internal static class BriefingRows
{
    public static List<BriefingRow> Checklist(BriefingFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        (double before, string beforeSource, bool beforeHere) = f.BeforeGreen;
        return
        [
            Laps(f, "Fuel", f.Mine.Burns.Count, f.PerLap is { } l ? $"{Num.F(l, 2)} L a lap" + (f.TankL > 0 ? $" · {Num.F(f.TankL / l, 0)} laps on a full tank ({Num.F(f.TankL, 1)} L)" : "") : "No fuel readings yet"),
            Laps(f, "Lap pace", f.Mine.Times.Count, f.Typical is { } t ? $"Typical {Num.Lap(t)} · best {Num.Lap(f.Best)}" : "No green laps yet"),
            f.LeadersLap is { } lead
                ? new("Leaders' pace", "Known", $"P1–P3 typical {Num.Lap(lead)} · fastest winner held {Num.Lap(f.FastestLeader)}", $"{f.Condition} laps, " + BriefingFacts.Count(f.Here.Count(s => s.LeadersLapS is not null), "race") + " here")
                : new("Leaders' pace", f.Typical is null ? "Missing" : "Thin", f.Typical is { } my ? $"About {Num.Lap(my / (1 + f.Gap))}: your typical less your usual {Num.F(f.Gap * 100, 1)} %" : "Needs your lap pace", "no races here yet"),
            new("Laps before green", beforeHere ? "Known" : "Thin", $"{Num.F(before, 1)} laps of fuel", beforeSource),
            f.DriveThroughs.Count switch
            {
                0 => new("Pit lane", "Missing", "No stops here yet", "A pit test in practice"),
                var n => new("Pit lane", n >= 3 ? "Known" : "Thin", $"Drive-through {Num.F(f.DriveThrough ?? 0, 1)} s · a stop {Num.F((f.DriveThrough ?? 0) + 3.9, 1)} s + the fill", BriefingFacts.Count(n, "stop") + ", every car"),
            },
            new("Fill rate", "Thin", "3.4 s + litres ÷ 7.8 L/s", "ARCA at Pocono only (12-11)"),
            new("Spots 1 and 2", f.SpotsSet ? "Known" : "Thin", f.SpotsSet ? "Set for this track" : "Default: the line and halfway", f.SpotsSet ? "" : "Set them on Track spots"),
            f.Here.Count == 0
                ? new("Past races", "Missing", "None yet", "Comes with your first race here")
                : new("Past races", "Known", string.Join(" · ", f.Here.TakeLast(3).Select(Result)), BriefingFacts.Count(f.Here.Count, "race")),
        ];
    }

    /// <summary>The race plan (his rules, 12-11), or what's missing for it.</summary>
    public static List<BriefingRow> Plan(BriefingFacts f, RaceLength length, RacePlan? plan, double reserveLaps)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(length);
        if (plan is null)
        {
            string need = f.PerLap is null ? "your fuel burn here: 5 green laps" : length.Laps is null && length.Minutes is null ? "the race's length" : "your lap pace here";
            return [new("Race plan", "Missing", "Not yet", "Needs " + need)];
        }
        double before = f.BeforeGreen.Laps;
        var rows = new List<BriefingRow> { RaceRow(f, length, plan) };
        if (plan.ExtraLapAtS is { } at)
        {
            rows.Add(new("One more lap", plan.ExtraLapPossible ? "Known" : "Thin",
                $"{plan.Laps + 1} if the leader averages {Num.Lap(at)} or faster",
                plan.ExtraLapPossible ? $"A winner here held {Num.Lap(Briefing.FastestLeader(f.Inputs()))}: fuel for {plan.Laps + 1}" : $"Fastest held {Num.Lap(Briefing.FastestLeader(f.Inputs()))}: not likely"));
        }
        rows.Add(new("Fuel to take", "Known", plan.Stops == 0 ? $"{Num.F(Math.Ceiling(plan.FuelL * 10) / 10, 1)} L" : $"Fill it ({Num.F(f.TankL, 1)} L)",
            $"({Num.F(before, 1)} before green + {plan.FuelLaps} laps + {Num.F(reserveLaps, 1)} reserve) × {Num.F(f.PerLap ?? 0, 3)} L = {Num.F(plan.FuelL, 2)} L"));
        if (plan.Stops > 0)
        {
            rows.Add(new("Stops", f.DriveThrough is null ? "Thin" : "Known", $"{plan.Stops} for fuel · about {Num.F(plan.StopS, 0)} s in all",
                length.Laps is null ? $"{plan.LapsAfterStops} laps once the stops come off the clock" : "Pit lane, in and out of the box, and the fill"));
        }
        return rows;
    }

    /// <summary>Qualifying fuel (his, 12-11): out lap + timed laps + reserve, at his green burn.</summary>
    public static BriefingRow QualiRow(BriefingFacts f, RaceLength length, double reserveLaps)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(length);
        if (Briefing.QualiFuel(length, f.PerLap, f.Typical, reserveLaps) is not var (laps, fuel))
        {
            return new("Qualifying fuel", "Missing", "Not yet", f.PerLap is null ? "Needs your fuel burn here" : "Needs qualifying's length");
        }
        string timed = length.Laps is null ? $"{Num.F(length.Minutes ?? 0, 0)} min at your {Num.Lap(f.Typical)}: " : "";
        return new("Qualifying fuel", "Known", $"{Num.F(Math.Ceiling(fuel * 10) / 10, 1)} L",
            $"{timed}(1 out lap + {laps} laps + {Num.F(reserveLaps, 1)} reserve) × {Num.F(f.PerLap ?? 0, 3)} L = {Num.F(fuel, 2)} L");
    }

    /// <summary>What to get in practice: one line per Missing or Thin row that driving can fix.</summary>
    public static List<BriefingRow> Todo(List<BriefingRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var todo = new List<BriefingRow>();
        if (rows.Any(r => r.What is "Fuel" or "Lap pace" && r.Status != "Known"))
        {
            todo.Add(new("Clean laps", "", "5 green laps, off pit road: fuel and pace firm up.", ""));
        }
        if (rows.Any(r => r.What == "Pit lane" && r.Status != "Known"))
        {
            todo.Add(new("Pit test", "", "One clean lap, then a lap through pit lane at the limit without stopping.", ""));
        }
        if (rows.Any(r => r.What == "Spots 1 and 2" && r.Status != "Known"))
        {
            todo.Add(new("Spots", "", "Drag spot 1 and 2 to where you want the lap calls (Track spots).", ""));
        }
        return todo;
    }

    private static BriefingRow RaceRow(BriefingFacts f, RaceLength length, RacePlan plan)
    {
        if (length.Laps is { } laps)
        {
            return new("Race", "Known", $"{laps} laps", "From the session");
        }
        string pace = f.LeadersLap is { } lead ? $"leaders' {Num.Lap(lead)} (P1–P3 here)" : $"leaders' about {Num.Lap(Briefing.LeadersLap(f.Inputs()))} (your pace less {Num.F(f.Gap * 100, 1)} %)";
        return new("Race", f.LeadersLap is null ? "Thin" : "Known", $"{Num.F(length.Minutes ?? 0, 0)} min: {plan.Laps} laps", $"At the {pace}, the leader's lap after the clock included");
    }

    private static BriefingRow Laps(string what, int count, string value) =>
        new(what, count >= BriefingFacts.KnownLaps ? "Known" : count > 0 ? "Thin" : "Missing", value, BriefingFacts.Count(count, "green lap"));

    private static BriefingRow Laps(BriefingFacts f, string what, int count, string value) =>
        Laps(what, count, value) with { Source = BriefingFacts.Count(count, $"{f.Condition} green lap") };

    private static string Result(RaceStats s) =>
        s.Race.Finish is { } p ? $"P{p} of {s.Race.FieldSize ?? 0}" + (s.Race.IRatingChange is { } ir ? $" ({(ir >= 0 ? "+" : "")}{Num.F(ir, 0)})" : "") : "no result";
}
