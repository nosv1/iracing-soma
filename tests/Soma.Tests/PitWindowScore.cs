using System.Globalization;

namespace Soma.Tests;

/// <summary>Where a car really was when he came out of the pits.</summary>
internal enum Found
{
    /// <summary>On track, passing pit exit within the gap given.</summary>
    OnTrack,

    /// <summary>It stopped after the prediction, and so wasn't near him.</summary>
    Pitted,

    /// <summary>Not running any more.</summary>
    Gone,
}

/// <summary>What happened to one car; <paramref name="GapS"/> + = behind him, on track only.</summary>
internal sealed record Outcome(Found Found, double GapS);

/// <summary>One stop, predicted and marked.</summary>
internal sealed record MarkedStop(int CarIdx, int Lap, double ExitMissS, IReadOnlyList<MarkedCar> Named, IReadOnlyList<MarkedCar> Missed, SimpleGuess Simple);

/// <summary>A car named or missed, and where it really was. <paramref name="Said"/> is null for a missed one.</summary>
internal sealed record MarkedCar(int CarIdx, WindowCar? Said, Outcome Was);

/// <summary>The simple guess the math has to beat: every gap stays what it is now, less the stop.</summary>
internal sealed record SimpleGuess(int Named, int NamedThere, int Found);

/// <summary>
/// Marks <see cref="PitWindow"/> against finished races (his, 12-24: "I can't figure out a way to verify our math"): at the
/// line before each green stop by a car of his class, predict from only what was known, then look at who was there.
/// The stop's length is given (what it really was); it's the plan's to know, not this score's to guess.
/// </summary>
internal static class PitWindowScore
{
    /// <summary>A named car counts as there when it's within this of the window (the gap's own miss is scored apart).</summary>
    public const double SlackS = 2;

    /// <summary>Stops longer than this are repairs.</summary>
    private const double MaxStoppedS = 60;

    /// <summary>Clean laps of his needed before his burn, and so a tank's laps, is known.</summary>
    private const int MinBurnLaps = 2;

    public static bool There(Outcome was) => was.Found == Found.OnTrack && was.GapS is >= -PitWindow.AheadS - SlackS and <= PitWindow.BehindS + SlackS;

    /// <summary>Really on track in his window: a car that should have been named.</summary>
    private static bool InWindow(Outcome was) => was.Found == Found.OnTrack && was.GapS is >= 0 and <= PitWindow.BehindS;

    /// <summary>Every stop of the race that can be scored, and how many couldn't. Pit lane is learned from
    /// <paramref name="before"/> (earlier sessions at the track) and this race's stops already made, as live.</summary>
    public static (List<MarkedStop> Marked, int Skipped) Mark(ScoredSession race, IReadOnlyList<ScoredSession> before, PaceWindow window)
    {
        ArgumentNullException.ThrowIfNull(race);
        ArgumentNullException.ThrowIfNull(before);
        var known = new Known(race, [.. before.SelectMany(s => s.Cars)], window);
        int myClass = race.Cars.First(c => c.CarIdx == race.MyCarIdx).ClassId;
        var marked = new List<MarkedStop>();
        int skipped = 0;
        foreach (CarRace car in race.Cars.Where(c => c.ClassId == myClass))
        {
            foreach (CarStop stop in car.Stops.Where(s => s is { FromTrack: true, Caution: false, StoppedS: >= CarStop.ServiceS and <= MaxStoppedS }))
            {
                if (MarkOne(known, car, stop) is { } m)
                {
                    marked.Add(m);
                }
                else
                {
                    skipped++;
                }
            }
        }
        return ([.. marked.OrderBy(m => m.Lap).ThenBy(m => m.CarIdx)], skipped);
    }

    /// <summary>What a race is marked with: the race, every car of the earlier sessions at the track, how pace is read.</summary>
    private sealed record Known(ScoredSession Race, List<CarRace> Earlier, PaceWindow Window);

