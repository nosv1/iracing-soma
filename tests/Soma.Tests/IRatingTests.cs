namespace Soma.Tests;

/// <summary>Chris, 12-08: iRating line and strength of field. The math is the broadcast project's
/// (claude-broadcasts-iracing src/broadcast/irating.py, the community's reverse-engineered formula):
/// expected numbers below are that Python run on the 12-08 Spa field (position_lag YAML).</summary>
public class IRatingTests
{
    private static FieldRatings Spa => FieldRatings.From(Recordings.Frames("position_lag")[0].Info)!;

    [Fact]
    public void TheFieldIsHisClassWithRatings()
    {
        FieldRatings field = Spa;
        Assert.Equal(30, field.Ratings.Count);
        Assert.Equal(1907, field.Ratings[field.Me]);
        Assert.Equal(15, field.MyRank);
    }

    [Fact]
    public void StrengthOfFieldMatchesTheBroadcastMath() => Assert.Equal(1893, Spa.StrengthOfField);

    [Fact]
    public void IRatingLineMatchesTheBroadcastMath()
    {
        FieldRatings field = Spa;
        Assert.Equal(15, IRating.BreakEvenPosition(field.Ratings, field.Me));
        Assert.Equal(95.2098, IRating.ChangeAt(field.Ratings, field.Me, 1), 4);
        Assert.Equal(-96.1902, IRating.ChangeAt(field.Ratings, field.Me, 30), 4);
    }

    [Fact]
    public void Spoken()
    {
        Assert.Equal("Strength of field 1893. You're 15th of 30 by iRating", new StrengthOfFieldFact(1893, 15, 30).ToSpeech());
        Assert.Equal("P15 or better gains iRating", new IRatingLineFact(15, 30).ToSpeech());
        Assert.Equal("Any finish gains iRating", new IRatingLineFact(30, 30).ToSpeech());
    }
}
