namespace Soma;

/// <summary>What races.db knows for one track and car, as the briefing's math needs it. Null = not known.</summary>
/// <param name="TypicalLapS">His typical green lap: the middle 3 of his last 5 (his rule, 12-10).</param>
/// <param name="LitresPerLap">His green burn, the same middle 3 of 5.</param>
/// <param name="LeadersLapS">P1–P3's typical lap in races here.</param>
/// <param name="FastestLeaderLapS">The fastest race leader's typical lap here: the pace a leader has held.</param>
/// <param name="GapToWinner">How much slower than the winner he usually is, all races (12-11: 0.012).</param>
/// <param name="LapsBeforeGreen">Laps of fuel used before the green: this track's, else its kind's.</param>
/// <param name="DriveThroughS">Pit lane at the limit, no stop, from his stops here (every car's until he has 3).</param>
/// <param name="OverallLeaderLapS">Multiclass (12-14): the fastest class's lap, as he typed it or from qualifying (01-01); the overall leader ends
/// the race, and he runs the laps he can start before it finishes.</param>
internal sealed record BriefingInputs(
    double? TypicalLapS, double? BestLapS, double? LitresPerLap, double TankL,
    double? LeadersLapS, double? FastestLeaderLapS, double GapToWinner,
    double LapsBeforeGreen, double? DriveThroughS, double? OverallLeaderLapS = null)
{
    /// <summary>The litres each stint reaches the box with (the box call's margin, 12-19); with it, a tank runs whole laps.</summary>
    public double MarginL { get; init; }

    /// <summary>The box call's burn over the measured, percent, on the laps after a stop (12-29): the last tank must hold its laps
    /// at that burn and the spare, as the box call fills it.</summary>
    public double OverPercent { get; init; }
}

/// <summary>The race's length: laps, or minutes for a timed race.</summary>
internal sealed record RaceLength(int? Laps, double? Minutes)
{
    public bool IsTimed => Laps is null && Minutes is > 0;
}

/// <summary>The briefing's numbers (Chris, 12-11). <paramref name="ExtraLapAtS"/>: in a timed race, the leader's lap
/// that brings one more lap; <paramref name="ExtraLapPossible"/>: a leader here has held it. <paramref name="FuelLaps"/>
/// counts that lap when it's possible. <paramref name="LapsAfterStops"/>: the laps once the stops are taken off.</summary>
internal sealed record RacePlan(
    int Laps, double? ExtraLapAtS, bool ExtraLapPossible, int FuelLaps, double FuelL,
    int Stops, double StopS, int LapsAfterStops);

/// <summary>Seconds a stop costs beyond pit lane at the limit, and the fill: <paramref name="FillFixedS"/> + litres ÷
/// <paramref name="LitresPerS"/>, 0 when not measured for this car (his call, 12-11: another car's rate means nothing).</summary>
internal sealed record StopCosts(double BoxInS, double LaunchS, double FillFixedS, double LitresPerS)
{
    /// <summary>Nothing known: box in, launch and fill each come from his stops in the car (12-11, his rule).</summary>
    public static readonly StopCosts Measured = new(0, 0, 0, 0);
}

/// <summary>Qualifying as he sets it (12-14): its length, whether a lap under way at the flag may finish (league) or
/// the flag ends it (official), the laps he'll run (null: all possible), and the clock (seconds left) when his window
/// ends (12-14: a split session runs one class after another; 0 = the session's end).</summary>
internal sealed record QualiAsk(RaceLength Length, bool LastLapFinishes = true, int? Run = null, double WindowEndS = 0);

/// <summary>What leaving the box costs (his sheet, 12-14): his lap, the pit drive-through, his buffer.</summary>
internal sealed record QualiExitCosts(double LapS, double PitDtS, double BufferS);

/// <summary>When to leave the box, as session-clock times (seconds left): from <paramref name="FromS"/> (earlier is more
/// laps than he fuelled for) to <paramref name="ByS"/> (later loses a lap); <paramref name="StartS"/> the session's start.</summary>
internal sealed record QualiExitPlan(double FromS, double ByS, double StartS);

/// <summary>Qualifying's bottom line (12-14, his sheet): laps possible (out lap included), laps run, fuel.</summary>
internal sealed record QualiPlan(int Possible, int Laps, double FuelL);

/// <summary>His race strategies (12-13, from his endurance sheet): conservative (full tanks, a splash to finish),
/// aggressive (the fewest stops, equal stints, the least fuel in each), and one stop fewer (full tanks on a saving burn);
/// aggressive two (12-14): one stint on a full tank, the start, and the rest equal; and that with a spare (12-27, his:
/// "full then even with margin", the default). In his order on the bars (12-27); saved by name, so the order is free.</summary>
internal enum Strategy
{
    FullTanks,
    AggressiveTwo,
    FullThenEvenSpare,
    Aggressive,
    OneStopFewer,
}

