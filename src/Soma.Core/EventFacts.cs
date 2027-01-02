using System.Globalization;

namespace Soma;

/// <summary>What Soma will say: raw numbers, rounded only when spoken.</summary>
internal abstract record EventFact
{
    public abstract string ToSpeech();

    /// <summary>Held for the next track spot he passes, whichever of the two, outside the lap calls' slots (12-21, his: the
    /// cold tyres reminder, back inside the incident rate). Its kind's tick still turns it on or off.</summary>
    public virtual bool AtNextSpot => false;

    /// <summary>The car the call is about, noted as it's made (<see cref="DriverNames.About"/>); -1 none, or not known.</summary>
    public int CarAbout { get; init; } = -1;

    /// <summary>That car's driver as said (<see cref="DriverNames"/>); null: by position.</summary>
    public string? Name { get; init; }

    protected string Who(int position) => Name ?? $"P{position}";

    /// <summary>His own place, on a call about a car near him, when it isn't the one he last heard (his, 12-25: "half the time when I
    /// get a position call, like P4 ahead or P8 behind, I have no idea what position I'm in"); null: not said.</summary>
    public int? OwnPlace { get; init; }

    /// <summary>His place goes first (his OK, 12-25, Michigan: at the end, the spotter cut it off eight times out of eight).</summary>
    protected string Own => OwnPlace is { } place ? $"{YoureAt(place)}\n" : "";

    /// <summary>A sentence of its own, from a clip made at start-up.</summary>
    public static string YoureAt(int place) => $"You're P{place}";

    /// <summary>Said with a car alongside him, or just gone (his, 12-25: "the spotter is consistently informing me on my surroundings, but
    /// the engineer can never get through"): the lap calls keep to the car and how soon.</summary>
    public bool Brief { get; init; }

    /// <summary>A lap call already moved to another spot once: cut off again, it's dropped.</summary>
    public bool Moved { get; init; }

    protected static string InLaps(CatchProjection? projection) =>
        projection is not { } p ? "" : p.Laps <= 1 ? " next lap" : $" in {p.Laps} laps"; // his wording, 12-25

    protected static string OneDecimal(double value) =>
        value.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>1:30.2; under a minute, 58.4.</summary>
    public static string LapTime(double seconds)
    {
        long tenths = (long)Math.Round(seconds * 10, MidpointRounding.AwayFromZero);
        long minutes = tenths / 600;
        double rest = (tenths % 600) / 10.0;
        return minutes > 0
            ? $"{minutes}:{rest.ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)}"
            : rest.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>What finishing in the place ahead is worth in all (Chris, 12-09; an estimate), said after any
    /// place he gains on track (12-10: "anytime I make a change on the track, it's a new iRating available").</summary>
    protected static string IRatingSaid(double total)
    {
        long points = (long)Math.Round(total, MidpointRounding.AwayFromZero);
        return points >= 0 ? $"plus {points} iRating available" : $"still minus {-points} iRating there";
    }
}

internal sealed record SessionChangedFact : EventFact
{
    public override string ToSpeech() => "session changed";
}

/// <summary>One phrase per flag (Chris, 12-09: "yellow", not "YellowWaving flag").</summary>
internal sealed record FlagsChangedFact(SessionFlags NewFlag, YellowCause? Cause = null) : EventFact
{
    /// <summary>Placeholder wording for the cause (Chris, 12-09: phrasing later).</summary>
    public override string ToSpeech()
    {
        string flag = Phrase(NewFlag) + (Cause is { Cars: > 1 } many ? $", {many.Cars} cars" : "");
        return Cause switch
        {
            { OtherClass: { } other } => $"{flag}. {char.ToUpperInvariant(other[0])}{other[1..]} caused it",
            { Position: > 0 } cause => $"{flag}. {Who(cause.Position)} caused it{(cause.Lapped ? ", lapped car" : "")}",
            _ => flag, // none found, or one with no place yet
        };
    }

    public static string Phrase(SessionFlags flag) => flag switch
    {
        SessionFlags.Checkered => "Checkered flag",
        SessionFlags.White => "White flag",
        SessionFlags.Green => "Green",
        SessionFlags.Yellow or SessionFlags.YellowWaving => "Yellow",
        SessionFlags.Red => "Red flag",
        SessionFlags.Blue => "Blue flag",
        SessionFlags.Debris => "Debris",
        SessionFlags.Black => "Black flag",
        SessionFlags.Meatball => "Meatball",
        _ => throw new ArgumentOutOfRangeException(nameof(flag), flag, "one flag, a spoken one"),
    };
}

/// <summary>Chris, 12-08: when the pace car starts rolling and when it enters pit lane.</summary>
/// <summary><paramref name="AwayS"/>: how far the pace car is from him when it rolls, in seconds at
/// his pace (Chris, 12-09 Pocono: "distance to pace car when it comes out"); + ahead, - behind.</summary>
internal sealed record PaceCarFact(bool Rolling, double? AwayS = null) : EventFact
{
    public override string ToSpeech() => (Rolling, AwayS) switch
    {
        (false, _) => "Pace car in the pits",
        (true, null) => "Pace car is rolling",
        (true, { } s) when s >= 0 => $"Pace car is rolling, {Math.Round(s):0} seconds ahead",
        (true, { } s) => $"Pace car is rolling, {Math.Round(-s):0} seconds behind you",
    };
}

/// <summary>Where the pace car is on an oval while he catches the pack (his, 12-25; the words are his, near enough).</summary>
internal sealed record PaceCarAtFact(OvalSpot Spot) : EventFact
{
    public override string ToSpeech() => Spot switch
    {
        OvalSpot.Turn1 => "Pace car entering turn 1",
        OvalSpot.Turn2 => "Pace car in turn 2",
        OvalSpot.BackStraight => "Pace car on the back straight",
        OvalSpot.Turn3 => "Pace car entering turn 3",
        OvalSpot.Turn4 => "Pace car in turn 4",
        OvalSpot.FrontStretch => "Pace car on the front stretch",
        _ => throw new InvalidOperationException($"no words for {Spot}"),
    };
}

/// <summary>The green is next (his, 12-25: "maybe just a get ready call").</summary>
internal sealed record GetReadyFact : EventFact
{
    public override string ToSpeech() => "Get ready";
}

/// <summary>His yellow went off: past the incident (Chris, 12-09). Placeholder wording.</summary>
internal sealed record YellowClearedFact : EventFact
{
    public override string ToSpeech() => "Yellow cleared";
}

/// <summary>Session timing (Chris, 12-09): gridding is over, a heads up in or out of the car.</summary>
internal sealed record GriddingClosedFact : EventFact
{
    public override string ToSpeech() => "Gridding has ended";
}

/// <summary>Out of the car with gridding about to close (Chris, 12-12): Soma plays an alarm, not this line; the line is
/// what the transcript shows.</summary>
internal sealed record GridAlarmFact(int SecondsLeft) : EventFact
{
    public override string ToSpeech() => $"Grid alarm, {SecondsLeft} seconds";
}

/// <summary>Session timing (Chris, 12-09): the race session opened for gridding.</summary>
internal sealed record GridUpFact : EventFact
{
    public override string ToSpeech() => "Gridding has started";
}

/// <summary>Session timing (Chris, 12-09): a mark in practice or qualifying, or the gridding
/// countdown (1 minute, 30, 15, 10, 5 seconds, then 3, 2, 1).</summary>
internal sealed record TimeLeftFact(int Seconds, SessionType Type, bool Gridding) : EventFact
{
    public override string ToSpeech()
    {
        if (Gridding)
        {
            return Seconds switch
            {
                60 => "1 minute until gridding closes",
                <= 3 => $"{Seconds}",
                < 60 => $"{Seconds} seconds",
                _ => $"{Seconds / 60} minutes until gridding closes",
            };
        }
        int minutes = Math.Max(1, Seconds / 60);
        string time = minutes == 1 ? "1 minute" : $"{minutes} minutes";
        string session = Type switch
        {
            SessionType.Practice => "practice",
            SessionType.LoneQualify or SessionType.OpenQualify => "qualifying",
            _ => "the session",
        };
        return $"{time} left in {session}";
    }
}

/// <summary>Incidents: each one, what it was and his count (Chris, 12-09: "off track, you're at 2x"). Then (12-18) when his
/// rate is over the one he wants, the clean laps to get it back: "You're over your incident rate, 3 clean laps to get it back"
/// (<see cref="IncidentWatch.LapsToGetBack"/>); close to a hard line, how close: "3 to the penalty". No "1 every N
/// minutes" (his, 12-18: he needs the calls, not the rate).</summary>
internal sealed record IncidentFact(int Added, int Total, (int At, bool IsDq)? Next, int? LapsToGetBack, int? AllowanceLeft = null)
    : EventFact
{
    /// <summary>He was told he's over his rate (the clean laps to get it back).</summary>
    public bool Over => LapsToGetBack is > 0;

    /// <summary>This close to a line, say how close (Claude's number, 12-09).</summary>
    public const int CloseToLine = 4;

    /// <summary>The line's distance when it's close; null when it isn't.</summary>
    public string? CloseLine => Next is { } next && next.At - Total <= CloseToLine
        ? $"{next.At - Total} to the {(next.IsDq ? "DQ" : "penalty")}"
        : null;

    public override string ToSpeech()
    {
        string said = $"{Kind(Added)}, you're at {Total}x";
        if (CloseLine is { } line)
        {
            said += $". {line}";
        }
        if (AllowanceLeft is { } left)
        {
            return said + Allowance(left);
        }
        return LapsToGetBack is { } laps and > 0
            ? said + $". You're over your incident rate, {laps} clean {(laps == 1 ? "lap" : "laps")} to get it back"
            : said;
    }

    /// <summary>Official races, against the race's allowance (his words, 12-23): ", 5x left"; ", allowance used, keep it
    /// clean"; ", 4 over your allowance, keep it clean".</summary>
    public static string Allowance(int left) => left switch
    {
        > 0 => $", {left}x left",
        0 => ", allowance used, keep it clean",
        _ => $", {-left} over your allowance, keep it clean",
    };

    /// <summary>What the points say happened (Chris, 12-09: "off track, you're at 2x"): iRacing gives
    /// 1x for off track, 2x for loss of control, 4x for contact; anything else is several at once.</summary>
    public static string Kind(int added) => added switch
    {
        1 => "Off track",
        2 => "Loss of control",
        4 => "Contact",
        _ => "Incidents",
    };
}

/// <summary>The race's incident allowance, official races, on the grid (his, 12-23): the incidents that keep this race at
/// the corners per incident his desired safety rating needs, over the laps he expects to drive. "Incident allowance, 6x".
/// An estimate: iRacing's rating rides about 1000 corners, older races dropping off (his: "estimates not prophets").</summary>
internal sealed record IncidentAllowanceFact(int Allowance) : EventFact
{
    public override string ToSpeech() => $"Incident allowance, {Allowance}x";
}

/// <summary>Back inside his incident rate (D3, his, 12-21: "when I finish that clean stint, I want to be made aware that I'm
/// back on budget"): once, after being told he was over, on the lap that brings him back; said at the next spot.</summary>
internal sealed record IncidentRateBackFact : EventFact
{
    public override bool AtNextSpot => true;

