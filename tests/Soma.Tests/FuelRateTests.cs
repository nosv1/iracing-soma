namespace Soma.Tests;

/// <summary>The burn each lap (his, 12-29): "1.76 a minute, 3.20 a lap" after the line, his 12-29 test's lap 4 (3.20 L at 1:49.20).</summary>
public class FuelRateTests
{
    private static Session Crossing(SessionType type, double fuelL, int lap)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        session.FuelLevelL = fuelL;
        var me = new Car(0, 1, 0, 0, TrackSurface.OnTrack, 0.001, lap);
        me.Laps[0] = new Dictionary<int, Lap> { [lap] = new Lap(0, 0, lap, 109.20, 0, 0) { Green = true } };
        me.Events.Add(CarEvent.NewLap);
        session.Cars[0] = me;
        return session;
    }

    /// <summary>Practice and test drives always; a race only with Save a stop his strategy; never qualifying (his, 12-29:
    /// "should be reduced to practice or test drive unless a save a stop strat is selected").</summary>
    [Theory]
    [InlineData(SessionType.Practice, false, true)]
    [InlineData(SessionType.Testing, false, true)]
    [InlineData(SessionType.Unknown, false, false)]
    [InlineData(SessionType.Race, false, false)]
    [InlineData(SessionType.Race, true, true)]
    [InlineData(SessionType.LoneQualify, true, false)]
    internal void SaidInPracticeAndWhenSavingAStop(SessionType type, bool savingAStop, bool said)
    {
        var watch = new FuelRateWatch();
        Assert.Null(watch.Update(Crossing(type, 70.0, 3), savingAStop)); // the first line only marks the fuel
        FuelRateFact? fact = watch.Update(Crossing(type, 66.8, 4), savingAStop);
        Assert.Equal(said, fact is not null);
        if (fact is not null)
        {
            Assert.Equal("1.76 a minute, 3.20 a lap", fact.ToSpeech());
        }
    }
}