/// <summary>A stop in a strategy: litres added, tyres or not, seconds against driving by.</summary>
internal sealed record StopCost(double Litres, bool Tyres, double Seconds);

/// <summary>One strategy for the briefing's charts (12-13, his): its lap, each stint's laps and fuel, each stop, and
/// the race's time (laps × lap + the stops).</summary>
internal sealed record StrategyLine(Strategy Strategy, double LapS, IReadOnlyList<int> StintLaps, IReadOnlyList<double> FuelL,
    IReadOnlyList<StopCost> Stops, double TotalS)
{
    /// <summary>Fuel in the tank at the milestones (his, 12-19): at the green, arriving in the box at each stop, and
    /// across the finish line; negative is short.</summary>
    public double GreenL { get; init; }

    public IReadOnlyList<double> ArriveL { get; init; } = [];

    public double FinishL { get; init; }

    /// <summary>Each stop's fuel window (his, 12-27: "a hint at where the fuel window begins" on the strategy bars): the first
    /// lap it can be made at the end of without adding a stop, the earlier stops as planned; at most its planned lap.</summary>
    public IReadOnlyList<int> WindowOpenLaps { get; init; } = [];

    /// <summary>The costed twin (12-29, his): the same stints and fuel, the tyres chosen by price, the total with the fuel's
    /// weight and the tyres' wear against his baseline (<see cref="LapCosts"/>).</summary>
    public bool Costed { get; init; }

    /// <summary>A costed line's fuel weight and tyre wear, seconds against the baseline (below it, negative); 0 on a plain one.</summary>
    public double FuelS { get; init; }

    public double WearS { get; init; }

    /// <summary>The falloff a costed line was priced with, seconds a lap per lap on the set: a saved costed pick keeps it, so the
    /// live box call prices its tyres as the briefing did (12-29). 0 on a plain line.</summary>
    public double TyreSPerLap { get; init; }
}

/// <summary>How a strategy's fuel turns into laps (12-19): laps of fuel burnt before the green, the litres to reach the
/// box with (the box call's margin), and the burn a lap.</summary>
internal sealed record FuelRun(double BeforeGreenLaps, double MarginL)
{
    /// <summary>Full, then even: litres over the even split at each stop but the last (his, 12-27: minutes of fuel, so he can
    /// stretch for weather or traffic in the pit window); 0 = none.</summary>
    public double SpareL { get; init; }

    /// <summary>The box call's reserve at each stop (12-29): the spare laps and the burn over the measured on the laps after.</summary>
    public StopReserve Reserve { get; init; } = StopReserve.None;
}

/// <summary>What a stop costs here: lane, box, launch and the fill's fixed part; the fill rate; tyres (seconds, and
/// whether this track takes them, over this share of the car's tank as built).</summary>
internal sealed record StopModel(double FixedS, double LitresPerS, double TyresS, bool TyresHere, double FullTankL, double TyreLifePercent,
    PitRule Rule = PitRule.FuelThenTyres);

/// <summary>The fuel at the start and what each stop adds, litres.</summary>
internal sealed record StintPlan(double StartL, IReadOnlyList<double> AddsL);

/// <summary>One stop fewer: litres a lap, the seconds a stop fewer gains, the slowest lap that still pays, the burn a
/// minute at that lap, and the cut from his push burn a minute.</summary>
internal sealed record SaveTarget(double LitresPerLap, double GainS, double LapS, double LitresPerMin, double Cut);

/// <summary>A car's fill, fitted from its fuel-only stops: <c>stopped = FixedS + litres ÷ LitresPerS</c>.</summary>
internal sealed record FillRate(double FixedS, double LitresPerS, int Stops);