    public override string ToSpeech() => "Incident rate is back on track";
}

/// <summary>After a pass holds (Chris, 12-09): "Gap to P4 is 2.0 seconds, their last lap was a
/// 1:30.2"; a group when the cars ahead run within a second: "Gap to the P2 to P4 group is ...".
/// Placeholder wording.</summary>
/// 12-10 (his): no gap when it's within sight (<see cref="PassWatch.VisibleS"/>); instead of their last lap, how
/// his pace compares with theirs (<see cref="PaceDeltaS"/>, + = he's quicker a lap), which means something
/// without knowing his own lap times.
/// 12-13 (his): "ahead" after the position, a clue to where it is when he's lost track of his own.
internal sealed record PassFact(int Position, int GroupFront, double? GapS, double? PaceDeltaS, double? IRatingAvailable = null) : EventFact
{
    public override string ToSpeech()
    {
        bool group = GroupFront < Position;
        string said = (GapS, group) switch
        {
            ({ } gap, true) => $"Gap to the P{GroupFront} to P{Position} group ahead is {OneDecimal(gap)} seconds",
            ({ } gap, false) => $"Gap to {Who(Position)} ahead is {OneDecimal(gap)} seconds",
            (null, true) => $"P{GroupFront} to P{Position} group ahead",
            (null, false) => $"{Who(Position)} ahead",
        };
        if (PaceDeltaS is { } d)
        {
            string x = OneDecimal(Math.Abs(d));
            said += (Math.Abs(d) < 0.05, d > 0, group) switch
            {
                (true, _, true) => $", even pace with {Who(Position)}",
                (true, _, false) => ", even pace",
                (false, true, true) => $", you're {x} a lap quicker than {Who(Position)}",
                (false, true, false) => $", you're {x} a lap quicker",
                (false, false, true) => $", {Who(Position)} is {x} a lap quicker",
                (false, false, false) => $", they're {x} a lap quicker",
            };
        }
        if (IRatingAvailable is { } total)
        {
            said += $", {IRatingSaid(total)}";
        }
        return Own + said;
    }
}

/// <summary>Which qualifying call (Chris, 12-11).</summary>
internal enum QualifyingCall { FirstLap, Improved, NoImprovement, Dropped, Final, Invalid }

/// <summary>Qualifying (Chris, 12-09; per lap and the wrap-up 12-11): "P5, 0.5 off P1", "Still P6, now 0.2 off P1",
/// "Up to P4, 0.2 off P1", "No improvement, still P6", "Down to P7", "Qualified P7, 0.4 off P1, 0.1 off P6 for
/// iRating"; P1 says the gap to P2. A lap with an incident (12-13): "Invalid lap, still P4", "Invalid lap" with no
/// time yet (<c>Position</c> 0). <c>Before</c>: his place before this lap. Placeholder wording.</summary>
internal sealed record QualifyingFact(int Position, double? GapS, int? LinePosition, double? ToLineS, QualifyingCall Call) : EventFact
{
    public int? Before { get; init; }

