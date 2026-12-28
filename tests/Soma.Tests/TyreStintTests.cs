namespace Soma.Tests;

/// <summary>Tyres or not under a caution (<see cref="TyreStintWatch"/>, his 12-09 after Pocono): the green laps still to come
/// shared evenly across the sets left; since 12-28, the caution's own laps off them, no guess at later cautions. 12-28, from the mutation run: <c>Advice</c> was run by no fast test, only the golden
/// transcripts (12-09 Pocono: "keep the tyres, 5 of 26 green laps"). Each rule of the count and the share, by hand. Stryker on
/// the file after: 44 of 45; left, the counter's starting value, which only decides whether a 0 is reset to 0.</summary>
public class TyreStintTests
{
    /// <summary>A frame: laps left, sets used (the start's included) and still available, the series' limit, and whether he crossed
    /// the line past his first lap.</summary>
    private sealed record State(int LapsLeft = 50, int SetsUsed = 1, int SetsAvailable = 2, int Limit = 3, bool Crossed = true,
        bool PastLapOne = true);

    private static Session At(State s, SessionType type = SessionType.Race, bool caution = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        session.UnderCaution = caution;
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

    private static TyreStintFact Advice(TyreStintWatch watch, State? state = null, bool caution = false) =>
        watch.Advice(At(state ?? new State(), caution: caution)) ?? throw new InvalidOperationException("no advice");

    /// <summary>10 green laps on the set, 50 left, 2 sets left: 60 green laps over 3 sets, 20 a set.</summary>
    [Fact]
    public void TheGreenLapsLeftAreSharedEvenly()
    {
        TyreStintFact advice = Advice(Ran(new string('g', 10)));
        Assert.Equal((2, 10), (advice.SetsLeft, advice.GreenLapsOnSet));
        Assert.Equal(20, advice.IdealGreenLaps, 9);
    }


    /// <summary>A new set starts its green laps at 0.</summary>
    [Fact]
    public void ANewSetStartsItsCountAgain()
    {
        TyreStintWatch watch = Ran("gggg");
        watch.Update(At(new State(SetsUsed: 2)), lastLapGreen: false);
        watch.Update(At(new State(SetsUsed: 2)), lastLapGreen: true);
        TyreStintFact advice = Advice(watch, new State(SetsUsed: 2, SetsAvailable: 1));
        Assert.Equal((1, 1), (advice.SetsLeft, advice.GreenLapsOnSet));
        Assert.Equal((1 + 50.0) / 2, advice.IdealGreenLaps, 9);
    }

    /// <summary>Caution laps before now don't shrink the laps left (his, 12-28: "we're not going to assume a probability of
    /// cautions later in the race"): 6 green of 10, 50 left under green, (6 + 50) / 3.</summary>
    [Fact]
    public void PastCautionsDontShrinkTheRace()
    {
        TyreStintFact advice = Advice(Ran("ggcgcgcgcg"));
        Assert.Equal(6, advice.GreenLapsOnSet);
        Assert.Equal((6 + 50.0) / 3, advice.IdealGreenLaps, 9);
    }

    /// <summary>A caution out: the laps it still runs come off (his, 12-28: "deducting the current caution's laps from the
    /// remaining green flag laps"). The race's first goes by the setting, 3 crossings: at the caution, its lap and 3 more come
    /// off; at his first line under it, 3; at the second, 2.</summary>
    [Fact]
    public void TheCautionsLapsComeOff()
    {
        TyreStintWatch watch = Ran(new string('g', 10));
        watch.Update(At(new State(Crossed: false), caution: true), lastLapGreen: true);
        Assert.Equal(4, watch.CautionLapsLeft);
        Assert.Equal((10 + 46.0) / 3, Advice(watch, new State(), caution: true).IdealGreenLaps, 9);
        watch.Update(At(new State(), caution: true), lastLapGreen: false);
        Assert.Equal(3, watch.CautionLapsLeft);
        watch.Update(At(new State(), caution: true), lastLapGreen: false);
        Assert.Equal(2, watch.CautionLapsLeft);
        watch.CautionLaps = 5;
        Assert.Equal(4, watch.CautionLapsLeft);
    }

    /// <summary>The race's last caution says how long the next runs (12-09 Pocono: every one the same): one of 2 crossings, so the
    /// next takes its lap and 2 more; under green, none.</summary>
    [Fact]
    public void TheLastCautionSaysHowLongTheNextRuns()
    {
        TyreStintWatch watch = Ran("gggg");
        watch.Update(At(new State(Crossed: false), caution: true), lastLapGreen: true);
        watch.Update(At(new State(), caution: true), lastLapGreen: false);
        watch.Update(At(new State(), caution: true), lastLapGreen: false);
        watch.Update(At(new State()), lastLapGreen: false); // green
        Assert.Equal(0, watch.CautionLapsLeft);
        watch.Update(At(new State(Crossed: false), caution: true), lastLapGreen: true);
        Assert.Equal(3, watch.CautionLapsLeft);
    }

    /// <summary>A caution on lap 1 (common on an oval): his first crossing under it counts, though lap 1 isn't a green lap.</summary>
    [Fact]
    public void ALapOneCautionsCrossingCounts()
    {
        var watch = new TyreStintWatch();
        watch.Update(At(new State(Crossed: false, PastLapOne: false), caution: true), lastLapGreen: false);
        watch.Update(At(new State(PastLapOne: false), caution: true), lastLapGreen: false);
        Assert.Equal(3, watch.CautionLapsLeft);
        Assert.Equal(0, Advice(watch, caution: true).GreenLapsOnSet);
    }

    /// <summary>A new session forgets the last caution's length; outside a race nothing is counted.</summary>
    [Fact]
    public void ANewSessionForgetsTheLastCaution()
    {
        TyreStintWatch watch = Ran("gggg");
        watch.Update(At(new State(Crossed: false), caution: true), lastLapGreen: true);
        watch.Update(At(new State(), caution: true), lastLapGreen: false);
        watch.Update(At(new State()), lastLapGreen: false); // a 1-crossing caution
        Session next = At(new State(Crossed: false), caution: true);
        next.Events.Add(new SessionChanged(0, 1));
        watch.Update(next, lastLapGreen: true);
        Assert.Equal(4, watch.CautionLapsLeft); // the setting's 3, not the 1
        watch.Update(At(new State(), SessionType.Practice, caution: true), lastLapGreen: false);
        Assert.Equal(0, watch.CautionLapsLeft);
    }

    /// <summary>pocono_caution: 12-09 at Pocono, 600-975 s. The caution at 613.7 s on his lap 7, his crossings under it at 632.9,
    /// 735.6 and 852.1 s (3: the setting's default), green 964.6 s.</summary>
    [Fact]
    public void ThePoconoCautionsLaps()
    {
        var watch = new TyreStintWatch();
        var left = new List<string>();
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        int last = -1;
        foreach (Frame frame in Recordings.Loader("pocono_caution").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
            watch.Update(session, lastLapGreen: false);
            if (watch.CautionLapsLeft != last)
            {
                (last, _) = (watch.CautionLapsLeft, 0);
                left.Add($"{frame.SessionTime:F0} {last}");
            }
        }
        Assert.Equal(["600 0", "614 4", "633 3", "736 2", "852 1", "965 0"], left);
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