    private static MarkedStop? MarkOne(Known known, CarRace car, CarStop stop)
    {
        (ScoredSession race, List<CarRace> earlier, PaceWindow window) = known;
        if (PitLane.DecisionLine(car, stop) is not { } line || stop.OutAtS is not { } exitS)
        {
            return null;
        }
        PitLane? lane = PitLane.Learn(earlier.Concat(race.Cars.Select(c => c.Until(line.AtS))), window);
        int raceLaps = race.Cars.First(c => c.CarIdx == race.MyCarIdx).Lines.Max(l => l.Lap);
        double? burn = Burn(race, line.Lap);
        int? tankLaps = burn is { } b && race.TankL > 0 ? (int)(race.TankL / b) : null;
        FuelStop? fuel = burn is { } perLap && race.MyFill is { } fill ? new FuelStop(fill.FixedS, perLap / fill.LitresPerS) : null;
        var plan = new BoxPlan(car.CarIdx, line.AtS, stop.StoppedS, tankLaps, raceLaps, fuel);
        if (lane is null || PitWindow.Predict(race.Cars, plan, lane, window) is not { } call)
        {
            return null;
        }
        List<CarRace> others = [.. race.Cars.Where(c => c.CarIdx != car.CarIdx && c.ClassId == car.ClassId)];
        Dictionary<int, Outcome> was = others.ToDictionary(c => c.CarIdx, c => Look(c, lane.ExitPct, line.AtS, exitS));
        HashSet<int> named = [.. call.Cars.Select(c => c.CarIdx)];
        List<int> inWindow = [.. was.Where(w => InWindow(w.Value)).Select(w => w.Key)];
        return new MarkedStop(car.CarIdx, line.Lap + 1, call.ExitAtS - exitS,
            [.. call.Cars.Select(c => new MarkedCar(c.CarIdx, c, was[c.CarIdx]))],
            [.. inWindow.Where(i => !named.Contains(i)).Select(i => new MarkedCar(i, null, was[i]))],
            Simple(others.Select(c => (c.Lines.LastOrDefault(l => l.AtS <= line.AtS)?.AtS - line.AtS, was[c.CarIdx])),
                lane.CostS + stop.StoppedS, car.Until(line.AtS).TypicalS(window)!.Value));
    }

    /// <summary>Where <paramref name="car"/> really was at <paramref name="exitS"/>, measured at pit exit.</summary>
    public static Outcome Look(CarRace car, double exitPct, double nowS, double exitS)
    {
        ArgumentNullException.ThrowIfNull(car);
        List<double> laps = [.. car.Lines.Where(l => l.Green).Select(l => l.LapTimeS!.Value)];
        if (car.Stops.Any(s => s.InAtS > nowS && s.InAtS <= exitS && s.OutAtS > exitS))
        {
            return new Outcome(Found.Pitted, 0);
        }
        if (laps.Count == 0 || car.Lines[^1].AtS < exitS - (PitWindow.GoneAfterLaps * PitLane.Median(laps)))
        {
            return new Outcome(Found.Gone, 0);
        }
        double lap = PitLane.Median(laps);
        (double AtS, CarStop? Through) best = (double.MaxValue, null);
        for (int i = 0; i < car.Lines.Count; i++)
        {
            CarLine line = car.Lines[i];
            double next = i + 1 < car.Lines.Count ? car.Lines[i + 1].AtS : double.MaxValue;
            // A lap begun in the pit lane passes pit exit when the car leaves it.
            CarStop? through = car.Stops.FirstOrDefault(s => s.OutAtS > line.AtS && s.OutAtS < next && s.InAtS < line.AtS + (exitPct * lap) && s.OutPct <= 0.5);
            double at = through?.OutAtS ?? (line.AtS + (exitPct * lap));
            if (Math.Abs(at - exitS) < Math.Abs(best.AtS - exitS))
            {
                best = (at, through);
            }
        }
        var was = new Outcome(Found.OnTrack, best.AtS - exitS);
        bool ownStop = best.Through is { } t && t.InAtS > nowS && t.OutAtS > exitS;
        // Stopped meanwhile and out near him all the same: it's there, however it got there.
        bool stoppedMeanwhile = car.Stops.Any(s => s.InAtS > nowS && s.InAtS <= exitS);
        return ownStop || (stoppedMeanwhile && !There(was)) ? new Outcome(Found.Pitted, 0) : was;
    }

    /// <summary>Every car's gap at the line (null: no line yet) stays what it is, he loses <paramref name="lossS"/>, and
    /// everyone laps at his <paramref name="typicalS"/>.</summary>
    private static SimpleGuess Simple(IEnumerable<(double? GapS, Outcome Was)> others, double lossS, double typicalS)
    {
        List<Outcome> named = [.. others.Where(o => o.GapS is { } gap
            && Math.IEEERemainder(gap - lossS, typicalS) is >= -PitWindow.AheadS and <= PitWindow.BehindS).Select(o => o.Was)];
        return new SimpleGuess(named.Count, named.Count(There), named.Count(InWindow));
    }

