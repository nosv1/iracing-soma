namespace Soma.Tests;

/// <summary>Tyres or not under a caution (<see cref="TyreStintWatch"/>, his 12-09 after Pocono): the green laps still to come
/// shared evenly across the sets left. 12-28, from the mutation run: <c>Advice</c> was run by no fast test, only the golden
/// transcripts (12-09 Pocono: "keep the tyres, 5 of 26 green laps"). Each rule of the count and the share, by hand. Stryker on
/// the file after: 44 of 45; left, the counter's starting value, which only decides whether a 0 is reset to 0.</summary>
public class TyreStintTests
{
    /// <summary>A frame: laps left, sets used (the start's included) and still available, the series' limit, and whether he crossed
    /// the line past his first lap.</summary>
    private sealed record State(int LapsLeft = 50, int SetsUsed = 1, int SetsAvailable = 2, int Limit = 3, bool Crossed = true,
        bool PastLapOne = true);

    private static Session At(State s, SessionType type = SessionType.Race)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        (session.DurationType, session.SessionLapsRemain) = (DurationType.Laps, s.LapsLeft);
        (session.TireSetLimit, session.TireSetsUsed, session.TireSetsAvailable) = (s.Limit, s.SetsUsed, s.SetsAvailable);
        var me = new Car(0, 9, 0, 0, TrackSurface.OnTrack, 0.5, 5);
        if (s.PastLapOne)
        {
            me.Laps[0] = new Dictionary<int, Lap> { [1] = new Lap(0, 0, 1, 90, 0, 0), [2] = new Lap(0, 0, 2, 90, 0, 0) };
        }
        if (s.Crossed)
        {
            me.Events.Add(CarEvent.NewLap);
        }
        session.Cars[0] = me;
        return session;
    }

    /// <summary>Laps run in order, each green or not, on the set in use.</summary>
    private static TyreStintWatch Ran(string laps, int setsUsed = 1)
    {
        var watch = new TyreStintWatch();
        foreach (char lap in laps)
        {
            watch.Update(At(new State(SetsUsed: setsUsed)), lastLapGreen: lap == 'g');
        }
        return watch;
    }

    private static TyreStintFact Advice(TyreStintWatch watch, State? state = null) =>
        watch.Advice(At(state ?? new State())) ?? throw new InvalidOperationException("no advice");

    /// <summary>10 green laps on the set, 50 left, 2 sets left: 60 green laps over 3 sets, 20 a set.</summary>
    [Fact]
    public void TheGreenLapsLeftAreSharedEvenly()
    {
        TyreStintFact advice = Advice(Ran(new string('g', 10)));
        Assert.Equal((2, 10), (advice.SetsLeft, advice.GreenLapsOnSet));
        Assert.Equal(20, advice.IdealGreenLaps, 9);
    }

    /// <summary>"The race shrinks by the caution laps": 6 of 10 laps green, so 50 laps left is 30 green; (6 + 30) / 3 = 12.</summary>
    [Fact]
    public void CautionLapsShrinkTheRace()
    {
        TyreStintFact advice = Advice(Ran("ggcgcgcgcg"));
        Assert.Equal(6, advice.GreenLapsOnSet);
        Assert.Equal(12, advice.IdealGreenLaps, 9);
    }

    /// <summary>Under 3 laps the race is taken as all green; from 3 on, as it has run (1 of 3 green: 50 left is 16.7 green).</summary>
    [Fact]
    public void TheShareCountsFromThreeLaps()
    {
        Assert.Equal(50.0 / 3, Advice(Ran("cc")).IdealGreenLaps, 9);
        Assert.Equal((1 + (50.0 / 3)) / 3, Advice(Ran("ccg")).IdealGreenLaps, 9);
    }

    /// <summary>A new set starts its green laps at 0; the race's share keeps counting (4 of 5 green).</summary>
    [Fact]
    public void ANewSetStartsItsCountAgain()
    {
        TyreStintWatch watch = Ran("gggg");
        watch.Update(At(new State(SetsUsed: 2)), lastLapGreen: false);
        watch.Update(At(new State(SetsUsed: 2)), lastLapGreen: true);
        TyreStintFact advice = Advice(watch, new State(SetsUsed: 2, SetsAvailable: 1));
        Assert.Equal((1, 1), (advice.SetsLeft, advice.GreenLapsOnSet));
        Assert.Equal((1 + (50 * 5.0 / 6)) / 2, advice.IdealGreenLaps, 9);
    }

    /// <summary>A new session starts the race's share again (here all caution before it, all green after).</summary>
    [Fact]
    public void ANewSessionStartsTheShareAgain()
    {
        TyreStintWatch watch = Ran("cccc");
        Session next = At(new State());
        next.Events.Add(new SessionChanged(0, 1));
        watch.Update(next, lastLapGreen: true);
        watch.Update(At(new State()), lastLapGreen: true);
        watch.Update(At(new State()), lastLapGreen: true);
        Assert.Equal((3 + 50.0) / 3, Advice(watch).IdealGreenLaps, 9);
    }

    /// <summary>Only his line crossings after lap 1 in a race count.</summary>
    [Fact]
    public void OnlyRaceLapsPastTheFirstCount()
    {
        var watch = new TyreStintWatch();
        watch.Update(At(new State(Crossed: false)), lastLapGreen: true);
        watch.Update(At(new State(PastLapOne: false)), lastLapGreen: true);
        watch.Update(At(new State(), SessionType.Practice), lastLapGreen: true);
        Assert.Equal(0, Advice(watch).GreenLapsOnSet);
    }

    /// <summary>His plan caps the sets (12-09: "we were considering just using two"): 2 to use, 1 used, so 1 left of the 2 iRacing
    /// still has. More used than planned is none left, not fewer than none.</summary>
    [Fact]
    public void TheSetsHePlansCapTheSetsLeft()
    {
        TyreStintWatch watch = Ran("gggggg");
        watch.SetsToUse = 2;
        Assert.Equal(1, Advice(watch).SetsLeft);
        watch.SetsToUse = 1;
        Assert.Equal(0, Advice(watch, new State(SetsUsed: 3)).SetsLeft);
        watch.SetsToUse = 4;
        Assert.Equal(2, Advice(watch).SetsLeft); // iRacing's 2 left
    }

    [Fact]
    public void NoAdviceWithoutALimitOrLapsLeftOrARace()
    {
        TyreStintWatch watch = Ran("gggggg");
        Assert.Null(watch.Advice(At(new State(Limit: 0))));
        Assert.Null(watch.Advice(At(new State(LapsLeft: 0))));
        Assert.NotNull(watch.Advice(At(new State(LapsLeft: 1))));
        Assert.Null(watch.Advice(At(new State(), SessionType.Practice)));
        Session timedUnknown = At(new State());
        timedUnknown.DurationType = DurationType.Unknown;
        Assert.Null(watch.Advice(timedUnknown));
    }

    /// <summary>Take them once this set has done its share, if there's a set to take.</summary>
    [Theory]
    [InlineData(1, 20, 20, true)]
    [InlineData(1, 19, 20, false)]
    [InlineData(0, 30, 10, false)]
    public void TakeWhenTheSetHasDoneItsShare(int setsLeft, int onSet, double ideal, bool take) =>
        Assert.Equal(take, new TyreStintFact(setsLeft, onSet, ideal).Take);

    [Fact]
    public void NoSessionIsAnError()
    {
        Assert.Throws<ArgumentNullException>(() => new TyreStintWatch().Update(null!, lastLapGreen: true));
        Assert.Throws<ArgumentNullException>(() => new TyreStintWatch().Advice(null!));
    }
}