    public override string ToSpeech()
    {
        switch (Call)
        {
            case QualifyingCall.Dropped:
                return $"Down to P{Position}";
            case QualifyingCall.NoImprovement:
                return $"No improvement, still P{Position}";
            case QualifyingCall.Invalid:
                return Position < 1 ? "Invalid lap"
                    : Before is { } was && Position > was ? $"Invalid lap, down to P{Position}"
                    : $"Invalid lap, still P{Position}";
            default:
                break;
        }
        bool same = Call == QualifyingCall.Improved && Before == Position;
        string place = Call switch
        {
            QualifyingCall.Improved when same => $"Still P{Position}",
            QualifyingCall.Improved when Before > Position => $"Up to P{Position}",
            QualifyingCall.Final => $"Qualified P{Position}",
            _ => $"P{Position}",
        };
        string said = GapS is not { } gap ? place
            : Position == 1 ? $"{place}, {(same ? "now " : "")}{OneDecimal(gap)} clear of P2"
            : $"{place}, {(same ? "now " : "")}{OneDecimal(gap)} off P1";
        if (LinePosition is not { } line || ToLineS is not { } toLine || line <= 1)
        {
            return said;
        }
        // A tie at a tenth (Chris, 12-11): "on pace with", not "0.0 off".
        return Math.Round(toLine, 1) == 0 ? $"{said}, on pace with P{line} for iRating" : $"{said}, {OneDecimal(toLine)} off P{line} for iRating";
    }
}

/// <summary>Catching a car he's lapping, or a clump of them (Chris, 12-12: "next 3 cars are blue flags"; one car is
/// Claude's wording).</summary>
/// <paramref name="CarIdx"/>: the first lapped car, so a repeat can measure its gap again (12-13); -1 unknown.
internal sealed record LappedAheadFact(int Cars, int SecondsAhead, IReadOnlyList<int> Racing, int CarIdx = -1) : EventFact
{
    /// <summary>A car of another class he's closing on, as said ("a GTP"); null for a car he's lapping (12-13).</summary>
    public string? OtherClass { get; init; }

    public override string ToSpeech()
    {
        if (OtherClass is { } other)
        {
            return $"Next car is {other}"; // his words, 12-13
        }
        string ahead = SecondsAhead == 1 ? "1 second" : $"{SecondsAhead} seconds";
        if (Racing.Count > 0)
        {
            // Cars he's racing behind a blue flag car, which it may hold up (12-12, his: "blue flag ahead of P3 to P5").
            string names = Racing.Count switch
            {
                1 => Who(Racing[0]),
                2 => Name ?? $"P{Racing[0]} and P{Racing[1]}",
                _ => $"P{Racing[0]} to P{Racing[^1]}",
            };
            return $"{(Cars == 1 ? "Blue flag" : $"{Cars} blue flags")} ahead of {names}, {ahead}";
        }
        return Cars == 1 ? $"Blue flag car ahead, {ahead}" : $"Next {Cars} cars are blue flags, {ahead}";
    }
}

/// <summary>A best lap as it happens (Chris, 12-12): the session's fastest (anyone's), or his own best. Claude's wording.</summary>
internal sealed record BestLapFact(double LapS, int? Position, bool Mine, bool SessionBest) : EventFact
{
    public override string ToSpeech()
    {
        string time = LapS < 60
            ? LapS.ToString("0.00", CultureInfo.InvariantCulture)
            : $"{(int)(LapS / 60)}:{(LapS % 60).ToString("00.00", CultureInfo.InvariantCulture)}";
        return (SessionBest, Mine, Position) switch
        {
            (true, true, _) => $"Fastest lap of the session, {time}",
            (true, false, { } p) => $"Fastest lap, {Who(p)}, {time}",
            (true, false, null) => $"Fastest lap, {time}",
            _ => $"Personal best, {time}",
        };
    }
}

/// <summary>A car on a hot lap closing on him on his out lap (Chris, 12-12). Claude's wording, like the blue flag's.</summary>
/// <paramref name="CarIdx"/>: the car, so a repeat can measure its gap again (12-13); -1 unknown.
internal sealed record HotLapFact(int SecondsBack, bool First, int CarIdx = -1) : EventFact
{
    public override string ToSpeech()
    {
        string back = SecondsBack == 1 ? "1 second" : $"{SecondsBack} seconds";
        return First ? $"Hot lap behind, {back}" : back;
    }
}

/// <summary>A car of his class lapping him, counted in (Chris, 12-09), or a string of them (his, 12-28: "a group of cars lapping
/// me, not just one at a time"). Placeholder wording.</summary>
/// <paramref name="CarIdx"/>: the first car, so a repeat can measure its gap again (12-13); -1 unknown. <paramref name="Cars"/>:
/// how many, each within the group gap of the next.
internal sealed record BlueFact(int Position, int SecondsBack, bool First, int CarIdx = -1, int Cars = 1) : EventFact
{
    public override string ToSpeech()
    {
        string back = SecondsBack == 1 ? "1 second" : $"{SecondsBack} seconds";
        string who = Cars > 1 ? $"{Who(Position)} and {Cars - 1} more" : Who(Position);
        return First ? $"{who} lapping you, {back} back" : back;
    }
}

/// <summary>A spot, said as he passes it on his first lap of practice or qualifying (Chris, 12-09).</summary>
internal sealed record SpotFact(int Number) : EventFact
{
    public override string ToSpeech() => $"Radio call {Number}"; // his words, 12-09
}

/// <summary>Turn numbers on the first out lap of practice (his, 12-19). Placeholder wording.</summary>
internal sealed record TurnFact(IReadOnlyList<int> Numbers) : EventFact
{
    public override string ToSpeech() => Numbers.Count switch
    {
        0 => "",
        1 => $"Turn {Numbers[0]}",
        _ => $"Turns {string.Join(", ", Numbers.Take(Numbers.Count - 1))} and {Numbers[^1]}",
    };
}

/// <summary>His slowest speed through a turn against his best lap's there, practice (his, 12-28), in km/h. Placeholder wording.</summary>
internal sealed record MinSpeedFact(int Turn, int DiffKph) : EventFact
{
    public override string ToSpeech() => $"Turn {Turn}, {Math.Abs(DiffKph)} {(DiffKph < 0 ? "slower" : "faster")}";
}

/// <summary>His burn on the lap just done (his, 12-29): litres a minute, then a lap. Placeholder wording.</summary>
internal sealed record FuelRateFact(double LitresPerMinute, double Litres) : EventFact
{
    public override string ToSpeech() =>
        $"{LitresPerMinute.ToString("0.00", CultureInfo.InvariantCulture)} a minute, {Litres.ToString("0.00", CultureInfo.InvariantCulture)} a lap";
}

/// <summary>What the stop is for, said on entering pit road (Chris, 12-09, from DRE: "if tire change
/// was ticked and fuel ... and windshield, it would say stopping for that"). Placeholder wording.</summary>
internal sealed record PitServiceFact(PitService Service, double FuelL) : EventFact
{
    public override string ToSpeech()
    {
        List<string> parts = [];
        if (Tyres(Service) is { } tyres)
        {
            parts.Add(tyres);
        }
        if (Service.HasFlag(PitService.Fuel))
        {
            parts.Add(FuelL >= 0.5 ? $"{FuelL:0} litres of fuel" : "fuel");
        }
        if (Service.HasFlag(PitService.Tearoff))
        {
            parts.Add("tearoff");
        }
        if (Service.HasFlag(PitService.FastRepair))
        {
            parts.Add("fast repair");
        }
        return parts.Count == 0
            ? "No service ticked"
            : "Stopping for " + (parts.Count == 1 ? parts[0] : string.Join(", ", parts[..^1]) + " and " + parts[^1]);
    }

    /// <summary>"4 tyres", "left side tyres", "fronts"..., null when none are ticked.</summary>
    private static string? Tyres(PitService service) => (service & PitService.Tyres) switch
    {
        PitService.None => null,
        PitService.Tyres => "4 tyres",
        PitService.LeftFront | PitService.LeftRear => "left side tyres",
        PitService.RightFront | PitService.RightRear => "right side tyres",
        PitService.LeftFront | PitService.RightFront => "front tyres",
        PitService.LeftRear | PitService.RightRear => "rear tyres",
        var some => System.Numerics.BitOperations.PopCount((uint)some) == 1 ? "1 tyre" : $"{System.Numerics.BitOperations.PopCount((uint)some)} tyres",
    };
}

/// <summary>Tyres under caution (Chris, 12-09): take them once this set has done its share of the
/// green laps. Placeholder wording.</summary>
internal sealed record TyreStintFact(int SetsLeft, int GreenLapsOnSet, double IdealGreenLaps) : EventFact
{
    public bool Take => SetsLeft > 0 && GreenLapsOnSet >= IdealGreenLaps;

