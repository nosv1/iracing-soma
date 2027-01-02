namespace Soma.App;

/// <summary>What the briefing tab asks for: a track and car, and the race's length when he typed it.</summary>
internal sealed record BriefingAsk(int TrackId, int CarId, int? Laps, double? Minutes, bool Wet = false)
{
    /// <summary>Qualifying's length when he typed it (12-11, his: quali fuel too).</summary>
    public RaceLength? Quali { get; init; }

    /// <summary>The pit rules he picked (12-23); null: the loaded session's, else fuel then tyres.</summary>
    public PitRule? PitRule { get; init; }

    /// <summary>Qualifying's last lap (12-14, his): true = a lap started before the flag finishes (league); false = the
    /// flag ends it (official).</summary>
    public bool QualiLastLapFinishes { get; init; } = true;

    /// <summary>The qualifying laps he'll run, out lap included (his up/down, 12-14); null = all possible.</summary>
    public int? QualiRun { get; init; }

    /// <summary>The session clock (seconds left) when his qualifying window ends (12-14: split sessions); 0 = the end.</summary>
    public double QualiWindowEndS { get; init; }

    /// <summary>The fastest class's lap (12-14, multiclass: the overall leader ends a timed race); null: his class.</summary>
    public double? OverallLeaderLapS { get; init; }

    /// <summary>The tank this event allows, as he typed it (12-14); null: the session's or races.db's.</summary>
    public double? TankL { get; init; }

    /// <summary>Laps of fuel burnt before the green, as he typed it (12-19: some races run a full formation lap); null:
    /// measured from his races, else the default for the kind of track.</summary>
    public double? BeforeGreenLaps { get; init; }
}

/// <summary>One race, read once: the leaders' (P1–P3) and winner's typical laps, his, and the laps of fuel he used
/// before the green.</summary>
internal sealed record RaceStats(DbRace Race, double? LeadersLapS, double? WinnerLapS, double? MyLapS, double? LapsBeforeGreen)
{
    /// <summary>The typical laps of the first three home in his car, P1 first (the leaders' pace is their average).</summary>
    public List<double> LeaderLaps { get; init; } = [];

    /// <summary>How the laps before green were worked out; null when they couldn't be.</summary>
    public GreenFuel? Green { get; init; }

    /// <summary>Road, short oval (under 1700 m: Langley, South Boston, Lanier) or oval: laps before green differ by kind.</summary>
    public string Kind => Race.Category != "Oval" ? "road" : Race.TrackLengthM is > 0 and < 1700 ? "short oval" : "oval";
}

/// <summary>Fuel at the start, at his first line, and a green lap (the median of his first green burns, listed):
/// laps before green = (start − at the line − a lap) ÷ a lap (12-11, his).</summary>
internal sealed record GreenFuel(double StartL, double AtLineL, double LapL, List<double> Burns)
{
    public double Laps => (StartL - AtLineL - LapL) / LapL;
}

/// <summary>His laps at one track and car: green lap times and fuel burns, oldest first, each with where it came from;
/// and the slow-lap line that dropped starts, out laps and mistakes.</summary>
internal sealed record MyLaps(List<Point> TimePoints, List<Point> BurnPoints)
{
    public List<double> Times => [.. TimePoints.Select(p => p.Value)];

    public List<double> Burns => [.. BurnPoints.Select(p => p.Value)];

    /// <summary>Green laps slower than this were dropped; 0 when there were none.</summary>
    public double SlowLimitS { get; init; }

    public int Dropped { get; init; }

    /// <summary>Laps left out as saving laps (12-29).</summary>
    public int Saving { get; init; }
}

