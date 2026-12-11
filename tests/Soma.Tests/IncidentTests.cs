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

    /// <summary>Time left in a lap race: laps left at his typical lap, not his best (Chris, 12-11). Laps 60, 61,
    /// 59 (best), 62, 70: the middle 3 average 61; 10 laps left = 610 s.</summary>
    [Fact]
    public void LapRaceTimeLeftIsAtHisTypicalLap()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        session.DurationType = DurationType.Laps;
        session.SessionLapsRemain = 10;
        session.Cars[0] = PaceWindowTests.WithLaps(0, 60, 61, 59, 62, 70);
        Assert.Equal(610, IncidentWatch.TimeLeftS(session)!.Value, 9);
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

    /// <summary>12-09: close to a line (4 or fewer), the specifics.</summary>
    [Theory]
    [InlineData(1, 24, 25, true, "Off track, you're at 24x. 1 to the DQ")]
    [InlineData(2, 14, 17, false, "Loss of control, you're at 14x. 3 to the penalty")]
    public void CloseToALineSaysHowClose(int added, int total, int at, bool isDq, string said) =>
        Assert.Equal(said, new IncidentFact(added, total, (at, isDq), 0, 3600).ToSpeech());

    /// <summary>12-09: far from it, a feel: 10 to spare (6 of 17) over the time left, rounded down.</summary>
    [Theory]
    [InlineData(27000, "Loss of control, you're at 6x. 1 every 45 minutes from here")] // 45 min each
    [InlineData(36000, "Loss of control, you're at 6x. 1 an hour from here")] // 60
    [InlineData(32400, "Loss of control, you're at 6x. 1 every 45 minutes from here")] // 54: down to 45
    [InlineData(3000, "Loss of control, you're at 6x. 1 every 5 minutes from here")] // 5
    [InlineData(100000, "Loss of control, you're at 6x. 1 every 2 hours from here")] // 166: capped
    public void FarFromALineSaysOneEverySpan(double timeLeftS, string said) =>
        Assert.Equal(said, new IncidentFact(2, 6, (17, false), 0, timeLeftS).ToSpeech());

    [Fact]
    public void NoTimeLeftKnownSaysJustTheCount() =>
        Assert.Equal("Loss of control, you're at 6x", new IncidentFact(2, 6, (17, false), 0, null).ToSpeech());

    /// <summary>12-09: the kind of incident, not the points ("off track, you're at 2x").</summary>
    [Theory]
    [InlineData(1, "Off track")]
    [InlineData(2, "Loss of control")]
    [InlineData(4, "Contact")]
    [InlineData(6, "Incidents")]
    public void KindFromThePoints(int added, string kind) => Assert.Equal(kind, IncidentFact.Kind(added));

    [Fact]
    public void PracticeSaysJustTheCount() =>
        Assert.Equal("Off track, you're at 3x", new IncidentFact(1, 3, null, null).ToSpeech());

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
