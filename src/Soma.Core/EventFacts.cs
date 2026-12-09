using System.Globalization;

namespace Soma;

/// <summary>What Soma will say: raw numbers, rounded only when spoken.</summary>
internal abstract record EventFact
{
    public abstract string ToSpeech();

    protected static string OneDecimal(double value) =>
        value.ToString("0.0", CultureInfo.InvariantCulture);
}

internal sealed record SessionChangedFact : EventFact
{
    public override string ToSpeech() => "session changed";
}

/// <summary>One phrase per flag (Chris, 12-09: "yellow", not "YellowWaving flag").</summary>
internal sealed record FlagsChangedFact(SessionFlags NewFlag, YellowCause? Cause = null) : EventFact
{
    /// <summary>Placeholder wording for the cause (Chris, 12-09: phrasing later).</summary>
    public override string ToSpeech() => Cause is { } cause
        ? $"{Phrase(NewFlag)}. P{cause.Position} caused it{(cause.Lapped ? ", lapped car" : "")}"
        : Phrase(NewFlag);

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
internal sealed record PaceCarFact(bool Rolling) : EventFact
{
    public override string ToSpeech() => Rolling ? "Pace car is rolling" : "Pace car in the pits";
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

/// <summary>Incidents (Chris, 12-09): "2x, 6 total. 11 to the penalty, over budget by 2, 1 every 3
/// laps from here". <paramref name="Next"/>, <paramref name="OverBudget"/> and <paramref name="LapsLeft"/>
/// are for races with a limit; the budget from here is per lap (his pick, 12-09).</summary>
internal sealed record IncidentFact(int Added, int Total, (int At, bool IsDq)? Next, double? OverBudget, int? LapsLeft = null) : EventFact
{
    /// <summary>At this many a lap or more there's room enough not to say it (Claude's number, 12-09).</summary>
    public const double RoomyPerLap = 2;

    /// <summary>The rest of the race's allowance, spread per lap: what stays under the next line
    /// (the line itself triggers it). Null without a line or laps left, or with nothing to spare.</summary>
    public string? FromHere()
    {
        if (Next is not { } next || LapsLeft is not { } laps || laps <= 0)
        {
            return null;
        }
        int spare = next.At - 1 - Total;
        if (spare <= 0)
        {
            return null; // "1 to the penalty" already says it
        }
        double lapsEach = (double)laps / spare;
        if (1 / lapsEach >= RoomyPerLap)
        {
            return null; // plenty to spare: "12 a lap" says nothing (12-09 sprints)
        }
        if (lapsEach >= 1.5)
        {
            return $"1 every {(long)Math.Round(lapsEach, MidpointRounding.AwayFromZero)} laps from here";
        }
        return lapsEach >= 1 ? "1 a lap from here" : $"{OneDecimal(spare / (double)laps).Replace(".0", "", StringComparison.Ordinal)} a lap from here";
    }

    public override string ToSpeech()
    {
        string said = $"{Added}x, {Total} total";
        if (Next is { } next)
        {
            said += $". {next.At - Total} to the {(next.IsDq ? "DQ" : "penalty")}";
        }
        if (OverBudget is { } over)
        {
            long by = (long)Math.Round(over, MidpointRounding.AwayFromZero);
            said += by > 0 ? $", over budget by {by}" : ", under budget";
        }
        if (FromHere() is { } fromHere)
        {
            said += $", {fromHere}";
        }
        return said;
    }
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

internal sealed record GapFact(int Position, double GapSAsPositive) : EventFact
{
    public override string ToSpeech() => $"Gap to P{Position} is {OneDecimal(GapSAsPositive)} seconds";
}

/// <summary>No car ahead was caught: the slowest of them was still this much quicker.</summary>
internal sealed record SlowestAheadFact(int Position, double QuickerSAsPositive) : EventFact
{
    /// <summary>Under 0.05 s speaks as 0.0: said as a tie (Chris, 12-08), still worth hearing.</summary>
    public const double TieS = 0.05;

    public override string ToSpeech() => QuickerSAsPositive < TieS
        ? $"Even with P{Position}, the slowest ahead"
        : $"Slowest ahead is P{Position}, {OneDecimal(QuickerSAsPositive)} quicker";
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
        PercentRemainingMilestone when Duration == DurationType.Laps && LapsLeft is { } laps => Laps(laps),
        PercentRemainingMilestone when Duration == DurationType.Timed && TimeLeftS is { } s => Minutes(s),
        _ => throw new InvalidOperationException($"milestone {Milestone} has nothing to say it with"),
    };

    private static string Laps(int laps) => laps == 1 ? "Last lap" : $"{laps} laps to go";

    private static string Minutes(double seconds)
    {
        long minutes = Math.Max(1, (long)Math.Round(seconds / 60));
        return minutes == 1 ? "1 minute left" : $"{minutes} minutes left";
    }
}

internal sealed record CaughtFact(int Position, double GainSAsPositive, GapFact Gap) : EventFact
{
    public override string ToSpeech() =>
        $"Caught P{Position} by {OneDecimal(GainSAsPositive)} seconds\n{Gap.ToSpeech()}";
}
