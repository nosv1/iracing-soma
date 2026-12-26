namespace Soma.Tests;

/// <summary>Which cars a call has been said about lately, shared by the lapping car, blue flags ahead, faster cars, hot laps and the
/// pit exit (12-25: five copies, three of which carried practice into the race).</summary>
public class QuietCarsTests
{
    private static Session At(double time, int session = 0, int subSession = 0)
    {
        Session now = SessionFlagTests.SessionWith(SessionFlags.None);
        (now.SessionTime, now.SessionNum, now.SubSessionId) = (time, session, subSession);
        return now;
    }

    [Theory]
    [InlineData(1559, 0, 0, true)]
    [InlineData(1560, 0, 0, false)]
    [InlineData(1510, 1, 0, false)] // the race after the practice
    [InlineData(1510, 0, 1, false)] // another event
    public void QuietForItsTimeInItsSession(double time, int session, int subSession, bool quiet)
    {
        var said = new QuietCars(60);
        said.Said(At(1500), 7);
        Assert.Equal(quiet, said.IsQuiet(At(time, session, subSession), 7));
        Assert.False(said.IsQuiet(At(time, session, subSession), 8));
    }

    /// <summary>Rule 3: a full field starts it over; a car already in it doesn't.</summary>
    [Fact]
    public void ItHoldsAFieldAtMost()
    {
        var said = new QuietCars(60);
        foreach (int car in Enumerable.Range(0, QuietCars.MaxCars))
        {
            said.Said(At(1), car);
        }
        said.Said(At(2), 0);
        Assert.True(said.IsQuiet(At(3), 5));
        said.Said(At(3), QuietCars.MaxCars);
        Assert.False(said.IsQuiet(At(4), 5));
        Assert.True(said.IsQuiet(At(4), QuietCars.MaxCars));
    }
}