/// <summary>The race briefing's data (Chris, 12-11): races.db read for one track and car, then
/// <see cref="Briefing.Plan"/> on it. Opened per request; a database that can't be read is the caller's error.
/// <paramref name="live"/>: the session iRacing has loaded, if any; its track and car are listed even before races.db
/// has them, and its tank, kind and lengths are used for it (12-11, his: automatic on joining).</summary>
internal sealed class BriefingSource(string dbPath, Func<LiveCombo?>? live = null)
{
    /// <summary>A lap slower than this times his median green lap here is a start, an out lap or a mistake.</summary>
    public const double SlowLapFactor = 1.07;

    /// <summary>A lap burning more than this share under his median litres a minute here was a saving lap (his, 12-29: his
    /// lift-and-coast test at Motegi moved his typical lap 1:48.65 to 1:49.14 and his burn 3.32 to 3.30): not his pace or burn.</summary>
    public const double DefaultSavingPercent = 2;

    /// <summary>Green laps a race car needs before its typical lap counts.</summary>
    public const int MinRaceLaps = 5;

    public object Options()
    {
        using var db = new RaceDb(dbPath);
        var combos = BriefingData.Combos(db).Select(r => new
        {
            trackId = BriefingData.Int(r[0]),
            track = r[2] is string config && config.Length > 0 ? $"{r[1]} · {config}" : r[1],
            carId = BriefingData.Int(r[3]),
            car = r[4],
            sessions = BriefingData.Int(r[5]),
        }).ToList();
        if (live?.Invoke() is { } now && !combos.Any(c => c.trackId == now.TrackId && c.carId == now.CarId))
        {
            combos.Insert(0, new { trackId = (int?)now.TrackId, track = (object?)now.Track, carId = (int?)now.CarId, car = (object?)now.Car, sessions = (int?)0 });
        }
        return combos;
    }

    /// <summary>The run plans' rules from his settings.</summary>
    public static RunPlanRules RulesOf(SomaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new RunPlanRules(settings.RunMinLaps, settings.FuelPlanGapKg, settings.TyrePlanMinLaps);
    }

    /// <summary>His runs at a track and car, session by session, as the Debrief splits them, at a fuel cost.</summary>
    private static List<IReadOnlyList<DebriefRun>> RunsAt(List<List<DebriefLap>> sessions, double fuelCostSPerKg, double slowPercent) =>
        [.. sessions.Select(s => (IReadOnlyList<DebriefRun>)Debrief.Runs(s, fuelCostSPerKg, slowPercent))];

    /// <summary>The fuel cost his fuel plans measured at a track and car (the median); null when none. The briefing and the
    /// Debrief both use it over the placeholder setting (12-19: one number everywhere).</summary>
    public static double? MeasuredFuelCost(RaceDb db, int trackId, int carId, RunPlanRules rules, double slowPercent)
    {
        ArgumentNullException.ThrowIfNull(db);
        // A run's median lap and fuel don't depend on the fuel cost, so any cost splits them the same.
        return Briefing.Median(RunPlans.FuelCosts(RunsAt(BriefingData.RunLaps(db, trackId, carId), 0, slowPercent), rules));
    }

    /// <summary>The run plans' measurements here (12-19): the fuel cost from his heavy-light-heavy runs, else the
    /// placeholder setting; the tyre falloff, the Debrief's tyre cost at that fuel cost.</summary>
    private static BriefingFacts WithRunPlans(BriefingFacts facts, List<List<DebriefLap>> sessions, SomaSettings settings)
    {
        RunPlanRules rules = RulesOf(settings);
        List<double> costs = RunPlans.FuelCosts(RunsAt(sessions, 0, settings.DebriefSlowPercent), rules);
        double cost = Briefing.Median(costs) is { } measured ? Math.Max(0, measured) : settings.FuelCostSPerKg;
        return facts with
        {
            FuelCosts = costs,
            TyreFalloffs = RunPlans.TyreFalloffs(RunsAt(sessions, cost, settings.DebriefSlowPercent), rules),
            FuelCostUsed = cost,
            RunPlanKnown = settings.RunPlanKnown,
        };
    }