    public override string ToSpeech()
    {
        int ideal = (int)Math.Round(IdealGreenLaps);
        string sets = SetsLeft == 1 ? "1 set left" : $"{SetsLeft} sets left";
        return SetsLeft <= 0 ? "No tyres left"
            : Take ? $"Tyres: take them, {GreenLapsOnSet} green laps on this set, {ideal} a set from here, {sets}"
            : $"Tyres: stay out, {GreenLapsOnSet} of {ideal} green laps on this set, {sets}";
    }
}

/// <summary>The pit call under caution, fuel and tyres together (Chris, 12-09: "rebuild it with the
/// fuel strat included"). Fuel: box if what's in the tank won't reach the flag (a stop under yellow
/// is nearly free; topping up every caution means never stopping under green); a fill that reaches
/// the end says the litres to finish with the reserve (his, 12-18: the reserve is only in a fill). Tyres: box if this set has done its share. Either
/// says box; neither says stay out. Placeholder wording.</summary>
internal sealed record StrategyFact(FuelFact Fuel, TyreStintFact? Tyres, double? LitresPerLap, double ReserveLaps = 0) : EventFact
{
    public bool FuelShort => Fuel.LapsOfFuel < Fuel.LapsLeft;
    public bool TyresDue => Tyres is { Take: true };
    public bool Box => FuelShort || TyresDue;

    /// <summary>Litres to finish with the reserve (only the fill has it, 12-18), when a fill reaches the end; null = fill it.</summary>
    public double? LitresToFinish => FuelShort && Fuel.FullTankMakesIt && LitresPerLap is > 0 and { } perLap
        ? Math.Ceiling((Fuel.LapsLeft - Fuel.LapsOfFuel + Math.Max(0, ReserveLaps)) * perLap)
        : null;

    public override string ToSpeech()
    {
        string tyres = Tyres switch
        {
            null => "",
            { SetsLeft: <= 0 } => ", no tyres left",
            { Take: true } => ", 4 tyres",
            { } t => Box ? $", keep the tyres, {t.GreenLapsOnSet} of {Math.Round(t.IdealGreenLaps):0} green laps" : $", tyres {t.GreenLapsOnSet} of {Math.Round(t.IdealGreenLaps):0}",
        };
        if (!Box)
        {
            int spare = (int)Math.Floor(Fuel.LapsOfFuel - Fuel.LapsLeft);
            string fuel = spare <= 0 ? "Fuel to the end, just" : spare == 1 ? "Fuel to the end, 1 lap spare" : $"Fuel to the end, {spare} laps spare";
            return $"Stay out. {fuel}{tyres}";
        }
        string fill = !FuelShort ? "Fuel to the end"
            : LitresToFinish is { } litres ? $"{litres:0} litres finishes it"
            : Fuel.FullTankMakesIt ? "Fill it" : "Fill it, another stop to come";
        return $"Box. {fill}{tyres}";
    }
}

/// <summary>Leave the pits or lose a lap (Chris, 12-09). On stopping, the optional repair he'll have to
/// leave behind, of all the optional, so he hears whether he gets any (12-11); in minutes when the optional is over
/// <see cref="MinutesOverS"/> (12-15). Placeholder wording.</summary>
internal sealed record LeaveFact(int SecondsLeft, bool First, int? SpareOptionalS = null, int OptionalS = 0) : EventFact
{
    private const int MinutesOverS = 120;

    /// <summary>What leaving protects: a lap, or his place against <see cref="Position"/> (12-20).</summary>
    public LeaveFor For { get; init; } = LeaveFor.Lap;

    public int Position { get; init; }

    public override string ToSpeech() => SpareOptionalS is { } spare
            ? $"{(For == LeaveFor.Place ? $"To stay ahead of {Who(Position)}" : "To not get lapped")}, spare {SpareOf(spare, Math.Max(spare, OptionalS))}"
        : SecondsLeft <= 0 ? "Go now"
        : !First ? $"{SecondsLeft}"
        : For == LeaveFor.Place ? $"Leave in {SecondsLeft} to stay ahead of {Who(Position)}"
        : Position > 1 ? $"Leave in {SecondsLeft} or lose a lap to {Who(Position)}"
        : $"Leave in {SecondsLeft} or lose a lap";

    private static string SpareOf(int spare, int optional) => optional > MinutesOverS
        ? $"{PitFact.Span(spare)} of {PitFact.Span(optional)} optional repair"
        : $"{spare} of {optional} seconds of optional repair";
}

/// <summary>Too late to leave ahead of the leader, repairs still running (his, 12-20: "perhaps it's faster to let the leader's
/// by on out lap ... two birds one stone"): the seconds until it, and any cars close behind it, are past pit exit.
/// Placeholder wording.</summary>
internal sealed record LetByFact(int SecondsS, int Cars) : EventFact
{
    public override string ToSpeech()
    {
        string who = Cars <= 1 ? "the leader" : Cars == 2 ? "the leader and 1 more" : $"the leader and {Cars - 1} more";
        return $"Let {who} by, {(SecondsS == 1 ? "1 second" : $"{SecondsS} seconds")}";
    }
}

/// <summary>The engineer's countdown lines, said to the second, so rendered ahead (12-15, his: they came a second or two
/// late), and the short lines said over and over (12-15, his: "phrases that are said repeatedly could be cached"; at the
/// Glen 223 of 376 lines were repeats, 1-2 s each). A line not here is rendered when it's said.</summary>
internal static class CountdownPhrases
{
    /// <summary>Seconds back a lapping car is counted in from, rendered ahead.</summary>
    private const int LappingSeconds = 5;

    /// <summary>The longest string of faster cars whose lines are rendered ahead (A3, 12-30: at Motegi 12-29 "6 prototypes approaching,
    /// 3 seconds" took 1.9 s to render and the spotter cut it as the first of them came by); a longer one is rendered when it's said.
    /// His recordings to 12-29 had strings of up to 6.</summary>
    private const int MaxStringRendered = 8;

    /// <summary>A string of faster cars named, at any whole second up to the top mark (named inside the marks, it's said at its
    /// gap, 12-28), and for one or two the count after another call (12-20).</summary>
    private static IEnumerable<string> Approaching(string? className, int cars) =>
    [
        .. Enumerable.Range(1, ApproachWatch.DefaultMarksS.Max()).Select(s => new ApproachFact(s, First: true, -1, cars, className).ToSpeech()),
        .. cars > 2 ? [] : ApproachWatch.DefaultMarksS.Select(s => new ApproachFact(s, First: false, -1, cars, className) { Interrupted = true }.ToSpeech()),
    ];

    /// <summary>Said when iRacing connects.</summary>
    public const string Connected = "Connected";

    /// <summary>The places, laps, minutes and turns with a clip of their own: a full field, and what most races and tracks need.
    /// Past them the line is rendered when it's said.</summary>
    public const int MaxPlace = 40, MaxLaps = 60, MaxMinutes = 60, MaxTurn = 25;

    private static IEnumerable<string> Repairs() =>
    [
        .. PitStopWatch.MarksS.Select(m => new PitFact(PitMoment.Countdown, m, 0).ToSpeech()),
        new PitFact(PitMoment.RequiredDone, 0, 0).ToSpeech(), new PitFact(PitMoment.OptionalDone, 0, 0).ToSpeech(),
    ];