    /// <summary>His litres a lap so far; null before it's known.</summary>
    private static double? Burn(ScoredSession race, int lap)
    {
        List<double> burns = [.. race.MyFuelByLap.Where(f => f.Key <= lap && race.MyFuelByLap.TryGetValue(f.Key - 1, out double was) && was > f.Value)
            .Select(f => race.MyFuelByLap[f.Key - 1] - f.Value)];
        return burns.Count < MinBurnLaps ? null : PitLane.Median(burns);
    }

    private static string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Of(int part, int whole) => whole == 0 ? "none" : string.Create(CultureInfo.InvariantCulture, $"{part} of {whole} ({100.0 * part / whole:0}%)");

    private static string Miss(IEnumerable<double> misses)
    {
        List<double> v = [.. misses.Select(Math.Abs).Order()];
        return v.Count == 0 ? "none" : $"{F(PitLane.Median(v))} s typical, {F(v[(int)(0.8 * (v.Count - 1))])} s at 80%";
    }

    /// <summary>What became of the named cars that weren't there.</summary>
    private static string Wrong(List<MarkedCar> named)
    {
        int pitted = named.Count(n => n.Was.Found == Found.Pitted);
        int gone = named.Count(n => n.Was.Found == Found.Gone);
        return $"{pitted} pitted, {gone} gone, {named.Count - named.Count(n => There(n.Was)) - pitted - gone} elsewhere";
    }

    /// <summary>The score of these stops, as lines.</summary>
    public static List<string> Report(IReadOnlyList<MarkedStop> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        List<MarkedCar> named = [.. stops.SelectMany(s => s.Named)];
        List<MarkedCar> sure = [.. named.Where(n => n.Said!.State == WindowCarState.Sure)];
        List<MarkedCar> ifs = [.. named.Where(n => n.Said!.State == WindowCarState.IfItStaysOut)];
        List<MarkedCar> inPits = [.. named.Where(n => n.Said!.State == WindowCarState.InThePits)];
        int found = named.Count(n => InWindow(n.Was));
        int window = found + stops.Sum(s => s.Missed.Count);
        return
        [
            $"  pit exit off by         {Miss(stops.Select(s => s.ExitMissS))}",
            $"  sure names right        {Of(sure.Count(n => There(n.Was)), sure.Count)}, {Wrong(sure)}",
            $"  'if he stays out'       {Of(ifs.Count(n => There(n.Was)), ifs.Count)} there, {Wrong(ifs)}",
            $"  in the pits when asked  {Of(inPits.Count(n => There(n.Was)), inPits.Count)} there, {Wrong(inPits)}",
            $"  gap off by              {Miss(named.Where(n => There(n.Was)).Select(n => n.Said!.GapS - n.Was.GapS))}",
            $"  really there, named     {Of(found, window)}",
            $"  simple guess            {Of(stops.Sum(s => s.Simple.NamedThere), stops.Sum(s => s.Simple.Named))} right, named {Of(stops.Sum(s => s.Simple.Found), window)} of those there",
        ];
    }

    /// <summary>One stop: what would have been said, and what was there.</summary>
    public static string Line(MarkedStop stop)
    {
        ArgumentNullException.ThrowIfNull(stop);
        string named = string.Join(", ", stop.Named.Select(n =>
            $"car {n.CarIdx} {F(n.Said!.GapS)}{Says(n.Said.State)} [{Was(n.Was)}]"));
        string missed = string.Join(", ", stop.Missed.Select(m => $"car {m.CarIdx} {F(m.Was.GapS)}"));
        return $"  lap {stop.Lap}: exit off {F(stop.ExitMissS)} s; said {(named.Length == 0 ? "clear" : named)}{(missed.Length == 0 ? "" : $"; missed {missed}")}";
    }

    private static string Says(WindowCarState state) => state switch
    {
        WindowCarState.IfItStaysOut => " if it stays out",
        WindowCarState.InThePits => " in the pits now",
        _ => "",
    };

    private static string Was(Outcome was) => was.Found switch
    {
        Found.OnTrack => F(was.GapS),
        Found.Pitted => "pitted",
        _ => "gone",
    };
}