    public BriefingReport Report(BriefingAsk ask, SomaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(ask);
        ArgumentNullException.ThrowIfNull(settings);
        using var db = new RaceDb(dbPath);
        MyLaps mine = Mine(BriefingData.MyLaps(db, ask.TrackId, ask.CarId), ask.Wet, settings.SavingLapPercent);
        List<RaceStats> all = [.. BriefingData.Races(db, 0, 0).Take(BriefingData.MaxRaces).Select(r => Stats(db, r, ask.Wet))];
        HashSet<(string, int, int)> hereKeys = [.. BriefingData.Races(db, ask.TrackId, ask.CarId).Select(r => (r.Recording, r.SubsessionId, r.SessionNum))];
        List<RaceStats> here = [.. all.Where(s => hereKeys.Contains((s.Race.Recording, s.Race.SubsessionId, s.Race.SessionNum)))];
        List<(string When, double Litres, double StoppedS)> fuelStops = BriefingData.FuelStops(db, ask.CarId);
        object?[]? combo = BriefingData.Combos(db).FirstOrDefault(r => BriefingData.Int(r[0]) == ask.TrackId && BriefingData.Int(r[3]) == ask.CarId);
        LiveCombo? now = LiveFor(ask);
        // Multiclass (01-01, his): the fastest class's lap from qualifying unless he typed one.
        FastestClassLap? fromQuali = ask.OverallLeaderLapS is null ? FastestClassLap.From(now?.Info, settings.FastestClassRacePercent) : null;
        List<Point> driveThroughs = BriefingData.DriveThroughs(db, ask.TrackId);
        // The tank this event allows: his when he typed it (12-14, his: "a setting to edit the tank size"), else the session's,
        // else the last one races.db has here.
        double eventTank = ask.TankL ?? (now is { TankL: > 0 } ? now.TankL : BriefingData.Dbl(combo?[7]) ?? 0);
        BriefingFacts facts = new BriefingFacts(mine, here, all, driveThroughs, eventTank,
            now?.Kind ?? KindOf(combo), settings.TrackSpots.ContainsKey(ask.TrackId))
        {
            Wet = ask.Wet,
            BeforeGreenAsked = ask.BeforeGreenLaps,
            OverallLeaderLapS = ask.OverallLeaderLapS ?? fromQuali?.LapS,
            FromQuali = fromQuali,
            FillStops = fuelStops,
            Fill = Briefing.FitFill([.. fuelStops.Select(s => (s.Litres, s.StoppedS))]),
            Box = BriefingData.BoxTimes(db, ask.CarId),
        };
        facts = WithRunPlans(facts, BriefingData.RunLaps(db, ask.TrackId, ask.CarId), settings);
        // The tank as built for the tyre rule (his, 12-13: tyres over half of it): the session's, else the car's biggest
        // tank in races.db (12-14: the Glen's 84.8 L BWRL cap took tyres on a 51 L fill; the Merc is 106 L).
        double fullTank = now is { FullTankL: > 0 } live ? live.FullTankL : BriefingData.CarTankL(db, ask.CarId) ?? 0;
        RaceLength length = LengthFor(ask, here, now?.Race);
        PitRule rule = ask.PitRule ?? now?.PitRule ?? PitRule.FuelThenTyres;
        double tyresS = rule == PitRule.Together ? settings.TogetherTyresS : settings.BoxAheadTyresS;
        RaceLength quali = ask.Quali ?? Given(now?.Quali) ?? (BriefingData.LastQualifying(db, ask.TrackId, ask.CarId) is var (ql, qs) && (ql is not null || qs is not null)
            ? new RaceLength(ql, ql is null ? qs / 60 : null) : new RaceLength(null, null));
        double reserve = FuelWatch.Reserve(settings.FuelSpareLaps, extraLap: facts.Kind != "road"); // a timed race's is in the plan's laps
        RacePlan? plan = Briefing.Plan(facts.RaceInputs() with { MarginL = MarginL(facts, settings), OverPercent = settings.FuelBurnOverPercent }, length, reserve, StopCosts.Measured with
        {
            BoxInS = facts.BoxInS ?? 0,
            LaunchS = facts.LaunchS ?? 0,
            FillFixedS = facts.Fill?.FixedS ?? 0,
            LitresPerS = facts.Fill?.LitresPerS ?? 0,
        });
        BriefingReport report = BriefingReport.Build(facts, length, plan, reserve);
        List<StrategyLine> strategies = StrategiesFor(facts, plan, settings, (fullTank, tyresS, rule));
        StrategyLine? picked = strategies.Find(s => s.Strategy == settings.Strategy && s.Costed == settings.StrategyCosted);
        BriefingRows.UseStrategy(report.Plan, facts, plan, settings.Strategy, picked, settings.StrategySpareMinutes);
        if (BriefingRows.OneStopFewerRow(facts, plan, new FuelRun(facts.BeforeGreen.Laps, MarginL(facts, settings))) is { } fewer)
        {
            report.Plan.Add(fewer);
        }
        if (BriefingRows.BoxAheadRow(facts, plan, picked, tyresS, settings.BoxAheadMarginS) is { } boxAhead)
        {
            report.Plan.Add(boxAhead);
        }
        if (BriefingRows.SafetyRow(now?.Info, length, plan, settings.DesiredSafetyRating) is { } safety)
        {
            report.Plan.Add(safety);
        }
        var qAsk = new QualiAsk(quali, ask.QualiLastLapFinishes, ask.QualiRun, ask.QualiWindowEndS);
        QualiPlan? qPlan = Briefing.QualiFuel(qAsk, facts.PerLap, facts.Typical);
        QualiExitPlan? qExit = qPlan is null || facts.Typical is not { } qLap ? null
            : Briefing.QualiExit(qAsk with { Run = qPlan.Laps }, qPlan, new QualiExitCosts(qLap, facts.DriveThrough ?? 0, settings.QualiExitBufferS));
        return report with
        {
            Head = report.Head with { Safety = BriefingRows.Allows(now?.Info, report.Head.RaceLaps, settings.DesiredSafetyRating) },
            TankL = facts.TankL,
            FullTankL = fullTank,
            BeforeGreenLaps = facts.BeforeGreen.Laps,
            LitresPerLap = facts.PerLap,
            QualiLaps = quali.Laps,
            QualiMinutes = quali.Minutes,
            QualiFuel = BriefingRows.QualiRow(facts, qPlan, qAsk),
            QualiPossible = qPlan?.Possible,
            QualiRun = qPlan?.Laps,
            QualiExit = BriefingRows.QualiExitRow(facts, qAsk, qExit, settings.QualiExitBufferS),
            QualiLeaveByS = qExit is null || qExit.ByS > qExit.StartS ? null : Math.Ceiling(qExit.ByS),
            Strategy = settings.Strategy,
            StrategyCosted = settings.StrategyCosted,
            Strategies = strategies,
            PitRule = rule,
            TypicalLapS = facts.Typical,
            QualiLeaderLapS = FastestClassLap.From(now?.Info, settings.FastestClassRacePercent)?.LapS,
            Confirmed = settings.StrategyConfirmed?.Holds(ask.TrackId, ask.CarId) == true || settings.RacePlans.Any(p => p.Is(ask.TrackId, ask.CarId)),
        };
    }