/// <summary>The race briefing's math (Chris, 12-11, worked through on his recordings). Every rule is his:
/// a timed race ends on the leader's first crossing after the clock (measured, 6 of 6 races), so laps =
/// floor(T ÷ leaders' lap) + 1; one more lap if the leader runs T ÷ N or faster and a leader here has held that;
/// fuel = (laps before green + laps) × L/lap + reserve, the stop loss ignored (fuel sets the stops, the stops set
/// the laps: a loop, and more fuel is the safe side); the laps shown take the stops off the clock.</summary>
internal static class Briefing
{
    public static RacePlan? Plan(BriefingInputs inputs, RaceLength length, double reserveLaps, StopCosts costs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(length);
        ArgumentNullException.ThrowIfNull(costs);
        if (reserveLaps < 0 || inputs.LitresPerLap is not { } perLap || perLap <= 0)
        {
            return null;
        }
        double? leader = LeadersLap(inputs);
        (int laps, double? extraAt, bool possible) = length switch
        {
            { Laps: > 0 and { } n } => (n, null, false),
            { IsTimed: true, Minutes: { } m } when leader is { } lap => TimedLaps(m * 60, lap, FastestLeader(inputs)),
            _ => (0, null, false),
        };
        if (laps <= 0)
        {
            return null;
        }
        int fuelLaps = possible ? laps + 1 : laps;
        // Multiclass (12-14, his): the overall leader's laps end the race at laps × its lap; he has done the whole laps
        // he can by then and finishes the one he's on.
        if (length.IsTimed && inputs.OverallLeaderLapS is > 0 and { } overall && inputs.TypicalLapS is > 0 and { } mine)
        {
            int Mine(int leaderLaps) => (int)Math.Floor(leaderLaps * overall / mine) + 1;
            fuelLaps = Mine(fuelLaps);
            laps = Mine(laps);
        }
        double fuel = (inputs.LapsBeforeGreen + fuelLaps + reserveLaps) * perLap;
        int stops = inputs.TankL > 0 ? Math.Max(0, (int)Math.Ceiling(fuel / inputs.TankL) - 1) : 0;
        stops = WholeLapStops(stops, inputs, (fuelLaps, reserveLaps), fuel);
        double stopS = stops == 0 ? 0 : StopSeconds(inputs, costs, stops, fuel);
        int after = length.IsTimed && stops > 0 && leader is { } l && length.Minutes is { } min
            ? TimedLaps((min * 60) - stopS, l, null).Laps
            : laps;
        return new RacePlan(laps, extraAt, possible, fuelLaps, fuel, stops, stopS, after);
    }

    /// <summary>Stops counted as the stints run (12-27, his screenshot: 88 laps on 53 L tanks at 4.119 L said 6 stops and
    /// "flag 15.0 L short"): a tank runs only the whole laps that still reach the box with the margin (12 laps, 49.4 L of
    /// 53), so litres alone undercount. The start's fuel less the laps before the green, a tank a stop, and the last tank
    /// whole (it runs to the flag, not the box, with the box call's reserve: 12-29) must cover <paramref name="race"/>'s laps;
    /// rule 2: at most <see cref="MaxStints"/> stops.</summary>
    private static int WholeLapStops(int stops, BriefingInputs inputs, (int Laps, double ReserveLaps) race, double fuelL)
    {
        if (inputs.TankL <= 0 || inputs.LitresPerLap is not { } perLap || perLap <= 0 || stops <= 0)
        {
            return stops;
        }
        double margin = Math.Max(0, inputs.MarginL);
        int tankLaps = GridPlan.StintLaps(inputs.TankL, perLap, margin);
        int first = GridPlan.StintLaps(Math.Min(fuelL, inputs.TankL) - (Math.Max(0, inputs.LapsBeforeGreen) * perLap), perLap, margin);
        // The last tank runs the laps it holds with the box call's reserve: the spare, and its laps at the over-burn (12-29).
        double lastLaps = ((inputs.TankL / perLap) - Math.Max(0, race.ReserveLaps)) / (1 + (Math.Max(0, inputs.OverPercent) / 100));
        int fitted = stops;
        while (first + ((fitted - 1) * tankLaps) + lastLaps < race.Laps && fitted < MaxStints)
        {
            fitted++;
        }
        return fitted;
    }

    /// <summary>Rule 3: stops fitted at most (pairs grow with the square).</summary>
    public const int MaxFillStops = 200;

    /// <summary>The fill rate from (litres added, seconds stopped) on fuel-only stops of one car (12-11): the slope is
    /// the median of every pair's slope (Theil–Sen), so a missed box or a slow crew doesn't drag it; the fixed part the
    /// median left over. Null with fewer than 2 stops, or no spread in the litres.</summary>
    public static FillRate? FitFill(IReadOnlyList<(double Litres, double StoppedS)> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        var use = stops.Where(s => s.Litres > 0 && s.StoppedS > 0).Take(MaxFillStops).ToList();
        var slopes = new List<double>();
        for (int i = 0; i < use.Count; i++)
        {
            for (int j = i + 1; j < use.Count; j++)
            {
                double dl = use[j].Litres - use[i].Litres;
                if (Math.Abs(dl) >= 1)
                {
                    slopes.Add((use[j].StoppedS - use[i].StoppedS) / dl);
                }
            }
        }
        if (Median(slopes) is not { } perLitre || perLitre <= 0)
        {
            return null;
        }
        double fixedS = Median([.. use.Select(s => s.StoppedS - (s.Litres * perLitre))]) ?? 0;
        return new FillRate(Math.Max(0, fixedS), 1 / perLitre, use.Count);
    }

