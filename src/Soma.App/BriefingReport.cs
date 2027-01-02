using System.Globalization;

namespace Soma.App;

/// <summary>Everything read for one track and car, and what it adds up to (Chris, 12-11). Known after 5 clean laps;
/// the value is the middle 3 of those 5 (his rule, 12-10).</summary>
internal sealed record BriefingFacts(
    MyLaps Mine, List<RaceStats> Here, List<RaceStats> All, List<Point> DriveThroughs, double TankL, string Kind, bool SpotsSet)
{
    /// <summary>Laps of fuel before the green when nothing is measured for the kind (12-11, his races).</summary>
    public static readonly IReadOnlyDictionary<string, double> DefaultBeforeGreen =
        new Dictionary<string, double> { ["road"] = 0.2, ["short oval"] = 2.2, ["oval"] = 0.9 };

    /// <summary>His usual gap to the winner when no race is recorded (12-11: 1.2 % over 19 races).</summary>
    public const double DefaultGap = 0.012;

    public const int KnownLaps = 5;

    /// <summary>The condition asked for: wet laps only, else dry (12-11, his).</summary>
    public bool Wet { get; init; }

    public string Condition => Wet ? "wet" : "dry";

    /// <summary>This car's fill rate, fitted from his fuel-only stops in it; null when it has none (12-11, his).</summary>
    public FillRate? Fill { get; init; }

    /// <summary>The fuel-only stops the fill rate is fitted from.</summary>
    public List<(string When, double Litres, double StoppedS)> FillStops { get; init; } = [];

    /// <summary>His box in and launch times in this car (12-11: per car, his rule).</summary>
    public List<(string When, double BoxInS, double LaunchS)> Box { get; init; } = [];

    /// <summary>Fuel plan measurements here, seconds a lap per kg (12-19); the tyre plan's, seconds a lap per lap on the set,
    /// with the fuel cost they were figured at and whether that was measured or the placeholder setting.</summary>
    public List<double> FuelCosts { get; init; } = [];

    public List<double> TyreFalloffs { get; init; } = [];

    public double FuelCostUsed { get; init; }

    public bool FuelCostMeasured => FuelCosts.Count > 0;

    /// <summary>Measurements for Known (a setting).</summary>
    public int RunPlanKnown { get; init; } = 2;

    public double? BoxInS => Briefing.Median([.. Box.Select(b => b.BoxInS)]);

    public double? LaunchS => Briefing.Median([.. Box.Select(b => b.LaunchS)]);

    public double? Typical => Briefing.MiddleOfLast(Mine.Times);

    public double? Best => Mine.Times.Count > 0 ? Mine.Times.Min() : null;

    /// <summary>The median of every green lap's burn here (his call, 12-11: the last 5 happened to be low at Langley,
    /// 0.184 against 0.189 over 142 laps, a lap of fuel over 35 laps: the whole reserve).</summary>
    public double? PerLap => Briefing.Median(Mine.Burns);

    /// <summary>Full, then even's spare in litres: minutes of fuel at his typical lap and burn here; 0 when either is unknown.</summary>
    public double SpareL(double minutes) =>
        Typical is > 0 and { } lapS && PerLap is > 0 and { } burn && minutes > 0 ? minutes * 60 / lapS * burn : 0;

    public double? LeadersLap => Briefing.Median([.. Here.Select(s => s.LeadersLapS).OfType<double>()]);

    public double? FastestLeader => Here.Select(s => s.WinnerLapS).OfType<double>().Order().Cast<double?>().FirstOrDefault();

    /// <summary>Why the leaders' pace is estimated (01-01, his: a 3-lap Nordschleife race said "no races here yet"): no
    /// races here, or none where the leaders ran enough green laps in this condition to judge them.</summary>
    public string NoLeaders => Here.Count == 0
        ? "No races here"
        : $"{Count(Here.Count, "race")} here, none with {BriefingSource.MinRaceLaps} {Condition} green laps from lap 2 to judge the leaders";

    /// <summary><see cref="NoLeaders"/> short, for a row's detail.</summary>
    public string NoLeadersShort => Here.Count == 0 ? "no races here yet" : $"{Count(Here.Count, "race")} here, too few {Condition} laps";

    public double Gap => Briefing.Median([.. GapRaces.Select(s => (s.MyLapS!.Value / s.WinnerLapS!.Value) - 1)]) ?? DefaultGap;

    /// <summary>The races his usual gap to the winner comes from: ovals for an oval, road courses for a road course (his,
    /// 12-13: "it felt weird comparing my oval times to road course fields").</summary>
    public List<RaceStats> GapRaces =>
        [.. All.Where(s => s.MyLapS is > 0 && s.WinnerLapS is > 0 && (s.Kind == "road") == (Kind == "road"))];

    public double? DriveThrough => Briefing.Median([.. DriveThroughs.Select(p => p.Value)]);

    /// <summary>The races the laps before green come from: here, else this kind of track; empty means the default.</summary>
    public List<RaceStats> GreenRaces =>
        Here.Any(s => s.LapsBeforeGreen is not null) ? Here : [.. All.Where(s => s.Kind == Kind && s.LapsBeforeGreen is not null)];

    /// <summary>Laps before the green as he typed them for this race (12-19, a full formation lap); null: Soma's.</summary>
    public double? BeforeGreenAsked { get; init; }

    /// <summary>Laps of fuel before the green: as he typed them, else measured here, else his races on this kind of
    /// track, else the default.</summary>
    public (double Laps, string Source, bool Here) BeforeGreen
    {
        get
        {
            if (BeforeGreenAsked is { } asked)
            {
                return (asked, "You set it for this race", true);
            }
            List<double> here = [.. Here.Select(s => s.LapsBeforeGreen).OfType<double>()];
            if (Briefing.Median(here) is { } h)
            {
                return (h, Count(here.Count, "race") + " here", true);
            }
            List<double> kind = [.. GreenRaces.Select(s => s.LapsBeforeGreen).OfType<double>()];
            return Briefing.Median(kind) is { } k
                ? (k, $"{Kind}s: {Count(kind.Count, "race")}", false)
                : (DefaultBeforeGreen.GetValueOrDefault(Kind, 0.2), $"{Kind}s: no races yet", false);
        }
    }

    public BriefingInputs Inputs() =>
        new(Typical, Best, PerLap, TankL, LeadersLap, FastestLeader, Gap, BeforeGreen.Laps, DriveThrough);

    /// <summary>The fastest class's lap (12-14, his: multiclass, the overall leader ends the race): as he typed it, else from
    /// the loaded session (<see cref="FromSession"/>, 01-01); null: his class's leaders.</summary>
    public double? OverallLeaderLapS { get; init; }

    /// <summary>Where <see cref="OverallLeaderLapS"/> came from when he didn't type it: the session's best, the percent over it.</summary>
    public FastestClassLap? FromSession { get; init; }

    /// <summary>How the rows say where the fastest class's lap came from.</summary>
    public string OverallLeaderSource => FromSession is { } s
        ? $"from the {(s.ClassName.Length > 0 ? s.ClassName : "fastest class")} best in {s.Session}, {Num.Lap(s.BestS)} + {Num.F(s.RacePercent, 1)} %"
        : "you gave";

    /// <summary>For the race's length: the overall leader's lap when he gave it, else the leaders here. Only the length
    /// (laps, one more lap); the box-ahead call stays with his class leader.</summary>
    public BriefingInputs RaceInputs() => OverallLeaderLapS is { } overall
        ? Inputs() with { LeadersLapS = overall, FastestLeaderLapS = overall, OverallLeaderLapS = overall }
        : Inputs();

    public static string Count(int n, string what) => n == 1 ? $"1 {what}" : $"{n} {what}s";
}