    /// <summary>The litres each stint reaches the box with, as the box call: road in litres, ovals in laps of his burn.</summary>
    private static double MarginL(BriefingFacts f, SomaSettings settings) =>
        f.Kind == "road" ? settings.FuelRoadMarginL : settings.FuelOvalMarginLaps * (f.PerLap ?? 0);

    /// <summary>The strategies for the charts: needs a stop, his lap and burn here, the drive-through and the fill rate.</summary>
    private static List<StrategyLine> StrategiesFor(BriefingFacts f, RacePlan? plan, SomaSettings settings,
        (double FullTankL, double TyresS, PitRule Rule) tyres)
    {
        double fullTankL = tyres.FullTankL;
        if (plan is not { Stops: > 0 } || f.Typical is not { } typical || f.PerLap is not { } perLap
            || f.DriveThrough is not { } lane || f.Fill is not { } fill)
        {
            return [];
        }
        double box = (f.BoxInS ?? 0) + (f.LaunchS ?? 0);
        var stop = new StopModel(lane + box + fill.FixedS, fill.LitresPerS, tyres.TyresS, f.Kind == "road",
            fullTankL > 0 ? fullTankL : f.TankL, settings.TyreLifePercent, tyres.Rule);
        // Stints run as the live box call would (12-19): the formation burnt first, each stint to the box with the margin.
        double marginL = MarginL(f, settings);
        return Briefing.Compare(plan, f.TankL, typical, perLap, stop,
            new FuelRun(f.BeforeGreen.Laps, marginL)
            {
                SpareL = f.SpareL(settings.StrategySpareMinutes),
                // The box call's reserve at each stop (12-29): its spare laps (an oval's overtime lap; a timed race's extra lap is
                // in the plan's laps) and the burn over the measured on the laps after.
                Reserve = new StopReserve(FuelWatch.Reserve(settings.FuelSpareLaps, extraLap: f.Kind != "road"), settings.FuelBurnOverPercent),
            },
            // The costed twins (12-29, his): the fuel cost the briefing uses and his falloff here (none measured: none).
            LapCosts.Of(f.FuelCostUsed, Briefing.Median(f.TyreFalloffs)));
    }