    /// <summary>Qualifying fuel (his, 12-11; counted as his sheet, 12-14): the out lap is inside the session. A lap
    /// count: the out lap and those laps. Timed, at his typical lap: the laps started before the flag when a lap under way
    /// may finish (league), the laps finished before it when the flag ends it (official). He runs at most that many; fuel
    /// is the laps run at his green burn, no reserve. Null without a burn, a length, or (timed) his lap.</summary>
    public static QualiPlan? QualiFuel(QualiAsk ask, double? litresPerLap, double? typicalLapS)
    {
        ArgumentNullException.ThrowIfNull(ask);
        if (litresPerLap is not { } perLap || perLap <= 0)
        {
            return null;
        }
        int possible = ask.Length switch
        {
            { Laps: > 0 and { } n } => n + 1,
            // The time he has: the session less where his window ends (12-14, split qualifying); none, no laps.
            { IsTimed: true, Minutes: { } m } when typicalLapS is > 0 and { } lap && (m * 60) - ask.WindowEndS > 0 =>
                (int)Math.Floor(((m * 60) - ask.WindowEndS) / lap) + (ask.LastLapFinishes ? 1 : 0),
            _ => 0,
        };
        if (possible <= 0)
        {
            return null;
        }
        int laps = ask.Run is > 0 and { } run ? Math.Min(run, possible) : possible;
        return new QualiPlan(possible, laps, laps * perLap);
    }

    /// <summary>When to leave the box in timed qualifying (his sheet, 12-14), his laps run out lap included. Leave by:
    /// the window's end + the laps before the last one starts (league) or the laps all run (official) + the pit
    /// drive-through + his buffer. From: one lap earlier than that, before the buffer (sooner, a lap more fits than he
    /// fuelled for). Null in lone qualifying (no clock) or without a lap.</summary>
    public static QualiExitPlan? QualiExit(QualiAsk ask, QualiPlan plan, QualiExitCosts costs)
    {
        ArgumentNullException.ThrowIfNull(ask);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(costs);
        if (!ask.Length.IsTimed || ask.Length.Minutes is not { } minutes || costs.LapS <= 0 || plan.Laps <= 0)
        {
            return null;
        }
        int lapsBefore = ask.LastLapFinishes ? plan.Laps - 1 : plan.Laps;
        double by = ask.WindowEndS + (lapsBefore * costs.LapS) + Math.Max(0, costs.PitDtS) + Math.Max(0, costs.BufferS);
        double from = ask.WindowEndS + ((lapsBefore + 1) * costs.LapS) + Math.Max(0, costs.PitDtS);
        return new QualiExitPlan(from, by, minutes * 60); // the session's start: Minutes is the session's length (his)
    }

    /// <summary>The leaders' lap: theirs here, else his typical lap less his usual gap to the winner.</summary>
    public static double? LeadersLap(BriefingInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        return inputs.LeadersLapS ?? (inputs.TypicalLapS is { } mine ? mine / (1 + inputs.GapToWinner) : null);
    }

    /// <summary>The pace a leader has held here, else his best lap less his usual gap (his, 12-11).</summary>
    public static double? FastestLeader(BriefingInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        return inputs.FastestLeaderLapS ?? (inputs.BestLapS is { } best ? best / (1 + inputs.GapToWinner) : null);
    }

    /// <summary>Laps in <paramref name="seconds"/> at the leader's lap, the finish rule's + 1 included; the lap
    /// that brings one more (T ÷ N) and whether <paramref name="fastest"/> reaches it.</summary>
    public static (int Laps, double? ExtraLapAtS, bool Possible) TimedLaps(double seconds, double leaderLapS, double? fastest)
    {
        if (seconds <= 0 || leaderLapS <= 0)
        {
            return (0, null, false);
        }
        int laps = (int)Math.Floor(seconds / leaderLapS) + 1;
        double extraAt = seconds / laps;
        return (laps, extraAt, fastest is { } f && f <= extraAt);
    }

