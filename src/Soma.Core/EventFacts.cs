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

internal sealed record FlagsChangedFact(SessionFlags NewFlag) : EventFact
{
    public override string ToSpeech() => $"{NewFlag} flag";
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

/// <summary>A race milestone reached at the player's crossing (Program.Constants: halfway, 25%
/// left, 10/5/3/1 laps to go). Wording is a placeholder until his phrases (12-08).</summary>
internal sealed record MilestoneFact(RaceDistanceMilestone Milestone) : EventFact
{
    public override string ToSpeech() => Milestone switch
    {
        LapsRemainingMilestone { LapsRemaining: 1 } => "Last lap",
        LapsRemainingMilestone laps => $"{laps.LapsRemaining} laps to go",
        PercentRemainingMilestone { PercentRemaining: 0.5 } => "Halfway",
        PercentRemainingMilestone pct => $"{Math.Round(pct.PercentRemaining * 100)} percent to go",
        _ => throw new InvalidOperationException($"unknown milestone {Milestone}"),
    };
}

internal sealed record CaughtFact(int Position, double GainSAsPositive, GapFact Gap) : EventFact
{
    public override string ToSpeech() =>
        $"Caught P{Position} by {OneDecimal(GainSAsPositive)} seconds\n{Gap.ToSpeech()}";
}