    /// <summary>A length that says something (laps or minutes); else null.</summary>
    private static RaceLength? Given(RaceLength? length) => length is { } l && (l.Laps is not null || l.Minutes is not null) ? l : null;

    /// <summary>The loaded session when it's the asked track and car; else null.</summary>
    private LiveCombo? LiveFor(BriefingAsk ask) => live?.Invoke() is { } l && l.Is(ask.TrackId, ask.CarId) ? l : null;

    /// <summary>The track's kind from its events row (category, length), as <see cref="RaceStats.Kind"/>.</summary>
    private static string KindOf(object?[]? combo) =>
        combo?[8] as string != "Oval" ? "road" : BriefingData.Dbl(combo?[9]) is > 0 and < 1700 ? "short oval" : "oval";

    /// <summary>The length he typed, else the loaded session's race, else the last race's here.</summary>
    private static RaceLength LengthFor(BriefingAsk ask, List<RaceStats> here, RaceLength? session)
    {
        if (ask.Laps is > 0 || ask.Minutes is > 0)
        {
            return new RaceLength(ask.Laps is > 0 ? ask.Laps : null, ask.Laps is > 0 ? null : ask.Minutes);
        }
        if (Given(session) is { } s)
        {
            return s;
        }
        DbRace? last = here.Count > 0 ? here[^1].Race : null;
        return last switch
        {
            { LapsTotal: > 0 } => new RaceLength(last.LapsTotal, null),
            { TimeTotalS: > 0 } => new RaceLength(null, last.TimeTotalS / 60),
            _ => new RaceLength(null, null),
        };
    }

    /// <summary>His green lap times in the asked condition (starts, out laps and mistakes dropped) and burns (lap to
    /// next lap, green, same condition).</summary>
    /// <summary>His green burn at one track and car, dry or wet: the briefing's Fuel line (the median of his green
    /// burns there); null without one. The live fuel call starts from it (12-12).</summary>
    public double? LitresPerLap(int trackId, int carId, bool wet, double savingPercent = DefaultSavingPercent)
    {
        using var db = new RaceDb(dbPath);
        return Briefing.Median(Mine(BriefingData.MyLaps(db, trackId, carId), wet, savingPercent).Burns);
    }