/// <summary>A line on the briefing: what, Known / Thin / Missing, the value, where it came from, and why it has that
/// status (the tooltip, 12-11: his ask).</summary>
internal sealed record BriefingRow(string What, string Status, string Value, string Source, string Why = "")
{
    /// <summary>The data behind the value, one line each: the rule, every race, lap or stop it came from, and the
    /// worked sum (his ask, 12-11: "data driven here, I want the details as much as possible").</summary>
    public List<string> Evidence { get; init; } = [];
}

/// <summary>The numbers in the tiles across the top (12-25, his: the briefing's and the Debrief's match). Null: not known yet.
/// <paramref name="StopS"/>: a stop's time in the lane and the box, before the fill.</summary>
internal sealed record BriefingHead(double? BestLapS, double? LeadersLapS, double? LapsATank, double? StopS, int RacesHere, int? BestFinishHere)
{
    /// <summary>The race's laps, its stops off the clock; the stops for fuel.</summary>
    public int? RaceLaps { get; init; }

    public int? Stops { get; init; }

    /// <summary>Null outside an official session.</summary>
    public SafetyAllows? Safety { get; init; }
}

/// <summary>What his safety rating allows (12-25): his licence, the rating he wants, the incidents this race's laps allow on the way
/// there, null without its laps, and the laps one takes.</summary>
internal sealed record SafetyAllows(string Text, double Wanted, int? Allowed, double LapsEach);

