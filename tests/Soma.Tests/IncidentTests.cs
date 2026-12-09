namespace Soma.Tests;

/// <summary>Incidents (Chris, 12-09): each settled change said with the next line and the budget;
/// his laps marked clean or not. Lines from 12-08's YAML: DQ 25, penalty at 17 then every 17.</summary>
public class IncidentTests
{
    private static readonly IncidentLimits Official = new(Dq: 25, FirstPenalty: 17, PenaltyEvery: 17);

    [Theory]
    [InlineData(0, 17, false)]
    [InlineData(16, 17, false)]
    [InlineData(17, 25, true)]
    [InlineData(24, 25, true)]
    public void NextLineIsTheNearestPenaltyOrTheDq(int count, int at, bool isDq) =>
        Assert.Equal((at, isDq), Official.NextLine(count));

    [Fact]
    public void PenaltiesRepeatPastTheFirstWithoutADq()
    {
        var noDq = new IncidentLimits(FirstPenalty: 17, PenaltyEvery: 17);
        Assert.Equal((34, false), noDq.NextLine(17));
        Assert.Equal((51, false), noDq.NextLine(40));
    }

    [Fact]
    public void UnlimitedHasNoLine()
    {
        Assert.Null(IncidentLimits.None.NextLine(5));
        Assert.Null(IncidentLimits.None.FirstLine);
        Assert.Equal(17, Official.FirstLine);
    }

    /// <summary>A lap race of 20 laps where the player (car 0) is <paramref name="distance"/> laps in.</summary>
    private static Session Race(int incidents, double time, double distance = 5.5, bool crossing = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.DurationType = DurationType.Laps;
        session.SessionLapsTotal = 20;
        session.SessionTime = time;
        session.PlayerIncidents = incidents;
        session.IncidentLimits = Official;
        var car = new Car(0, 2, 0, 0, TrackSurface.OnTrack, 0, 1) { EventLapsCompleted = (int)distance, LapDist = distance % 1 };
        if (crossing)
        {
            car.Events.Add(CarEvent.NewLap);
        }
        session.Cars[0] = car;
        return session;
    }

    [Fact]
    public void StepsCloseTogetherAreSaidOnceSettled()
    {
        var watch = new IncidentWatch();
        Assert.Null(watch.Update(Race(0, 100)));
        Assert.Null(watch.Update(Race(2, 101)));
        Assert.Null(watch.Update(Race(4, 102))); // still climbing
        IncidentFact? said = watch.Update(Race(4, 104.5));
        Assert.NotNull(said);
        Assert.Equal(4, said.Added);
        Assert.Equal(4, said.Total);
        Assert.Null(watch.Update(Race(4, 110)));
    }

    [Fact]
    public void CountAtJoiningIsNotSaid()
    {
        var watch = new IncidentWatch();
        Assert.Null(watch.Update(Race(6, 100)));
        Assert.Null(watch.Update(Race(6, 105)));
    }

    /// <summary>Line 17 over 20 laps: 0.85 a lap. 5.5 laps in that's 4.7; 8 is over by 3.</summary>
    [Fact]
    public void BudgetIsTheFirstLineSpreadOverTheRace()
    {
        Assert.Equal(8 - 4.675, IncidentWatch.Budget(Race(8, 0), 8)!.Value, 6);
        Session timed = Race(8, 0);
        timed.DurationType = DurationType.Timed;
        timed.SessionTimeTotal = 1200;
        timed.SessionTimeRemain = 900; // a quarter done: 4.25
        Assert.Equal(8 - 4.25, IncidentWatch.Budget(timed, 8)!.Value, 6);
    }

    [Fact]
    public void NoBudgetOutsideARace()
    {
        Session practice = Race(3, 0);
        practice.SessionType = SessionType.Practice;
        Assert.Null(IncidentWatch.Budget(practice, 3));
    }

    [Theory]
    [InlineData(2, 6, 17, false, 1.4, "2x, 6 total. 11 to the penalty, over budget by 1")]
    [InlineData(1, 24, 25, true, 6.2, "1x, 24 total. 1 to the DQ, over budget by 6")]
    [InlineData(4, 4, 17, false, -0.7, "4x, 4 total. 13 to the penalty, under budget")]
    public void SaidWithTheLineAndBudget(int added, int total, int at, bool isDq, double over, string said) =>
        Assert.Equal(said, new IncidentFact(added, total, (at, isDq), over).ToSpeech());

    /// <summary>His pick (12-09): the budget from here, per lap. 6 total, penalty at 17: 10 to spare.</summary>
    [Theory]
    [InlineData(30, "1 every 3 laps from here")]
    [InlineData(12, "1 a lap from here")]
    [InlineData(7, "1.4 a lap from here")]
    public void BudgetFromHereIsPerLap(int lapsLeft, string fromHere) =>
        Assert.Equal(fromHere, new IncidentFact(2, 6, (17, false), 1.0, lapsLeft).FromHere());

    [Fact]
    public void PlentyToSpareSaysNoBudget() =>
        Assert.Null(new IncidentFact(2, 6, (17, false), -3.0, 5).FromHere());

    [Fact]
    public void NothingToSpareSaysNoBudget() =>
        Assert.Null(new IncidentFact(1, 16, (17, false), 3.0, 5).FromHere());

    [Fact]
    public void PracticeSaysJustTheCount() =>
        Assert.Equal("1x, 3 total", new IncidentFact(1, 3, null, null).ToSpeech());

    [Fact]
    public void LapWithAnIncidentIsNotClean()
    {
        var watch = new IncidentWatch();
        watch.Update(Race(0, 100, crossing: true));
        watch.Update(Race(0, 190, crossing: true));
        Assert.True(watch.LastLapClean);
        watch.Update(Race(2, 230));
        watch.Update(Race(2, 280, crossing: true));
        Assert.False(watch.LastLapClean);
        watch.Update(Race(2, 370, crossing: true));
        Assert.True(watch.LastLapClean);
    }
}