    /// <summary>His typical green lap here (the middle 3 of his last 5); null without one.</summary>
    public double? TypicalLapS(int trackId, int carId, bool wet, double savingPercent = DefaultSavingPercent)
    {
        using var db = new RaceDb(dbPath);
        return Briefing.MiddleOfLast(Mine(BriefingData.MyLaps(db, trackId, carId), wet, savingPercent).Times);
    }

    /// <summary>His stop at one track and car (the box-ahead call, 12-13): the briefing's drive-through (his, at the
    /// track), box in and launch (his, in the car), and fill (his fuel-only stops in the car). Null without a drive-through
    /// or a fill rate; box in and launch count 0 until measured.</summary>
    /// <summary>Pit entry and exit here from races.db (12-14), the median of every stop, and the clock at the exit
    /// (stops recorded from 12-14 on); null each with under 3.</summary>
    public PitPrior PitPositions(int trackId)
    {
        using var db = new RaceDb(dbPath);
        (List<double> entries, List<double> exits, List<double> exitEsts) = BriefingData.PitPositions(db, trackId);
        double? est = exitEsts.Count < 3 ? null : exitEsts.Order().ElementAt(exitEsts.Count / 2);
        return new PitPrior(Session.MedianPct(entries), Session.MedianPct(exits), est);
    }

    public StopPrior? Stop(int trackId, int carId)
    {
        using var db = new RaceDb(dbPath);
        double? lane = Briefing.Median([.. BriefingData.DriveThroughs(db, trackId).Select(p => p.Value)]);
        FillRate? fill = Briefing.FitFill([.. BriefingData.FuelStops(db, carId).Select(s => (s.Litres, s.StoppedS))]);
        if (lane is not { } d || fill is not { LitresPerS: > 0 } f)
        {
            return null;
        }
        List<(string When, double BoxInS, double LaunchS)> box = BriefingData.BoxTimes(db, carId);
        double boxIn = Briefing.Median([.. box.Select(b => b.BoxInS)]) ?? 0, launch = Briefing.Median([.. box.Select(b => b.LaunchS)]) ?? 0;
        return new StopPrior(d + boxIn + launch + f.FixedS, f.LitresPerS);
    }

    private static MyLaps Mine(List<DbLap> laps, bool wet, double savingPercent)
    {
        HashSet<DbLap> saving = SavingLaps(laps, wet, savingPercent);
        List<Point> green = [.. laps.Where(l => l.Green && l.Wet == wet && l.TimeS is > 0 && !saving.Contains(l)).Select(l => PointOf(l, l.TimeS!.Value))];
        double limit = (Briefing.Median([.. green.Select(p => p.Value)]) ?? 0) * SlowLapFactor;
        List<Point> times = [.. green.Where(p => p.Value <= limit)];
        var burns = new List<Point>();
        for (int i = 1; i < laps.Count; i++)
        {
            DbLap prev = laps[i - 1], cur = laps[i];
            if (cur.Green && cur.Wet == wet && cur.Recording == prev.Recording && cur.SubsessionId == prev.SubsessionId
                && cur.SessionNum == prev.SessionNum && cur.Lap == prev.Lap + 1
                && prev.FuelL - cur.FuelL is > 0 and < 20 and { } burn && !saving.Contains(prev))
            {
                burns.Add(PointOf(cur, burn));
            }
        }
        return new MyLaps(times, burns) { SlowLimitS = limit, Dropped = green.Count - times.Count, Saving = saving.Count };
    }