    private static IEnumerable<string> Timing() =>
    [
        .. Session.GriddingMarksS.Select(m => new TimeLeftFact(m, SessionType.Race, Gridding: true).ToSpeech()),
        .. QualiExitWatch.DefaultMarksS.Select(m => new QualiExitFact(m, First: true).ToSpeech()),
        new GridUpFact().ToSpeech(), new GriddingClosedFact().ToSpeech(), new PitClearFact().ToSpeech(),
        .. new[] { SessionType.Practice, SessionType.OpenQualify }
            .SelectMany(type => Session.SessionMarksS.Select(m => new TimeLeftFact(m, type, Gridding: false).ToSpeech())),
    ];

    /// <summary>Lines with no number, or one from a short list (12-23: 3 of 4 lines in his last 60 logs were rendered as they were
    /// said, 1 to 2 s each).</summary>
    private static IEnumerable<string> Fixed() =>
    [
        .. new[] { SessionFlags.Checkered, SessionFlags.White, SessionFlags.Red, SessionFlags.Black, SessionFlags.Meatball }.Select(FlagsChangedFact.Phrase),
        .. PenaltyFact.Fixed(),
        new PaceCarFact(Rolling: true).ToSpeech(), new SessionChangedFact().ToSpeech(), Connected,
        new ColdTyresFact(Reminder: false).ToSpeech(), new ColdTyresFact(Reminder: true).ToSpeech(),
        new IncidentRateBackFact().ToSpeech(), new SpotFact(1).ToSpeech(), new SpotFact(2).ToSpeech(),
        .. Enumerable.Range(1, MaxTurn).Select(n => new TurnFact([n]).ToSpeech()),
        .. Enumerable.Range(2, MaxPlace - 1).Select(p => new QualifyingFact(p, null, null, null, QualifyingCall.Dropped).ToSpeech()),
        .. Enumerable.Range(1, MaxPlace).Select(EventFact.YoureAt),
        .. Enumerable.Range(1, MaxLaps).Select(MilestoneFact.Laps),
        .. Enumerable.Range(1, MaxMinutes).Select(m => MilestoneFact.Minutes(m * 60)),
    ];

    /// <summary>Every fixed line once, the ones said to the second first.</summary>
    public static IReadOnlyList<string> All() => [.. Countdowns().Concat(Repairs()).Concat(Timing()).Concat(Fixed()).Distinct()];

    private static IEnumerable<string> Countdowns() =>
    [
        .. Enumerable.Range(1, 10).Select(n => new LeaveFact(n, First: false).ToSpeech()),
        new LeaveFact(0, First: false).ToSpeech(),
        .. PitLeaveWatch.DefaultMarksS.Where(m => m >= 10).Select(m => new LeaveFact(m, First: true).ToSpeech()),
        new PitBoxFact(5, First: true).ToSpeech(),
        new BoxReminderFact().ToSpeech(),
        .. new[] { SessionFlags.Yellow, SessionFlags.Green, SessionFlags.Debris }.Select(FlagsChangedFact.Phrase),
        new YellowClearedFact().ToSpeech(),
        new PaceCarFact(Rolling: false).ToSpeech(), new GetReadyFact().ToSpeech(),
        .. Enum.GetValues<OvalSpot>().Select(s => new PaceCarAtFact(s).ToSpeech()),
        new LappedAheadFact(1, LappedAheadWatch.DefaultMarkS, []).ToSpeech(),
        .. Enumerable.Range(1, LappingSeconds).Select(s => new BlueFact(0, s, First: false).ToSpeech()),
        .. Enumerable.Range(1, MaxStringRendered).SelectMany(n => Approaching(Session.Prototype, n)),
        .. Enumerable.Range(1, MaxStringRendered).SelectMany(n => Approaching(null, n)),
        .. Enumerable.Range(1, HotLapWatch.DefaultMarksS.Max()).Select(s => new HotLapFact(s, First: true).ToSpeech()), // named at its gap
    ];
}

/// <summary>Leave the box in qualifying (Chris, 12-14), counting down to his leave-by time: when the car leaves its box, not
/// pit exit, so it says the box (his OK, 12-25).</summary>
internal sealed record QualiExitFact(int SecondsLeft, bool First) : EventFact
{
    public override string ToSpeech() => SecondsLeft <= 0 ? "Go now" : First ? $"Leave your box in {SecondsLeft} seconds" : $"{SecondsLeft}";
}

/// <summary>The race plan on the grid (his, 12-14: "on the grid it'd be nice if it told me the current plan of when to
/// stop"): the strategy he saved, the laps it stops on and its tyres. <paramref name="SavedFor"/>: the length of his
/// saved plan when it isn't this race's, so this plan is from the fuel in the car (his, 12-20: "plan from the fuel in
/// the car and say so"). Placeholder wording.</summary>
internal sealed record RacePlanFact(Strategy Strategy, IReadOnlyList<int> StopLaps, IReadOnlyList<bool> StopTyres,
    RaceLength? SavedFor = null) : EventFact
{
    /// <summary>The laps he can stop early over the race without adding a stop (his, 12-20: "on the grid it could say how
    /// big that pot is"); null = not said (burn not known, or the plan's stops aren't the fewest the fuel needs).</summary>
    public int? SpareLaps { get; init; }

    public override string ToSpeech() =>
        (SavedFor is null ? $"Plan: {Stops()}" : $"{SavedForText(SavedFor)} Plan from the fuel in the car: {Stops()}")
        + (SpareLaps is { } n && StopLaps.Count > 0 ? $". {SpareFact.Sentence(n)}" : "");

    /// <summary>"Your saved plan is for 90 minutes, not this race."</summary>
    private static string SavedForText(RaceLength saved) => saved switch
    {
        { Laps: { } laps } => $"Your saved plan is for {laps} laps, not this race.",
        { Minutes: { } minutes } => $"Your saved plan is for {Math.Round(minutes):0} minutes, not this race.",
        _ => "Your saved plan isn't for this race.",
    };

    /// <summary>A strategy as the plan says it: "Full, then even with spare" (the pit wall shows it too, 12-30).</summary>
    public static string NameOf(Strategy strategy) => strategy switch
    {
        Strategy.Aggressive => "Even stints",
        Strategy.AggressiveTwo => "Full, then even",
        Strategy.FullThenEvenSpare => "Full, then even with spare",
        Strategy.OneStopFewer => "Save a stop",
        _ => "Full tanks",
    };

    /// <summary>"Full tanks, one stop, lap 24, 4 tyres".</summary>
    private string Stops()
    {
        string name = NameOf(Strategy);
        int n = StopLaps.Count;
        if (n == 0)
        {
            return $"{name}, no stop, fuel to the end";
        }
        string laps = n == 1 ? $"lap {StopLaps[0]}" : $"laps {string.Join(", ", StopLaps.Take(n - 1))} and {StopLaps[n - 1]}";
        int withTyres = StopTyres.Count(t => t);
        string tyres = withTyres == 0 ? "fuel only" : n == 1 ? "4 tyres"
            : withTyres == n ? "tyres at each" : $"tyres at {string.Join(" and ", StopLaps.Where((_, i) => i < StopTyres.Count && StopTyres[i]))}";
        return $"{name}, {(n == 1 ? "one stop" : $"{n} stops")}, {laps}, {tyres}";
    }
}

/// <summary>Where the fuel stands against the laps left: within <see cref="FuelFact.CloseLaps"/> either side is close.</summary>
internal enum FuelBand
{
    Short,
    CloseShort,
    CloseSpare,
    Enough,
}

/// <summary>Fuel to the end (Chris, 12-09). <paramref name="LapsOfFuel"/>: the fuel in the car counted from the start of
/// the lap he's on (as if at the line), no reserve off (his, 12-18: "we're short when that number is below the number we
/// need"; the reserve is only in a stop's fill). <paramref name="FullTankMakesIt"/>: a fill now reaches the end (caution);
/// <paramref name="OneStopMakesIt"/>: running what's in the car, then a fill, does (12-15). Placeholder wording.</summary>
internal sealed record FuelFact(double LapsOfFuel, int LapsLeft, bool FullTankMakesIt, bool Caution, bool OneStopMakesIt = false) : EventFact
{
    /// <summary>Within this many laps of running out or not, it's cutting it close (his, 12-18: half a lap); 0 = never.</summary>
    public double CloseLaps { get; init; }

