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
            Laps(f, "Fuel", f.Mine.Burns.Count, f.PerLap is { } l ? $"{Num.F(l, 2)} L a lap" + (f.TankL > 0 ? $" · {Num.F(f.TankL / l, 0)} laps on a full tank ({Num.F(f.TankL, 1)} L)" : "") : "No fuel readings yet")
                with { Evidence = BriefingEvidence.Fuel(f) },
            Laps(f, "Lap pace", f.Mine.Times.Count, f.Typical is { } t ? $"Typical {Num.Lap(t)} · best {Num.Lap(f.Best)}" : "No green laps yet")
                with { Evidence = BriefingEvidence.LapPace(f) },
            LeadersRow(f),
            new BriefingRow("Laps before green", beforeHere ? "Known" : "Thin", $"{Num.F(before, 1)} laps of fuel", beforeSource,
                beforeHere ? "Measured in your races here" : "Not measured here: taken from your races on this kind of track, or a default")
                { Evidence = BriefingEvidence.BeforeGreen(f) },
            PitLaneRow(f) with { Evidence = BriefingEvidence.PitLane(f) },
            FillRow(f) with { Evidence = BriefingEvidence.Fill(f) },
            FuelWeightRow(f),
            TyreFalloffRow(f),
            BoxRow(f) with { Evidence = BriefingEvidence.Box(f) },
            new("Spots 1 and 2", f.SpotsSet ? "Known" : "Thin", f.SpotsSet ? "Set for this track" : "Default: the line and halfway", f.SpotsSet ? "" : "Set them on Track spots",
                f.SpotsSet ? "You set them" : "The default spots, not chosen for this track"),
            f.Here.Count == 0
                ? new("Past races", "Missing", "None yet", "Comes with your first race here", "No races here in your recordings")
                : new BriefingRow("Past races", "Known", string.Join(" · ", f.Here.TakeLast(3).Select(Result)), BriefingFacts.Count(f.Here.Count, "race"), "Your results here, the last 3")
                    { Evidence = BriefingEvidence.PastRaces(f) },
        ];
    }

    /// <summary>The leaders' pace: theirs in his races here, else an estimate from his pace.</summary>
    private static BriefingRow LeadersRow(BriefingFacts f) =>
        (f.LeadersLap is { } lead
                ? new BriefingRow("Leaders' pace", "Known", $"P1–P3 typical {Num.Lap(lead)} · fastest winner held {Num.Lap(f.FastestLeader)}", $"{f.Condition} laps, " + BriefingFacts.Count(f.Here.Count(s => s.LeadersLapS is not null), "race") + " here",
                    "The field's own laps in your races here")
                : new("Leaders' pace", f.Typical is null ? "Missing" : "Thin", f.Typical is { } my ? $"About {Num.Lap(my / (1 + f.Gap))}: your typical less your usual {Num.F(f.Gap * 100, 1)} %" : "Needs your lap pace", "no races here yet",
                    "No races here, so an estimate: your pace less how far off the winner you usually are"))
        with { Evidence = BriefingEvidence.Leaders(f) };

    /// <summary>Pit lane: the track's drive-through, and a stop's total with this car's box in and launch (his rule,
    /// 12-11: no other car's data; the 3.9 s here before came from other cars).</summary>
    private static BriefingRow PitLaneRow(BriefingFacts f)
    {
        int n = f.DriveThroughs.Count;
        if (n == 0)
        {
            return new("Pit lane", "Missing", "No stops here yet", "A pit test in practice", "No car has stopped here in your recordings");
        }
        double lane = f.DriveThrough ?? 0;
        string stop = f.Box.Count > 0 ? $"a stop {Num.F(lane + (f.BoxInS ?? 0) + (f.LaunchS ?? 0), 1)} s + the fill" : "box in and out not measured for this car";
        return new("Pit lane", n >= 3 ? "Known" : "Thin", $"Drive-through {Num.F(lane, 1)} s · {stop}", BriefingFacts.Count(n, "stop") + " (yours; every car's until you have 3)",
            n >= 3 ? "3 or more green stops here" : "Only 1 or 2 stops here: one odd stop moves it");
    }

    /// <summary>The race plan (his rules, 12-11), or what's missing for it.</summary>
    public static List<BriefingRow> Plan(BriefingFacts f, RaceLength length, RacePlan? plan, double reserveLaps)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(length);
        if (plan is null)
        {
            string need = f.PerLap is null ? "your fuel burn here: 5 green laps" : length.Laps is null && length.Minutes is null ? "the race's length" : "your lap pace here";
            return [new("Race plan", "Missing", "Not yet", "Needs " + need, "Can't be worked out yet")];
        }
        double before = f.BeforeGreen.Laps;
        var rows = new List<BriefingRow> { RaceRow(f, length, plan) };
        if (plan.ExtraLapAtS is { } at)
        {
            bool typed = f.OverallLeaderLapS is not null, held = typed || f.FastestLeader is not null;
            string fastest = Num.Lap(Briefing.FastestLeader(f.RaceInputs()));
            // Multiclass: the one more lap is the overall leader's; his fuel laps follow from it (Briefing.Plan).
            string more = typed && length.Minutes is { } min && f.OverallLeaderLapS is { } overall
                ? $"the leader runs {Briefing.TimedLaps(min * 60, overall, null).Laps + 1} if it averages {Num.Lap(at)} or faster: " + (plan.ExtraLapPossible ? $"possible, fuel for {plan.FuelLaps}" : "not likely")
                : $"{plan.Laps + 1} if the leader averages {Num.Lap(at)} or faster: " + (plan.ExtraLapPossible ? $"possible, fuel for {plan.Laps + 1}" : "not likely");
            rows.Add(new("One more lap", held ? "Known" : "Thin", more,
                typed ? $"The fastest class's lap you gave, {fastest}" : held ? $"The fastest winner here held {fastest}" : $"No races here: a winner's pace estimated at {fastest}",
                typed ? "The overall leader ends the race: the fastest class's lap" : held ? "Decided by the fastest pace a winner has held here" : "No races here: the winner's pace is your best less your usual gap"));
        }
        string burn = f.Mine.Burns.Count >= BriefingFacts.KnownLaps ? "Known" : "Thin";
        rows.Add(new("Fuel to take", burn, plan.Stops == 0 ? $"{Num.F(Math.Ceiling(plan.FuelL * 10) / 10, 1)} L" : $"Fill it ({Num.F(f.TankL, 1)} L)",
            $"({Num.F(before, 1)} before green + {plan.FuelLaps} laps + {Num.F(reserveLaps, 1)} reserve) × {Num.F(f.PerLap ?? 0, 3)} L = {Num.F(plan.FuelL, 2)} L",
            burn == "Known" ? "Your fuel burn here, 5 or more green laps" : "Your fuel burn here is from under 5 green laps"));
        if (plan.Stops > 0)
        {
            rows.Add(new("Stops", f.DriveThrough is null || f.Fill is null || f.Box.Count == 0 ? "Thin" : "Known", $"{plan.Stops} for fuel · about {Num.F(plan.StopS, 0)} s in all",
                length.Laps is null ? $"{plan.LapsAfterStops} laps once the stops come off the clock" : "Pit lane, in and out of the box, and the fill",
                (f.DriveThrough is null ? "No stops here: pit lane time is missing from the sum. " : "Pit lane measured here. ")
                + (f.Fill is null ? "No fill rate for this car: the fill is missing from the sum. " : "The fill is this car's, from your stops. ")
                + (f.Box.Count == 0 ? "No box in and out for this car: missing from the sum" : "Box in and out are this car's")));
        }
        return rows;
    }

    /// <summary>What his safety rating allows in a race of these laps (12-25): the briefing's row and its tile, one sum.</summary>
    public static SafetyAllows? Allows(SessionInfo? info, int? laps, double wantedSr) =>
        LicenceNow.From(info, wantedSr) is { LapsPerIncident: { } each } licence
            ? new SafetyAllows(licence.Text, wantedSr, laps is { } n ? IncidentWatch.For(info!, n, wantedSr) : null, each) : null;

    /// <summary>What the safety rating he wants allows in this race (his, 12-25: "put this safety rating requirements in the race
    /// briefing"): the incidents over the laps the plan has, by the live call's own sum (<see cref="IncidentWatch.For"/>), so the page
    /// and the grid's "Incident allowance" can't differ but by the laps. Null outside a loaded official session of this track and
    /// car, or without the track's corners.</summary>
    public static BriefingRow? SafetyRow(SessionInfo? info, RaceLength length, RacePlan? plan, double wantedSr)
    {
        ArgumentNullException.ThrowIfNull(length);
        int? laps = length.Laps ?? plan?.LapsAfterStops;
        if (LicenceNow.From(info, wantedSr) is not { } licence || Allows(info, laps, wantedSr) is not { LapsEach: var each } safety)
        {
            return null;
        }
        string wants = $"{licence.Text}, you want {Num.F(wantedSr, 2)}: ", one = $"1x every {Num.F(each, 1)} laps";
        string corners = $"{Num.F(licence.Cpi, 0)} corners an incident";
        const string why = "An estimate: iRacing doesn't publish its formula, this is a community chart. Every x counts one, so contact at 4x is four";
        return laps is { } n && safety.Allowed is { } allowed
            ? new("Safety rating", "Thin", $"{wants}{allowed}x allowed in {n} laps · {one}", $"{n} laps × {info!.Weekend.Turns} turns ÷ {corners}", why)
            : new("Safety rating", "Thin", wants + one, $"{corners}, {info!.Weekend.Turns} turns a lap. The race's count needs its laps", why);
    }

    /// <summary>Box ahead of the leader (his, 12-13, from his endurance sheet): the most he can trail P1 and still stop and
    /// come out ahead of the leader on the road = the leaders' lap − the first stop − the margin. The first stop fills
    /// what's left of the race's fuel, up to a tank. Null without a fuel stop.</summary>
    public static BriefingRow? BoxAheadRow(BriefingFacts f, RacePlan? plan, (double S, double LifePercent, double FullTankL, PitRule Rule) tyres, double marginS)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (plan is not { Stops: > 0 })
        {
            return null;
        }
        const string what = "Box ahead of the leader";
        if (f.DriveThrough is not { } lane || f.Fill is not { } fill || Briefing.LeadersLap(f.Inputs()) is not { } lead)
        {
            return new(what, "Missing", "Not yet", "Needs a stop here (pit test) and this car's fill rate", "The stop's cost isn't known");
        }
        double litres = Math.Min(plan.FuelL - f.TankL, f.TankL), box = (f.BoxInS ?? 0) + (f.LaunchS ?? 0);
        // The first stop, on a set that ran the start's tank; a set lasts 1.5 tanks, road courses only (his, 12-13, 12-14).
        double tyresS = f.Kind == "road" && (BoxAheadWatch.Free(tyres.Rule, litres / fill.LitresPerS, tyres.S)
            || BoxAheadWatch.Tyres(f.TankL, litres, tyres.FullTankL > 0 ? tyres.FullTankL : f.TankL, tyres.LifePercent, tyres.S))
            ? tyres.S : 0;
        double stop = BoxAheadWatch.StopSeconds(new StopPrior(lane + box + fill.FixedS, fill.LitresPerS), litres, tyresS, tyres.Rule);
        double limit = lead - stop - marginS;
        return new(what, f.LeadersLap is null || f.Box.Count == 0 ? "Thin" : "Known",
            limit > 0 ? $"Trail P1 by under {Num.F(limit, 0)} s" : "Not possible: a stop is longer than a lap",
            $"{Num.Lap(lead)} leaders' lap − {Num.F(stop, 0)} s stop ({Num.F(lane, 1)} lane + {Num.F(box, 1)} box + {Num.F(fill.FixedS + (litres / fill.LitresPerS), 1)} fill of {Num.F(litres, 0)} L + {Num.F(tyresS, 0)} tyres) − {Num.F(marginS, 0)} s clear",
            "Trail by more and the stop puts you out behind the leader, in their traffic. Live, Soma counts it down from your real gap");
    }

    /// <summary>His strategy (12-13) in the plan: "Fuel to take" is its start, and a Stints row says what each stop adds
    /// and whether it takes tyres (road courses; a set lasts 1.5 of the car's tank as built, his 12-14; free ones always, 12-23).</summary>
    public static void UseStrategy(List<BriefingRow> rows, BriefingFacts f, RacePlan? plan, Strategy strategy,
        (double LifePercent, double FullTankL, double S, PitRule Rule) tyres, double spareMinutes = 0)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(f);
        if (plan is not { Stops: > 0 } || Briefing.Stints(plan, f.TankL, strategy, f.SpareL(spareMinutes)) is not { } stints)
        {
            return;
        }
        double full = tyres.FullTankL > 0 ? tyres.FullTankL : f.TankL;
        double age = stints.StartL;
        string Stop(double add, int i)
        {
            bool free = f.Fill is { LitresPerS: > 0 } fill && BoxAheadWatch.Free(tyres.Rule, add / fill.LitresPerS, tyres.S);
            bool change = f.Kind == "road" && (free || BoxAheadWatch.Tyres(age, add, full, tyres.LifePercent, 1));
            age = change ? add : age + add;
            return $"stop {i + 1}: add {Num.F(TenthUp(add), 1)} L" + (change ? ", 4 tyres" : ", fuel only");
        }
        int at = rows.FindIndex(r => r.What == "Fuel to take");
        if (at >= 0)
        {
            rows[at] = rows[at] with { Value = $"{Num.F(TenthUp(stints.StartL), 1)} L" + (stints.StartL >= f.TankL - 0.05 ? " (fill it)" : "") };
        }
        string name = strategy switch
        {
            Strategy.Aggressive => "Even stints: the least fuel in each",
            Strategy.OneStopFewer => "Save a stop: full tanks on a saving burn",
            Strategy.AggressiveTwo => "Full, then even: start full, the other stints equal",
            Strategy.FullThenEvenSpare => $"Full, then even with spare: start full, the other stints equal, {Num.F(spareMinutes, 0)} min spare till the last stop",
            _ => "Full tanks: a splash to finish",
        };
        rows.Insert(Math.Max(0, at + 1), new("Stints", "Thin", string.Join(" · ", stints.AddsL.Select(Stop)), name,
            "Each stop arrives on the reserve; live, Soma works the fill out again from your real burn"));
    }

    /// <summary>Litres up to the next tenth, float noise aside (84.8000001 is 84.8, not 84.9: 12-13, more than the tank).</summary>
    public static double TenthUp(double litres) => Math.Ceiling(Math.Round(litres * 10, 6)) / 10;

    /// <summary>One stop fewer (his, 12-13: "the lap time I need and the burn for it, so I can see if it's possible").</summary>
    public static BriefingRow? OneStopFewerRow(BriefingFacts f, RacePlan? plan, FuelRun? run = null)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (plan is not { Stops: > 0 } || f.PerLap is not { } perLap || f.Typical is not { } typical)
        {
            return null;
        }
        const string what = "Save a stop";
        double box = (f.BoxInS ?? 0) + (f.LaunchS ?? 0);
        if (f.DriveThrough is not { } lane || f.Fill is not { } fill
            || Briefing.OneStopFewer(plan, f.TankL, perLap, typical, lane + box + fill.FixedS, fill.LitresPerS, run) is not { } t)
        {
            return new(what, "Missing", "Not yet", "Needs a stop here (pit test) and this car's fill rate", "The time a stop costs isn't known");
        }
        string stops = plan.Stops == 1 ? "no stop" : plan.Stops == 2 ? "one stop" : $"{plan.Stops - 1} stops";
        return new(what, "Thin", $"{stops}: {Num.F(t.LitresPerLap, 2)} L a lap, {Num.F(t.LitresPerMin, 2)} L/min at {Num.Lap(t.LapS)} or faster",
            $"{Num.F(plan.Stops * f.TankL, 1)} L for the race; the stop saves {Num.F(t.GainS, 0)} s, {Num.F(t.GainS / plan.Laps, 2)} s a lap over {plan.Laps}. "
                + $"You push at {Num.F(perLap / typical * 60, 2)} L/min ({Num.F(perLap, 2)} L at {Num.Lap(typical)}): a {Num.F(t.Cut * 100, 0)} % cut",
            "Pays if you can lap this fast on this burn; a fuel-saving test in practice tells you. Tyres count the same either way");
    }

    /// <summary>Qualifying fuel (his, 12-11; his sheet's count, 12-14): the laps he runs, out lap included, at his green
    /// burn, no reserve.</summary>
    public static BriefingRow QualiRow(BriefingFacts f, QualiPlan? plan, QualiAsk ask)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(ask);
        if (plan is null)
        {
            return new("Qualifying fuel", "Missing", "Not yet", f.PerLap is null ? "Needs your fuel burn here" : "Needs qualifying's length", "Can't be worked out yet");
        }
        string window = ask.WindowEndS > 0
            ? $"{Num.F(ask.Length.Minutes ?? 0, 0)} min ending at {Num.Clock(ask.WindowEndS)}: {Num.Clock(((ask.Length.Minutes ?? 0) * 60) - ask.WindowEndS)}"
            : $"{Num.F(ask.Length.Minutes ?? 0, 0)} min";
        string possible = ask.Length.Laps is null
            ? $"{window} at your {Num.Lap(f.Typical)}, {(ask.LastLapFinishes ? "a lap started before the flag finishes" : "the flag ends it")}: {plan.Possible} laps possible. "
            : $"{plan.Possible} laps possible. ";
        bool known = f.Mine.Burns.Count >= BriefingFacts.KnownLaps;
        return new("Qualifying fuel", known ? "Known" : "Thin", $"{Num.F(Math.Ceiling(plan.FuelL * 10) / 10, 1)} L",
            $"{possible}{plan.Laps} laps, out lap included, × {Num.F(f.PerLap ?? 0, 3)} L = {Num.F(plan.FuelL, 2)} L",
            known ? "Your fuel burn here, 5 or more green laps" : "Your fuel burn here is from under 5 green laps");
    }

    /// <summary>When to leave the box (his sheet, 12-14): from the earliest (more laps than fuelled for, sooner) to the
    /// latest (a lap lost, later), as the session clock shows them. Thin without the pit lane measured here.</summary>
    public static BriefingRow? QualiExitRow(BriefingFacts f, QualiAsk ask, QualiExitPlan? exit, double bufferS)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(ask);
        if (exit is null)
        {
            return null;
        }
        // Leave-by rounded up (a later second would be late); from rounded down.
        string by = Num.Clock(Math.Ceiling(exit.ByS)), from = exit.FromS >= exit.StartS ? $"the start ({Num.Clock(exit.StartS)})" : Num.Clock(Math.Floor(exit.FromS));
        string value = exit.ByS > exit.StartS ? $"at the start ({Num.Clock(exit.StartS)}): too tight for these laps, run one fewer" : $"from {from} to {by}";
        return new("Leave the box", f.DriveThrough is null ? "Thin" : "Known", value,
            $"Your window ends at {Num.Clock(ask.WindowEndS)}; then the laps before the flag at {Num.Lap(f.Typical)}, + {Num.F(f.DriveThrough ?? 0, 0)} s pit drive-through + {Num.F(bufferS, 0)} s buffer",
            f.DriveThrough is null ? "No stops here: the pit drive-through is missing from the sum" : "Pit lane measured here; Soma counts it down in qualifying");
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
        if (rows.Any(r => r.What is "Fill rate" or "Box in and out" && r.Status != "Known"))
        {
            todo.Add(new("Stop test", "", "Two or three stops, driven in, adding different amounts (say 5, 15 and 30 L), no tyres: Soma measures the fill rate, box in and launch.", ""));
        }
        if (rows.Any(r => r.What == "Fuel weight" && r.Status != "Known"))
        {
            todo.Add(new("Fuel plan", "", "Heavy, light, heavy, tyres untouched (30 to 45 min): about 95 L, 2 warm-up laps and 3 counted; 22 L from the garage, the same; then fill up in the pits and 3 more. Soma measures what a kg of fuel costs a lap.", ""));
        }
        if (rows.Any(r => r.What == "Tyre falloff" && r.Status != "Known"))
        {
            todo.Add(new("Tyre plan", "", "One long run on one set, close to a full tank; a race stint counts too. Soma takes the fuel's weight out and measures what each lap on the set costs.", ""));
        }
        if (rows.Any(r => r.What == "Spots 1 and 2" && r.Status != "Known"))
        {
            todo.Add(new("Spots", "", "Drag spot 1 and 2 to where you want the lap calls (Track spots).", ""));
        }
        return todo;
    }

    /// <summary>Fuel weight (12-19, the fuel plan): seconds a lap per kg, the median of his heavy-light-heavy sets here;
    /// strength by how many he has done.</summary>
    private static BriefingRow FuelWeightRow(BriefingFacts f) => f.FuelCosts.Count == 0
        ? new("Fuel weight", "Missing", $"Not measured: {Num.F(f.FuelCostUsed, 3)} s a lap per kg is a guess", "The fuel plan in practice",
            "No heavy-light-heavy runs of yours here")
        : new("Fuel weight", f.FuelCosts.Count >= f.RunPlanKnown ? "Known" : "Thin",
            $"{Num.F(f.FuelCostUsed, 3)} s a lap per kg · {Num.F(f.FuelCostUsed * 50, 1)} s a lap for 50 kg",
            BriefingFacts.Count(f.FuelCosts.Count, "fuel plan"), "The light run against the heavy runs either side");

    /// <summary>Tyre falloff (12-19, the tyre plan): seconds a lap lost per lap on the set, fuel taken out; Thin while the
    /// fuel cost is the guess.</summary>
    private static BriefingRow TyreFalloffRow(BriefingFacts f) => Briefing.Median(f.TyreFalloffs) is not { } slope
        ? new("Tyre falloff", "Missing", "Not measured", "The tyre plan, or a race stint", "No long runs of yours here")
        : new("Tyre falloff", f.TyreFalloffs.Count >= f.RunPlanKnown && f.FuelCostMeasured ? "Known" : "Thin",
            $"{Num.F(slope, 3)} s a lap per lap on the set · {Num.F(slope * 20, 1)} s a lap after 20 laps",
            BriefingFacts.Count(f.TyreFalloffs.Count, "long run"),
            f.FuelCostMeasured ? "Fuel weight taken out at the measured cost" : $"Fuel weight taken out at the guess, {Num.F(f.FuelCostUsed, 3)} s a lap per kg");

    /// <summary>The fill rate: this car's only, fitted from his fuel-only stops in it (his call, 12-11).</summary>
    private static BriefingRow FillRow(BriefingFacts f) => f.Fill switch
    {
        null => new("Fill rate", "Missing", "Not measured for this car", "A fill test in practice", "No fuel-only stops of yours in this car"),
        { } fill => new("Fill rate", fill.Stops >= 3 ? "Known" : "Thin", $"{Num.F(fill.FixedS, 1)} s + litres ÷ {Num.F(fill.LitresPerS, 1)} L/s",
            BriefingFacts.Count(fill.Stops, "fuel-only stop") + " in this car",
            fill.Stops >= 3 ? "Fitted from 3 or more of your fuel-only stops in this car" : "Fitted from only 2 stops: one slow stop moves it"),
    };

    /// <summary>Box in and launch: this car's only, from his stops in it (his call, 12-11).</summary>
    private static BriefingRow BoxRow(BriefingFacts f) => f.Box.Count switch
    {
        0 => new("Box in and out", "Missing", "Not measured for this car", "Any stop in practice", "No clean stops of yours in this car (driven in, one halt, no reversing)"),
        var n => new("Box in and out", n >= 3 ? "Known" : "Thin", $"Into the box {Num.F(f.BoxInS ?? 0, 1)} s · launch {Num.F(f.LaunchS ?? 0, 1)} s",
            BriefingFacts.Count(n, "stop") + " in this car, beyond the same distance at the limit",
            n >= 3 ? "3 or more of your clean stops in this car" : "Only 1 or 2 clean stops: one slow stop moves it"),
    };

    private static BriefingRow RaceRow(BriefingFacts f, RaceLength length, RacePlan plan)
    {
        if (length.Laps is { } laps)
        {
            return new("Race", "Known", $"{laps} laps", "From the session", "A lap race: its length is fixed");
        }
        if (f.OverallLeaderLapS is { } overall && length.Minutes is { } min)
        {
            int leaderLaps = Briefing.TimedLaps(min * 60, overall, null).Laps;
            return new BriefingRow("Race", "Known", $"{Num.F(min, 0)} min: {plan.Laps} laps",
                $"The overall leader runs {leaderLaps} laps at {Num.Lap(overall)}, done at {Num.Clock(leaderLaps * overall)}; you, at {Num.Lap(f.Typical)}, finish the lap you're on then",
                "Multiclass: the fastest class's lap you gave ends the race");
        }
        string pace = f.LeadersLap is { } lead ? $"leaders' {Num.Lap(lead)} (P1–P3 here)" : $"leaders' about {Num.Lap(Briefing.LeadersLap(f.Inputs()))} (your pace less {Num.F(f.Gap * 100, 1)} %)";
        return new BriefingRow("Race", f.LeadersLap is null ? "Thin" : "Known", $"{Num.F(length.Minutes ?? 0, 0)} min: {plan.Laps} laps", $"At the {pace}, the leader's lap after the clock included",
            f.LeadersLap is null ? "No races here: the leaders' pace is estimated from yours" : "The leaders' pace in your races here")
        {
            Evidence = BriefingEvidence.TimedRace(f, length, plan),
        };
    }

    private static BriefingRow Laps(string what, int count, string value) =>
        new(what, count >= BriefingFacts.KnownLaps ? "Known" : count > 0 ? "Thin" : "Missing", value, BriefingFacts.Count(count, "green lap"),
            count >= BriefingFacts.KnownLaps ? "5 or more green laps here" : count > 0 ? "Under 5 green laps here: one odd lap moves it" : "No green laps here yet");

    private static BriefingRow Laps(BriefingFacts f, string what, int count, string value) =>
        Laps(what, count, value) with { Source = BriefingFacts.Count(count, $"{f.Condition} green lap") };

    public static string Result(RaceStats s) =>
        s.Race.Finish is { } p ? $"P{p} of {s.Race.FieldSize ?? 0}" + (s.Race.IRatingChange is { } ir ? $" ({(ir >= 0 ? "+" : "")}{Num.F(ir, 0)})" : "") : "no result";
}
