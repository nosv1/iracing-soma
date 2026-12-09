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
    public override string ToSpeech() =>
        $"Slowest ahead is P{Position}, {OneDecimal(QuickerSAsPositive)} quicker";
}

internal sealed record CaughtFact(int Position, double GainSAsPositive, GapFact Gap) : EventFact
{
    public override string ToSpeech() =>
        $"Caught P{Position} by {OneDecimal(GainSAsPositive)} seconds\n{Gap.ToSpeech()}";
}