    /// <summary>His burn, for the close call's litres; null = said in laps.</summary>
    public double? LitresPerLap { get; init; }

    /// <summary>Enough for the laps left but not one more, and the leader needs only this much quicker a lap for one
    /// more (his, 12-18): seconds; null when it isn't on a border.</summary>
    public double? ExtraLapGainS { get; init; }

    public FuelBand Band => (LapsOfFuel - LapsLeft) switch
    {
        var s when s >= 0 && s >= CloseLaps => FuelBand.Enough,
        >= 0 => FuelBand.CloseSpare,
        var s when -s < CloseLaps => FuelBand.CloseShort,
        _ => FuelBand.Short,
    };

    /// <summary>With a plan said, the stint instead (his, 12-20); null = the laps against the flag.</summary>
    public Stint? Stint { get; init; }

    public override string ToSpeech()
    {
        string said = Stint?.Say() ?? Said();
        return Caution ? $"Caution. {said}" : said;
    }

    private string Said()
    {
        double spare = LapsOfFuel - LapsLeft;
        string border = ExtraLapGainS is { } gain
            ? $". If the leader's {OneDecimal(Math.Max(0.1, Math.Round(gain, 1)))} a lap quicker, it's one more lap, and you're short" : "";
        if (Band is FuelBand.CloseSpare or FuelBand.CloseShort && LitresPerLap is > 0 and { } perLap)
        {
            double litres = Math.Abs(spare) * perLap;
            return Band == FuelBand.CloseSpare
                ? $"Fuel to the end, cutting it close, {Litres(litres)} spare{border}"
                : $"Cutting it close on fuel, {Litres(litres)} short, save {Litres(litres / Math.Max(1, LapsLeft))} a lap";
        }
        if (spare >= 0)
        {
            int laps = (int)Math.Floor(spare);
            string end = laps == 0 ? "Fuel to the end, just" : laps == 1 ? "Fuel to the end, 1 lap spare" : $"Fuel to the end, {laps} laps spare";
            return end + border;
        }
        return ShortSaid(spare);
    }

    /// <summary>Litres to a tenth, at least a tenth.</summary>
    private static string Litres(double litres)
    {
        double tenths = Math.Max(0.1, Math.Ceiling(litres * 10) / 10);
        return $"{OneDecimal(tenths)} {(tenths == 1 ? "litre" : "litres")}";
    }

    private string ShortSaid(double spare)
    {
        int shortLaps = (int)Math.Ceiling(-spare);
        string by = shortLaps == 1 ? "1 lap" : $"{shortLaps} laps";
        return (Caution, FullTankMakesIt || (!Caution && OneStopMakesIt)) switch
        {
            (true, true) => $"Short {by} on fuel, a fill now gets you to the end",
            (true, false) => $"Short {by} on fuel, a fill won't reach the end",
            (false, true) => $"Short {by} on fuel, one stop does it",
            (false, false) => $"Short {by} on fuel, more than one stop",
        };
    }
}

/// <summary>Counted into his pit box (Chris, 12-09: 5, 3, 2, 1). Placeholder wording.</summary>
internal sealed record PitBoxFact(int SecondsToBox, bool First) : EventFact
{
    public override string ToSpeech() => First ? $"Box in {SecondsToBox}" : $"{SecondsToBox}";
}

/// <summary>Repairs in the stall (Chris, 12-09). Placeholder wording.</summary>
internal sealed record PitFact(PitMoment Moment, double RequiredS, double OptionalS, bool Optional = false) : EventFact
{
    public override string ToSpeech() => Moment switch
    {
        PitMoment.Stopped when RequiredS <= 0 => $"Optional repairs {Span(OptionalS)}",
        PitMoment.Stopped => OptionalS > 0
            ? $"Repairs {Span(RequiredS)}, optional {Span(OptionalS)}"
            : $"Repairs {Span(RequiredS)}",
        PitMoment.RequiredDone => OptionalS > 0
            ? $"Required repairs done, optional {Span(OptionalS)} left"
            : "Repairs done",
        PitMoment.OptionalDone => "Optional repairs done",
        PitMoment.Countdown when RequiredS <= 3 => $"{RequiredS:0}",
        PitMoment.Countdown => Span(RequiredS),
        _ => throw new InvalidOperationException($"pit moment {Moment}"),
    };

    /// <summary>"6 minutes 33", "2 minutes", "30 seconds".</summary>
    public static string Span(double seconds)
    {
        long s = (long)Math.Ceiling(Math.Max(0, seconds));
        long minutes = s / 60, rest = s % 60;
        string m = minutes == 1 ? "1 minute" : $"{minutes} minutes";
        return minutes == 0 ? $"{rest} seconds" : rest == 0 ? m : $"{m} {rest}";
    }
}

/// <summary>Tyres against the track (Chris, 12-09), said only on a mismatch. On track it states the track and
/// the weather and orders nothing: no "box" without proof that a stop is faster (his, 12-24: "it needs to not command me to
/// box"). In the pits or out of the car, where changing them costs no stop, it suggests the fix (his words, 12-18). <paramref name="OnWets"/> is what's on
/// the car, so the fix is the other kind. When it's said: <see cref="TyreWatch"/>.</summary>
internal sealed record TyreFact(int Wetness, bool OnWets, bool InCar = true, bool InPits = false) : EventFact
{
    /// <summary>The weather now; null unknown (old recordings), and then it isn't said.</summary>
    public RainBand? Rain { get; init; }

    public override string ToSpeech()
    {
        string track = $"rack is {Wet(Wetness)}{Weather()}";
        return InCar && !InPits ? $"T{track}" : $"Consider setting to {(OnWets ? "dry" : "wet")} tyres, t{track}";
    }

    private string Weather() => Rain switch
    {
        null => "",
        RainBand.None => ", no rain",
        RainBand.Drizzle => ", drizzle",
        { } band => $", {band.ToString().ToLowerInvariant()} rain",
    };

    /// <summary>irsdk_TrackWetness in words.</summary>
    public static string Wet(int wetness) => wetness switch
    {
        1 => "dry",
        2 => "mostly dry",
        3 => "very lightly wet",
        4 => "lightly wet",
        5 => "moderately wet",
        6 => "very wet",
        7 => "extremely wet",
        _ => "of unknown wetness",
    };
}

/// <summary>On joining (Chris, 12-08): drivers here he has raced before. The three he's raced most
/// are named; the full list is on the settings page.</summary>
internal sealed record FamiliarDriversFact(IReadOnlyList<FamiliarDriver> Drivers) : EventFact
{
    public const int NamedMax = 3;