    /// <summary>One stop fewer (his, 12-13): the burn that makes the tanks he'll have cover the race, and the lap time he
    /// can give up for it, the stop's gain spread over the laps. <paramref name="stopFixedS"/>: a stop without its fill;
    /// the fill gained is the litres no longer added. The burn is then lowered until every stint runs whole laps to the box
    /// with <paramref name="run"/>'s margin (12-27, his: "if the formula is wrong, let's fix it"; it left the Glen's plan
    /// 5.1 L short at the flag). Null with no stop to drop or nothing known.</summary>
    public static SaveTarget? OneStopFewer(RacePlan plan, double tankL, double litresPerLap, double typicalLapS, double stopFixedS, double litresPerS,
        FuelRun? run = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Stops < 1 || tankL <= 0 || litresPerLap <= 0 || typicalLapS <= 0 || litresPerS <= 0 || plan.Laps <= 0 || plan.FuelL <= 0)
        {
            return null;
        }
        double fuelL = plan.Stops * tankL; // a full start and one fill fewer
        double perLap = WholeLapBurn(litresPerLap * fuelL / plan.FuelL, plan, tankL, litresPerLap, run ?? new FuelRun(0, 0)); // the same laps on less
        double gainS = stopFixedS + ((plan.FuelL - fuelL) / litresPerS);
        double lapS = typicalLapS + (gainS / plan.Laps);
        return new SaveTarget(perLap, gainS, lapS, perLap / lapS * 60, 1 - (perLap / lapS / (litresPerLap / typicalLapS)));
    }

    /// <summary>Rule 2: burn steps tried, each 0.05 % lower (to half the burn at most).</summary>
    private const int MaxBurnSteps = 1000;

    /// <summary>The highest burn, from <paramref name="perLap"/> down, at which Save a stop's tanks run whole laps: the first
    /// stint after the laps before the green, each to the box with the margin, the last tank whole to the flag, covering the
    /// race's laps and the reserve (what the plan's litres hold beyond its laps). <paramref name="perLap"/> if none fits.</summary>
    private static double WholeLapBurn(double perLap, RacePlan plan, double tankL, double racePerLap, FuelRun run)
    {
        int stops = plan.Stops - 1;
        double beforeGreen = Math.Max(0, run.BeforeGreenLaps), margin = Math.Max(0, run.MarginL);
        double need = (plan.FuelL / racePerLap) - beforeGreen; // race laps and the reserve, in laps of burn
        for (int step = 0; step < MaxBurnSteps; step++)
        {
            double burn = perLap * (1 - (step * 0.0005));
            double laps = stops == 0 ? (tankL / burn) - beforeGreen
                : GridPlan.StintLaps(tankL - (beforeGreen * burn), burn, margin) + ((stops - 1) * GridPlan.StintLaps(tankL, burn, margin)) + (tankL / burn);
            if (laps >= need)
            {
                return burn;
            }
        }
        return perLap;
    }

    /// <summary>The fuel for each stint under a strategy (his, 12-13). Full tanks: fill to the end, each stop fills, the
    /// last tops up. Aggressive: the race's fuel in equal parts, start and every stop. One stop fewer: full tanks, one stop
    /// fewer (the saving burn makes them reach). Aggressive two (Full, then even): start full, then the rest in equal parts,
    /// each stop but the last <paramref name="spareL"/> over its part (up to a tank), the last what's left. Stops arrive
    /// empty but for the reserve, so a fill is the fuel burnt.
    /// Null with no plan; rule 2: at most <see cref="MaxStints"/> stops.</summary>
    public static StintPlan? Stints(RacePlan plan, double tankL, Strategy strategy, double spareL = 0)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (tankL <= 0 || plan.FuelL <= 0 || plan.Stops > MaxStints || !(spareL >= 0))
        {
            return null;
        }
        int stops = strategy == Strategy.OneStopFewer ? plan.Stops - 1 : plan.Stops;
        if (stops < 0)
        {
            return null;
        }
        if (strategy == Strategy.Aggressive)
        {
            double each = plan.FuelL / (stops + 1);
            return new StintPlan(each, [.. Enumerable.Repeat(each, stops)]);
        }
        if (strategy is Strategy.AggressiveTwo or Strategy.FullThenEvenSpare)
        {
            return FullThenEven(plan.FuelL, tankL, stops, strategy == Strategy.FullThenEvenSpare ? spareL : 0);
        }
        double fuel = strategy == Strategy.OneStopFewer ? (stops + 1) * tankL : plan.FuelL;
        double start = Math.Min(fuel, tankL), left = fuel - start;
        var adds = new List<double>(stops);
        for (int i = 0; i < stops; i++) // every planned stop, so what a fill can't take reaches the last (12-27)
        {
            double add = Math.Clamp(left, 0, tankL);
            adds.Add(add);
            left -= add;
        }
        return new StintPlan(start, adds);
    }

    /// <summary>Full, then even: a full start, then each stop the even part of what's left over the stops left, plus the spare
    /// (up to a tank) at every stop but the last, which takes what's left.</summary>
    private static StintPlan FullThenEven(double fuelL, double tankL, int stops, double spareL)
    {
        double full = Math.Min(fuelL, tankL), left = fuelL - full;
        var adds = new List<double>(stops);
        for (int i = 0; i < stops; i++)
        {
            double even = Math.Max(0, left) / (stops - i);
            double add = i < stops - 1 ? Math.Min(left, Math.Max(even, Math.Min(tankL, even + spareL))) : left;
            adds.Add(add);
            left -= add;
        }
        return new StintPlan(full, adds);
    }

    /// <summary>The fuel window of each stop (the live call's rule, <see cref="FuelWindowWatch"/>): boxing at the end of lap L
    /// adds no stop when the stops from this one on, each a tank of <paramref name="tankLaps"/> at most, cover the laps after
    /// L. Opens at the stint's first lap at the earliest and its planned lap at the latest; the earlier stops as planned.</summary>
    public static List<int> WindowOpens(IReadOnlyList<int> stintLaps, int laps, int tankLaps)
    {
        ArgumentNullException.ThrowIfNull(stintLaps);
        int stops = Math.Max(0, stintLaps.Count - 1);
        var opens = new List<int>(stops);
        int stintStart = 1, stopLap = 0;
        for (int i = 0; i < stops; i++)
        {
            stopLap += stintLaps[i];
            int earliest = tankLaps > 0 ? laps - ((stops - i) * tankLaps) : stopLap;
            opens.Add(Math.Clamp(earliest, stintStart, Math.Max(stintStart, stopLap)));
            stintStart = stopLap + 1;
        }
        return opens;
    }

    /// <summary>The strategies side by side (12-13, his: "graphs for each strategy"). Stints split the race's laps
    /// by their share of the fuel; one stop fewer runs at its break-even lap. With <paramref name="costs"/>, each line's costed twin follows
    /// the plain ones (12-29, his): the fuel's weight and the tyres' wear priced, the tyres the cheapest combination.</summary>
    public static List<StrategyLine> Compare(RacePlan plan, double tankL, double typicalS, double litresPerLap, StopModel stop,
        FuelRun? run = null, LapCosts? costs = null)
    {
        FuelRun fuelRun = run ?? new FuelRun(0, 0);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(stop);
        var lines = new List<StrategyLine>(10);
        var costed = new List<StrategyLine>(5);
        if (typicalS <= 0 || stop.LitresPerS <= 0 || plan.Laps <= 0)
        {
            return lines;
        }
        foreach (Strategy strategy in Enum.GetValues<Strategy>())
        {
            SaveTarget? save = strategy == Strategy.OneStopFewer
                ? OneStopFewer(plan, tankL, litresPerLap, typicalS, stop.FixedS, stop.LitresPerS, fuelRun) : null;
            double lapS = strategy == Strategy.OneStopFewer ? save?.LapS ?? 0 : typicalS;
            double burn = save?.LitresPerLap ?? litresPerLap;
            if (lapS > 0 && burn > 0 && Stints(plan, tankL, strategy, fuelRun.SpareL) is { } stints)
            {
                // A set wears by the lap, not the litre: a saving burn's laps count at his push burn (12-28: counted in litres,
                // Save a stop at Motegi stretched the set past the race and skipped the tyres the others took, 21 s of its 22).
                StopModel wear = stop with { FullTankL = stop.FullTankL * burn / litresPerLap };
                StrategyLine line = Line(strategy, lapS, plan, stints, wear, fuelRun, burn, tankL);
                lines.Add(line);
                if (costs is not null)
                {
                    costed.Add(Costed(line, wear, new CostedRun(burn, tankL, fuelRun.MarginL), costs));
                }
            }
        }
        lines.AddRange(costed); // below the plain ones (his, 12-29: "list them below the existing strategies")
        return lines;
    }

    /// <summary>A costed line's burn, the tank as filled (the baseline's half) and the margin to the box (mid-stint's laps).</summary>
    private sealed record CostedRun(double Burn, double TankL, double MarginL);

    /// <summary>The costed twin of a plain line (12-29, his): its stints and fuel as they are; the tyres the cheapest combination
    /// (<see cref="CostedTyres"/>) on a road course, as the plain line's on an oval (none) or past <see cref="CostedTyres.MaxStops"/>;
    /// the total with each lap's fuel weight and tyre wear against half the tank as filled and mid-stint, half the laps a full
    /// tank runs (his, 12-29: "half tank, mid stint as a baseline").</summary>
    private static StrategyLine Costed(StrategyLine plain, StopModel stop, CostedRun run, LapCosts costs)
    {
        double[] added = [.. plain.FuelL.Skip(1)];
        bool[] tyres = (stop.TyresHere ? CostedTyres.Cheapest(TyreChoiceOf(plain, added, stop, (run.Burn, costs.TyreSPerLap))) : null)
            ?? [.. plain.Stops.Select(s => s.Tyres)];
        var prior = new StopPrior(stop.FixedS, stop.LitresPerS);
        List<StopCost> stops = [.. added.Select((l, i) => new StopCost(l, tyres[i],
            BoxAheadWatch.StopSeconds(prior, l, tyres[i] ? stop.TyresS : 0, stop.Rule)))];
        double fuelS = FuelWeightS(plain, added, run, costs.FuelSPerKg);
        double wearS = TyreWearS(plain.StintLaps, tyres, run, costs.TyreSPerLap);
        return plain with
        {
            Stops = stops,
            TotalS = (plain.StintLaps.Sum() * plain.LapS) + stops.Sum(s => s.Seconds) + fuelS + wearS,
            Costed = true,
            FuelS = fuelS,
            WearS = wearS,
            TyreSPerLap = costs.TyreSPerLap,
        };
    }

    /// <summary>The tyre choice from the first stop: the set has run the first stint; each stop's tyres cost what they add to it.</summary>
    private static TyreChoice TyreChoiceOf(StrategyLine plain, double[] added, StopModel stop, (double Burn, double TyreSPerLap) his)
    {
        var prior = new StopPrior(stop.FixedS, stop.LitresPerS);
        List<TyreStop> stops = [.. added.Select((l, i) => new TyreStop(
            BoxAheadWatch.StopSeconds(prior, l, stop.TyresS, stop.Rule) - BoxAheadWatch.StopSeconds(prior, l, 0, stop.Rule),
            plain.StintLaps[i + 1]))];
        int first = plain.StintLaps.Count > 0 ? plain.StintLaps[0] : 0;
        return new TyreChoice(first, first * his.Burn, stops, his.TyreSPerLap)
        {
            PerLap = his.Burn,
            LifeL = stop.FullTankL * stop.TyreLifePercent / 100,
        };
    }

    /// <summary>Each lap's fuel aboard against half the tank as filled: a stint from s litres over n laps averages s − burn × n / 2.</summary>
    private static double FuelWeightS(StrategyLine plain, double[] added, CostedRun run, double fuelSPerKg)
    {
        double s = plain.GreenL, kgL = 0;
        for (int i = 0; i < plain.StintLaps.Count; i++)
        {
            int n = plain.StintLaps[i];
            kgL += n * (s - (run.Burn * n / 2) - (run.TankL / 2));
            s = i < plain.ArriveL.Count && i < added.Length ? plain.ArriveL[i] + added[i] : s;
        }
        return kgL * LapCosts.KgPerLitre * fuelSPerKg;
    }

    /// <summary>Each lap's age on the set against mid-stint: a set is new at a stop that takes tyres, the race starts on a new one.</summary>
    private static double TyreWearS(IReadOnlyList<int> stintLaps, bool[] tyres, CostedRun run, double tyreSPerLap)
    {
        double midStint = run.TankL > 0 && run.Burn > 0 ? GridPlan.StintLaps(run.TankL, run.Burn, Math.Max(0, run.MarginL)) / 2.0 : 0;
        double wear = 0;
        int age = 0;
        for (int i = 0; i < stintLaps.Count; i++)
        {
            age = i > 0 && i - 1 < tyres.Length && tyres[i - 1] ? 0 : age;
            wear += CostedTyres.WearS(age, stintLaps[i], tyreSPerLap) - (stintLaps[i] * midStint * tyreSPerLap);
            age += stintLaps[i];
        }
        return wear;
    }

    /// <summary>A strategy run lap by lap (12-19, his: the briefing stopped a lap before the box call would): the formation
    /// burns its laps, each stint runs the whole laps its fuel covers while still reaching the box with the margin (the
    /// box call's rule), the last runs to the flag. Each stop puts in what the box call would set there (12-29, his: "the
    /// briefing's fill should match what is actually performed in race if all goes to plan"): the laps of fuel still to run with
    /// the box call's reserve, less what he arrives with, split by the strategy, up to a full tank. Fuel is noted at the green,
    /// at each arrival in the box, and at the flag.</summary>
    private static StrategyLine Line(Strategy strategy, double lapS, RacePlan plan, StintPlan stints, StopModel stop, FuelRun run, double burn,
        double tankL)
    {
        int count = stints.AddsL.Count + 1, laps = plan.Laps;
        var stintLaps = new List<int>(count);
        var arrive = new List<double>(count);
        var added = new List<double>(count); // what goes in at each stop
        var burnt = new List<double>(count); // each stint's green laps × burn: the set's age (his, 12-28: green running only)
        double tank = stints.StartL - (Math.Max(0, run.BeforeGreenLaps) * burn), green = tank;
        int lapsSoFar = 0;
        for (int i = 0; i < count; i++)
        {
            int left = laps - lapsSoFar, stintsAfter = count - 1 - i;
            int n = stintsAfter == 0 ? left
                : Math.Clamp(GridPlan.StintLaps(tank, burn, Math.Max(0, run.MarginL)), 1, Math.Max(1, left - stintsAfter)); // one rounding (12-20)
            stintLaps.Add(n);
            lapsSoFar += n;
            tank -= n * burn;
            burnt.Add(n * burn);
            if (stintsAfter > 0)
            {
                arrive.Add(tank);
                double needed = ((plan.FuelLaps - lapsSoFar + run.Reserve.Laps(laps - lapsSoFar)) * burn) - tank;
                double set = BoxAheadWatch.StopLitres(needed, tank, tankL, strategy, run.SpareL);
                double add = tankL > 0 ? Math.Min(set, Math.Max(0, tankL - tank)) : set; // what goes in: no more than the tank holds
                added.Add(add);
                tank += add;
            }
        }
        List<StopCost> stops = Costs(added, burnt, stop);
        return new StrategyLine(strategy, lapS, stintLaps, [stints.StartL, .. added], stops, (laps * lapS) + stops.Sum(s => s.Seconds))
        {
            GreenL = green,
            ArriveL = arrive,
            FinishL = tank,
            WindowOpenLaps = WindowOpens(stintLaps, laps, tankL > 0 ? GridPlan.StintLaps(tankL, burn, Math.Max(0, run.MarginL)) : 0),
        };
    }

    /// <summary>Each stop's cost from the litres that go in. Tyres as the live box call and the grid plan take them: the set's green
    /// laps × burn so far and the next stint's against the set's life (the life setting's share of the car's tank, his 12-14; green
    /// running only, his 12-28, so no formation, reserve or fuel left at the flag); changed at the last stop before it runs out. A
    /// last stint no longer than the one before has its tyres at the stop before it (12-28, his: no four tyres for a splash).</summary>
    private static List<StopCost> Costs(List<double> added, List<double> burnt, StopModel stop)
    {
        var stops = new List<StopCost>(added.Count);
        double age = burnt.Count > 0 ? burnt[0] : 0;
        for (int i = 0; i < added.Count; i++)
        {
            double l = added[i], next = i + 1 < burnt.Count ? burnt[i + 1] : 0;
            bool tyres = stop.TyresHere && (BoxAheadWatch.Free(stop.Rule, l / stop.LitresPerS, stop.TyresS)
                || BoxAheadWatch.Tyres(age, next, stop.FullTankL, stop.TyreLifePercent, stop.TyresS)
                || BeforeShortLast(i, burnt, age, stop));
            age = tyres ? next : age + next;
            stops.Add(new StopCost(l, tyres,
                BoxAheadWatch.StopSeconds(new StopPrior(stop.FixedS, stop.LitresPerS), l, tyres ? stop.TyresS : 0, stop.Rule)));
        }
        return stops;
    }

    /// <summary>Stop <paramref name="i"/> is the one before the last and takes the tyres a last stint no longer than the one
    /// before would have (<see cref="BoxAheadWatch.TyresBeforeShortLast"/>): to the flag is the last two stints' green burn.</summary>
    private static bool BeforeShortLast(int i, List<double> burnt, double age, StopModel stop)
    {
        int stops = burnt.Count - 1;
        if (stops < 2 || i != stops - 2)
        {
            return false;
        }
        double next = burnt[stops - 1], last = burnt[stops];
        return BoxAheadWatch.TyresBeforeShortLast(age, next + last, last <= next, stop.FullTankL, stop.TyreLifePercent, stop.TyresS);
    }

    /// <summary>Rule 2: stops planned at most.</summary>
    public const int MaxStints = 50;

    /// <summary>His rule (12-10): the last <paramref name="last"/> values, the <paramref name="trim"/> highest and lowest
    /// dropped, the rest averaged; with fewer, as many are trimmed as leaves one. Null when empty.</summary>
    public static double? MiddleOfLast(IReadOnlyList<double> values, int last = 5, int trim = 1)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0 || last < 1 || trim < 0)
        {
            return null;
        }
        double[] tail = [.. values.Skip(Math.Max(0, values.Count - last)).Order()];
        int cut = Math.Min(trim, (tail.Length - 1) / 2);
        return tail.Skip(cut).Take(tail.Length - (2 * cut)).Average();
    }

    public static double? Median(IReadOnlyList<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return null;
        }
        double[] sorted = [.. values.Order()];
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    /// <summary>All the stops together: pit lane at the limit, into and out of the box, and the fill (starting full,
    /// the rest of the fuel added across the stops).</summary>
    private static double StopSeconds(BriefingInputs inputs, StopCosts costs, int stops, double fuel)
    {
        double lane = (inputs.DriveThroughS ?? 0) + costs.BoxInS + costs.LaunchS + costs.FillFixedS;
        double added = Math.Max(0, fuel - inputs.TankL);
        return (stops * lane) + (costs.LitresPerS > 0 ? added / costs.LitresPerS : 0);
    }
}