    /// <summary>His saving laps (12-29, <see cref="DefaultSavingPercent"/>): each lap's burn (its fuel at the line less the next
    /// lap's) over its time, litres a minute, against the median of them all here; more than <paramref name="percent"/> under it.</summary>
    internal static HashSet<DbLap> SavingLaps(List<DbLap> laps, bool wet, double percent)
    {
        var rates = new List<(DbLap Lap, double PerMin)>(laps.Count);
        for (int i = 1; i < laps.Count; i++)
        {
            DbLap prev = laps[i - 1], cur = laps[i];
            if (prev.Green && prev.Wet == wet && prev.TimeS is > 0 and { } s && cur.Recording == prev.Recording
                && cur.SubsessionId == prev.SubsessionId && cur.SessionNum == prev.SessionNum && cur.Lap == prev.Lap + 1
                && prev.FuelL - cur.FuelL is > 0 and < 20 and { } burn)
            {
                rates.Add((prev, burn / s * 60));
            }
        }
        if (percent <= 0 || Briefing.Median([.. rates.Select(r => r.PerMin)]) is not { } median)
        {
            return [];
        }
        return [.. rates.Where(r => r.PerMin < median * (1 - (percent / 100))).Select(r => r.Lap)];
    }

    private static Point PointOf(DbLap lap, double value) => new(BriefingData.When(lap.Recording, lap.Session), lap.Lap, value);

    /// <summary>One race's leaders, winner and his pace in the asked condition, and his fuel before the green. The
    /// leaders and winner are the first three home in his car (multi-class fields, 12-11: his rule, no other car's data).</summary>
    private static RaceStats Stats(RaceDb db, DbRace race, bool wet)
    {
        List<DbLap> laps = BriefingData.RaceLaps(db, race);
        Dictionary<int, string> models = BriefingData.RaceCars(db, race);
        string? mine = models.GetValueOrDefault(race.MyCarIdx);
        Dictionary<int, List<DbLap>> byCar = laps.GroupBy(l => l.CarIdx).ToDictionary(g => g.Key, g => g.ToList());
        List<(int Car, int Finish)> finishers = [.. byCar
            .Where(kv => mine is null || models.GetValueOrDefault(kv.Key) == mine)
            .Select(kv => (Car: kv.Key, Finish: kv.Value[^1].Position))
            .Where(f => f.Finish > 0).OrderBy(f => f.Finish)];
        double? Typical(int car) => byCar.TryGetValue(car, out List<DbLap>? l)
            && l.Where(x => x.Lap > 1 && x.Green && x.Wet == wet && x.TimeS is > 0).Select(x => x.TimeS!.Value).ToList() is { Count: >= MinRaceLaps } t
            ? Briefing.Median(t) : null;
        List<double> leaders = [.. finishers.Take(3).Select(f => Typical(f.Car)).OfType<double>()];
        double? winner = finishers.Count > 0 ? Typical(finishers[0].Car) : null;
        GreenFuel? green = BeforeGreen(race, byCar.GetValueOrDefault(race.MyCarIdx) ?? []);
        return new RaceStats(race, leaders.Count > 0 ? leaders.Average() : null, winner, Typical(race.MyCarIdx), green?.Laps)
        {
            LeaderLaps = leaders,
            Green = green,
        };
    }

    /// <summary>Fuel at the start, less fuel at his first line, less one green lap: in laps (12-11, his).</summary>
    private static GreenFuel? BeforeGreen(DbRace race, List<DbLap> mine)
    {
        DbLap? first = mine.FirstOrDefault(l => l.Lap == 1);
        List<double> burns = [];
        for (int i = 1; i < mine.Count && burns.Count < 5; i++)
        {
            if (mine[i].Lap >= 2 && mine[i].Green && mine[i - 1].FuelL - mine[i].FuelL is > 0 and < 20 and { } b)
            {
                burns.Add(b);
            }
        }
        if (race.FuelStartL is not { } start || first?.FuelL is not { } atLine || Briefing.Median(burns) is not { } lap)
        {
            return null;
        }
        var green = new GreenFuel(start, atLine, lap, burns);
        return green.Laps is >= 0 and < 10 ? green : null;
    }
}