    public override string ToSpeech()
    {
        string Times(int n) => n switch { 1 => "once", 2 => "twice", _ => $"{n} times" };
        IEnumerable<string> named = Drivers.Take(NamedMax).Select(d => $"{RaceHistory.SpokenName(d.Name)} {Times(d.Times)}");
        return Drivers.Count == 1
            ? $"You've raced {RaceHistory.SpokenName(Drivers[0].Name)} before, {Times(Drivers[0].Times)}"
            : $"You've raced {Drivers.Count} of these drivers before: {string.Join(", ", named)}";
    }
}

/// <summary>On joining (Chris, 12-08): the field's strength and where his iRating ranks in it.</summary>
internal sealed record StrengthOfFieldFact(int Sof, int MyRank, int Field) : EventFact
{
    public override string ToSpeech() => $"Strength of field {Sof}. You're {Ordinal(MyRank)} of {Field} by iRating";

    private static string Ordinal(int n) => (n % 100) switch
    {
        11 or 12 or 13 => $"{n}th",
        _ => (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" },
    };
}

/// <summary>On joining (Chris, 12-08): the worst finish that still gains iRating (broadcast math).</summary>
internal sealed record IRatingLineFact(int BreakEven, int Field) : EventFact
{
    public override string ToSpeech() => BreakEven switch
    {
        0 => "Even a win loses iRating here",
        _ when BreakEven >= Field => "Any finish gains iRating",
        _ => $"P{BreakEven} or better gains iRating",
    };
}

/// <summary>A car ahead. <paramref name="CarIdx"/>: the car, so the gap can be measured again when it's said; -1 unknown.
/// "ahead" in the words (his, 12-13): a clue to where P4 is when he's lost track of his own position.</summary>
internal sealed record GapFact(int Position, double GapSAsPositive, int CarIdx = -1) : EventFact
{
    public override string ToSpeech() => Own + (Brief
        ? $"{Who(Position)} ahead, {OneDecimal(GapSAsPositive)} seconds"
        : $"Gap to {Who(Position)} ahead is {OneDecimal(GapSAsPositive)} seconds");
}

/// <summary>The fastest car behind (Chris, 12-09): "P5 gained 0.4, 1.8 behind", or when nobody
/// gained, "Fastest behind is P5, 0.2 slower". Placeholder wording.</summary>
/// <see cref="RateS"/>: what it gains a lap on typical pace, for the projection (12-10); null = <see cref="GainedS"/>.
/// 12-10, his wording: "P10 is faster than you by 0.7 seconds a lap. They'll catch you in 4 laps."; "behind" added 12-15
/// (his, the Glen: with no ahead or behind he had to work out where P26 was).
internal sealed record BehindFact(int Position, double GainedS, double GapS, int CarIdx = -1, CatchProjection? Projection = null, double? RateS = null) : EventFact
{
    public override string ToSpeech() => Own + (Brief ? InBrief() : InFull());

    private string InBrief() => GainedS < PaceWatch.GainedS ? $"{Who(Position)} behind, {OneDecimal(Math.Abs(GainedS))} slower"
        : Projection is null ? $"{Who(Position)} behind, {OneDecimal(GainedS)} quicker"
        : $"{Who(Position)} catching you{InLaps(Projection)}";

    private string InFull() => (GainedS >= PaceWatch.GainedS
        ? $"{Who(Position)} behind is faster than you by {OneDecimal(GainedS)} seconds a lap"
        : $"Fastest behind is {Who(Position)}, {OneDecimal(Math.Abs(GainedS))} slower")
        + (Projection is { } p ? $"\n{p.Say(ahead: false)}" : "");
}

/// <summary>The leader will lap him at this pace (12-10, his: a heads-up laps in advance).</summary>
internal sealed record LappedFact(int Position, int CarIdx, int Laps) : EventFact
{
    /// <summary>Whether boxing now would cost a stop, with one still to make (his, 12-20: told he's getting lapped, "I'm going
    /// to wonder can we pit to avoid this? ... if we pit now we'd have to stop again, stay out until planned stop").</summary>
    public BoxNow? Box { get; init; }

    public override string ToSpeech()
    {
        string line = Laps <= 1 ? "The leader will lap you next lap" : $"The leader will lap you in {Laps} laps";
        return Box is { AddsAStop: true, PlannedInLaps: { } planned }
            ? $"{line}. Boxing now adds a stop, stay out, planned stop in {planned} laps"
            : line;
    }
}

/// <summary>Boxing at the next pit entry against running this fuel out first. <paramref name="PlannedInLaps"/>: the lap the
/// fuel runs to, the one he's on included; null with fuel to the flag.</summary>
internal sealed record BoxNow(bool AddsAStop, int? PlannedInLaps);

/// <summary>Whole laps from the start of the lap he's on (<see cref="BoxAheadWatch.Counts"/>).</summary>
internal sealed record StintCounts(int BoxLaps, int FuelLaps, int TankLaps, int LapsLeft);

/// <summary>The stint he's on until the box (his, 12-20, the Glen: "Short 53 laps on fuel" on lap 3, with the plan already
/// said on the grid: "yeah no shit"): minutes in a timed race, laps in a lap race; or fueled to the end. Leaving the box,
/// the stint; mid-stint, what's left of it (his: "that wording feels weird if it's mid stint").</summary>
internal sealed record Stint(bool ToTheEnd, int Minutes = 0, int Laps = 0, bool Leaving = false)
{
    /// <summary>Leaving the box: the laps he can still stop early over the rest of the race (<see cref="FuelWindowWatch"/>);
    /// null = not said.</summary>
    public int? SpareLaps { get; init; }

    public string Say()
    {
        if (ToTheEnd)
        {
            return "Fueled to the end";
        }
        string length = Laps > 0 ? $"{Laps} {(Laps == 1 ? "lap" : "laps")}" : $"{Minutes} {(Minutes == 1 ? "minute" : "minutes")}";
        string spare = Leaving && SpareLaps is { } n ? $", {SpareFact.Early(n)}" : "";
        return Leaving ? $"This stint will be {length}{spare}" : $"{length} to your stop";
    }
}

/// <summary>What the box-ahead call says (<see cref="BoxAheadWatch"/>).</summary>
internal enum BoxAheadCall
{
    /// <summary>His fuel won't reach the pit entry after next: box this lap (his, 12-14: "pit to not run out of fuel"),
    /// whatever the leader is doing.</summary>
    Fuel,
    /// <summary>Practice and test drives (his 12-19 suite, built 01-02): the same reach-the-box test, no finish to be short of;
    /// the reason in the line (his wording, 12-19) and no service.</summary>
    PracticeFuel,
    /// <summary>The window is closing: box within <see cref="BoxAheadFact.Laps"/> laps.</summary>
    Within,
    /// <summary>The window has closed: stay out until the leader is by.</summary>
    Missed,
    /// <summary>The leader is by (sooner than the pace said): box.</summary>
    LeaderBy,
    /// <summary>The leader catches him before the next pit entry: box this lap (his, 12-13).</summary>
    Catching,
}

/// <summary>Box ahead of the class leader (12-13, his: "box within 3 laps works", every lap; missed it, go as long as
/// possible until the leader is by). Wording his for Within; Missed and LeaderBy are Claude's, awaiting his OK.</summary>
internal sealed record BoxAheadFact(BoxAheadCall Call, int Laps = 0) : EventFact
{
    /// <summary>What to set for the stop, on a "box this lap" (his, 12-13).</summary>
    public PitPlan? Service { get; init; }

    /// <summary>He comes in at the next pit entry.</summary>
    public bool IsBoxThisLap => Call is BoxAheadCall.Fuel or BoxAheadCall.PracticeFuel or BoxAheadCall.LeaderBy or BoxAheadCall.Catching || (Call == BoxAheadCall.Within && Laps <= 1);

    public override string ToSpeech() => Line() + (Service is { } s ? $"\n{s.Say()}" : "");