/// <summary>The race briefing tab's content (Chris, 12-10 mock, 12-11 math).</summary>
internal sealed record BriefingReport(
    string Ready, BriefingHead Head, List<BriefingRow> Plan, List<BriefingRow> Rows, List<BriefingRow> Todo, int? Laps, double? Minutes)
{
    public int? QualiLaps { get; init; }

    /// <summary>The tank the plan uses (L): his typed one, else the event's; shown in the Race card's tank box.</summary>
    public double TankL { get; init; }

    /// <summary>The car's tank as built (L), before any series or league cap: the session's, else the biggest races.db has
    /// had for the car; 0 unknown. Beside the tank box with the race's tank as a share of it (12-30, his: "the car's usual
    /// tank size ... as a percentage and as a full tank").</summary>
    public double FullTankL { get; init; }

    /// <summary>His burn here, litres a lap (the Fuel row's); null until known. With the tank, how far a tank goes (12-19).</summary>
    public double? LitresPerLap { get; init; }

    /// <summary>Laps of fuel before the green the plan uses (12-19): his typed ones, else Soma's; the Formation box's hint.</summary>
    public double BeforeGreenLaps { get; init; }

    public double? QualiMinutes { get; init; }

    /// <summary>Fuel for qualifying, shown first in the plan; null when it can't be worked out.</summary>
    public BriefingRow? QualiFuel { get; init; }

    /// <summary>Qualifying's laps possible (out lap included) and the laps run (12-14, his up/down); null unknown.</summary>
    public int? QualiPossible { get; init; }

    public int? QualiRun { get; init; }

    /// <summary>When to leave the box in timed qualifying (12-14), as a row; null in lone qualifying or unknown.</summary>
    public BriefingRow? QualiExit { get; init; }

    /// <summary>The leave-by time the page saves for the live countdown (session clock, seconds left); null: none.</summary>
    public double? QualiLeaveByS { get; init; }

    /// <summary>His strategy, and whether it's confirmed for this track and car (12-13).</summary>
    public Strategy Strategy { get; init; }

    /// <summary>His pick is the costed twin (12-29).</summary>
    public bool StrategyCosted { get; init; }

    public bool Confirmed { get; init; }

    /// <summary>The pit rules the plan uses (12-23): his pick, else the loaded session's, else fuel then tyres.</summary>
    public PitRule PitRule { get; init; }

    /// <summary>The strategies side by side, for the charts (12-13); empty without a stop or the stop's numbers.</summary>
    public List<StrategyLine> Strategies { get; init; } = [];

    /// <summary>His typical lap here: the race trace's zero (a lap with no stops).</summary>
    public double? TypicalLapS { get; init; }

    /// <summary>Multiclass: the fastest class's lap Soma has from the loaded session (its latest best + the setting's percent),
    /// shown in its box until he types one, the best and the percent beside it (01-01, his: "I want to see the real one and the
    /// one we're using"); null in one class or before anyone has a time.</summary>
    public FastestClassLap? SessionLeader { get; init; }

    public static BriefingReport Build(BriefingFacts facts, RaceLength length, RacePlan? plan, double reserveLaps)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(length);
        List<BriefingRow> rows = BriefingRows.Checklist(facts);
        int known = rows.Count(r => r.Status == "Known");
        return new BriefingReport($"{known} of {rows.Count} known", HeadOf(facts, length, plan), BriefingRows.Plan(facts, length, plan, reserveLaps),
            rows, BriefingRows.Todo(rows), length.Laps, length.Minutes);
    }

    private static BriefingHead HeadOf(BriefingFacts f, RaceLength length, RacePlan? plan) =>
        new(f.Best, f.LeadersLap, f.PerLap is > 0 and { } perLap && f.TankL > 0 ? f.TankL / perLap : null,
            f.DriveThrough is { } lane ? lane + (f.BoxInS ?? 0) + (f.LaunchS ?? 0) : null, f.Here.Count, f.Here.Select(s => s.Race.Finish).OfType<int>().Order().Cast<int?>().FirstOrDefault())
        {
            RaceLaps = length.Laps ?? plan?.LapsAfterStops,
            Stops = plan?.Stops,
        };
}

/// <summary>Number formats for the briefing: invariant, a lap as m:ss.ss past a minute.</summary>
internal static class Num
{
    public static string F(double v, int places) => v.ToString("F" + places.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>A session-clock time, m:ss (whole seconds, as iRacing shows it).</summary>
    public static string Clock(double s) => $"{(int)(s / 60)}:{((int)(s % 60)).ToString("00", CultureInfo.InvariantCulture)}";

    public static string Lap(double? s) => s is not { } v ? "?"
        : v >= 60 ? $"{(int)(v / 60)}:{(v % 60).ToString("00.00", CultureInfo.InvariantCulture)}" : F(v, 2);
}