    private string Line() => Call switch
    {
        BoxAheadCall.Within when Laps <= 1 => "Box this lap to stay ahead of the leader, no extra stop",
        BoxAheadCall.Within => $"Box within {Laps} laps to stay ahead of the leader, no extra stop",
        BoxAheadCall.Missed => "Too late to box ahead of the leader. Stay out till they're by",
        BoxAheadCall.Catching => "The leader will catch you this lap. Box this lap",
        BoxAheadCall.Fuel => "Box this lap",
        BoxAheadCall.PracticeFuel => "Box this lap or you run out next lap",
        _ => "Leader's by. Box this lap",
    };
}

/// <summary>The stop's service: tyres or not, litres to add.</summary>
internal sealed record PitPlan(bool Tyres, double Litres)
{
    public string Say() => (Tyres ? "4 tyres, add " : "Fuel only, add ") + $"{Litres:0} litres";
}

/// <summary>The reminder on the lap he's coming in, before pit entry (<see cref="BoxReminder"/>; his wording, 12-13).</summary>
internal sealed record BoxReminderFact : EventFact
{
    public override string ToSpeech() => "Box, box";
}

/// <summary>The car that was catching him has stopped gaining (12-10, his: "hey, good job").</summary>
internal sealed record PullingAwayFact(int Position, int CarIdx) : EventFact
{
    public override string ToSpeech() => $"{Own}You're pulling away from {Who(Position)}";
}

/// <summary>No car ahead was caught: the slowest of them was still this much quicker.</summary>
internal sealed record SlowestAheadFact(int Position, double QuickerSAsPositive) : EventFact
{
    /// <summary>Under 0.05 s speaks as 0.0: said as a tie (Chris, 12-08), still worth hearing.</summary>
    public const double TieS = 0.05;

    public override string ToSpeech() => Own + (QuickerSAsPositive < TieS, Brief) switch
    {
        (true, true) => $"Even with {Who(Position)}",
        (true, false) => $"Even with {Who(Position)}, the slowest ahead",
        (false, true) => $"{Who(Position)} ahead, {OneDecimal(QuickerSAsPositive)} quicker",
        (false, false) => $"Slowest ahead is {Who(Position)}, {OneDecimal(QuickerSAsPositive)} quicker",
    };
}

/// <summary>A race milestone reached at the player's crossing (Program.Constants: half and a
/// quarter left, 10/5/3/1 laps to go). Never said as a percentage (Chris, 12-08): a percentage
/// milestone is the time left in a timed race, the laps left in a lap race, as they stand at the
/// crossing. Placeholder wording until his phrases.</summary>
internal sealed record MilestoneFact(
    RaceDistanceMilestone Milestone, DurationType Duration, double? TimeLeftS, int? LapsLeft) : EventFact
{
    /// <summary>Null when a percentage milestone has no time or laps to say it with.</summary>
    public static MilestoneFact? From(RaceDistanceMilestone milestone, DurationType duration, double? timeLeftS, int? lapsLeft)
    {
        ArgumentNullException.ThrowIfNull(milestone);
        bool sayable = milestone is LapsRemainingMilestone
            || (duration == DurationType.Timed && timeLeftS is >= 0)
            || (duration == DurationType.Laps && lapsLeft is >= 1);
        return sayable ? new MilestoneFact(milestone, duration, timeLeftS, lapsLeft) : null;
    }

    public override string ToSpeech() => Milestone switch
    {
        // Passed between crossings (a jump): the laps actually left, never more than the milestone.
        LapsRemainingMilestone laps => Laps(Math.Min(laps.LapsRemaining, LapsLeft is { } left && left >= 1 ? left : laps.LapsRemaining)),
        // Halfway is its own call (Chris, 12-09: "halfway home", not just "20 to go").
        PercentRemainingMilestone { PercentRemaining: Half } when Duration == DurationType.Laps && LapsLeft is { } laps => $"Halfway home, {Laps(laps)}",
        PercentRemainingMilestone { PercentRemaining: Half } when Duration == DurationType.Timed && TimeLeftS is { } s => $"Halfway home, {Minutes(s)}",
        PercentRemainingMilestone when Duration == DurationType.Laps && LapsLeft is { } laps => Laps(laps),
        PercentRemainingMilestone when Duration == DurationType.Timed && TimeLeftS is { } s => Minutes(s),
        _ => throw new InvalidOperationException($"milestone {Milestone} has nothing to say it with"),
    };

    private const double Half = 0.5;

    public static string Laps(int laps) => laps == 1 ? "Last lap" : $"{laps} laps to go";

    public static string Minutes(double seconds)
    {
        long minutes = Math.Max(1, (long)Math.Round(seconds / 60));
        return minutes == 1 ? "1 minute left" : $"{minutes} minutes left";
    }
}

/// <see cref="RateSAsPositive"/>: his gain a lap on typical pace, for the projection (12-10); null = the gain this lap.
internal sealed record CaughtFact(int Position, double GainSAsPositive, GapFact Gap, CatchProjection? Projection = null, double? RateSAsPositive = null) : EventFact
{
    public override string ToSpeech() =>
        Own + (Brief ? $"Catching {Who(Position)}{InLaps(Projection)}"
        : $"Faster than {Who(Position)} by {OneDecimal(GainSAsPositive)} seconds\n{Gap.ToSpeech()}" // his last lap against their typical (12-10, his wording)
        + (Projection is { } p ? $"\n{p.Say(ahead: true)}" : ""));
}

/// <summary>Where the gain, kept up, gets him (Chris, 12-09): within <paramref name="WithinS"/> of the
/// car (0 = on them) in <paramref name="Laps"/> laps, "in 5 laps", not "with 67 to go" (his, after
/// Pocono). Worked out again from the gap measured when it's said; <paramref name="SettingS"/> is the
/// "within" setting it came from.</summary>
internal sealed record CatchProjection(int Laps, double WithinS, double SettingS = 1.0)
{
    public string Say(bool ahead)
    {
        // "Catch" = within the setting (12-10, his: better English than "they'll be within 0.7 seconds").
        string when = Laps <= 1 ? "next lap" : $"in {Laps} laps";
        return ahead ? $"You'll catch them {when}" : $"They'll catch you {when}";
    }
}

/// <summary>In practice, what the race briefing just learnt from his laps, and what practice should get next (his ask,
/// 12-11: "tell me when an unknown thing becomes known, and what's next in the practice"). <paramref name="Next"/> null:
/// nothing left that driving can get.</summary>
internal sealed record PracticeProgressFact(IReadOnlyList<string> Known, string? Next) : EventFact
{
    public override string ToSpeech()
    {
        List<string> names = [.. Known.Select((n, i) => i == 0 ? n : n.ToLowerInvariant())];
        string known = names.Count switch
        {
            0 => "",
            1 => $"{names[0]} known.",
            _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]} known.",
        };
        string next = Next is { Length: > 0 } n ? $"Next: {n}." : "That's everything practice can get.";
        return known.Length == 0 ? next : $"{known} {next}";
    }
}

/// <summary>The answer to one of his requests asked on the key (his, 12-30), or "Say again" when his words asked for none
/// (<paramref name="Request"/> null). <paramref name="Text"/> is worked out from the race as it's said, not when the clip
/// ended (Pipeline, as gaps are measured again when said).</summary>
internal sealed record AnswerFact(AskRequest? Request, string Text) : EventFact
{
    /// <summary>What Soma says when it can't tell what he asked (his, 12-30: a short "Say again").</summary>
    public const string SayAgain = "Say again.";

    public override string ToSpeech() => Text;
}
