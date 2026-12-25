namespace Soma.Tests;

/// <summary>His black flag: what's said, and his pit service under it (his, 12-24).</summary>
public class PenaltyTests
{
    private const PitService Ticked = PitService.Tyres | PitService.Fuel | PitService.Tearoff;

    private static List<(double T, string Line)> Said(string fixture)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<(double, string)>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult result = Handler.OnFrame(session, frame, player);
            session = result.Session;
            said.AddRange(result.EventFacts.Where(f => f is PenaltyFact or PitServiceFact or FlagsChangedFact { NewFlag: SessionFlags.Black })
                .Select(f => (frame.SessionTime, f.ToSpeech())));
        }
        return said;
    }

    /// <summary>Road America, 12-24: an unsafe pit exit, called 14 s after he was off pit road. Live it said "Black flag".</summary>
    [Fact]
    public void OutSoonAfterThePitsItSaysSo()
    {
        (double t, string line) = Assert.Single(Said("black_flag_from_pits"));
        Assert.Equal("Black flag, from the pits. 3 laps to serve it", line);
        Assert.InRange(t, 1574, 1575);
    }

    /// <summary>The same race, a drive-through. Live it said "Stopping for 4 tyres and tearoff".</summary>
    [Fact]
    public void ADriveThroughIsSaidGoingInAndCleared() =>
        Assert.Equal(["Serving the black flag. Drive through, or stop in the box if it's a stop and go. Clear your pit service", "Black flag cleared"],
            Said("black_flag_served").Select(s => s.Line));

    /// <summary>12-11: tyres on in 8 s, then held 85 s more.</summary>
    [Fact]
    public void HeldInTheBoxIsHoldThenGo()
    {
        List<(double T, string Line)> said = Said("black_flag_held");
        Assert.Equal(["Hold", "Go", "Black flag cleared"], said.Select(s => s.Line).TakeLast(3));
        Assert.InRange(said[^3].T, 594, 597);
        Assert.InRange(said[^2].T, 677, 679);
    }

    /// <summary>A race frame of his: laps done, on pit road, the flag, what's ticked.</summary>
    private static Session At(double t, bool black, int lap = 5, bool line = false, bool pits = false, PitService ticked = Ticked, int incidents = 0)
    {
        Session session = SessionFlagTests.SessionWith(black ? SessionFlags.Green | SessionFlags.Black : SessionFlags.Green, type: SessionType.Race);
        (session.SessionTime, session.State, session.PlayerInCar, session.PlayerOnPitRoad) = (t, SessionState.Racing, true, pits);
        (session.PitService, session.PitFuelL, session.PlayerIncidents) = (ticked, 36, incidents);
        session.IncidentLimits = new IncidentLimits(Dq: 25, FirstPenalty: 17, PenaltyEvery: 17);
        var me = new Car(0, 7, 0, t, TrackSurface.OnTrack, 0.3, lap) { EventLapsCompleted = lap };
        if (line)
        {
            me.Events.Add(CarEvent.NewLap);
        }
        session.Cars[0] = me;
        return session;
    }

    private static List<string> Lines(PenaltyWatch watch, params Session[] frames) =>
        [.. frames.Select(s => watch.Update(s, cameIn: false)).OfType<PenaltyFact>().Select(f => f.ToSpeech())];

    [Fact]
    public void TheLapsLeftCountDownAtTheLine() =>
        Assert.Equal(["Black flag. 3 laps to serve it", "Black flag, 2 laps left to serve it", "Black flag, last lap to serve it", "Black flag not served, box now"],
            Lines(new PenaltyWatch(), At(0, false), At(1, true), At(100, true, 6, line: true), At(200, true, 7, line: true), At(300, true, 8, line: true), At(400, true, 9, line: true)));

    [Fact]
    public void AtTheIncidentLineItsADriveThrough() =>
        Assert.Equal(["Black flag, drive-through. 3 laps to serve it"],
            Lines(new PenaltyWatch(), At(0, false, incidents: 16), At(1, true, incidents: 18)));

    [Fact]
    public void ComingBackOutWithItIsSaid()
    {
        var watch = new PenaltyWatch();
        Lines(watch, At(0, false), At(1, true));
        Assert.Equal("Serving the black flag. Drive through, or stop in the box if it's a stop and go",
            watch.Update(At(50, true, pits: true, ticked: PitService.None), cameIn: true)?.ToSpeech());
        Assert.Equal(["Black flag still on"], Lines(watch, At(80, true), At(82, true), At(83, true), At(90, true)));
    }

    [Fact]
    public void AFlagThatWasOutBeforeSomaIsNotSaidToBeNew() => Assert.Empty(Lines(new PenaltyWatch(), At(0, true), At(1, true)));

    /// <summary>Off at the flag, back as it was 2 s after it's cleared on track.</summary>
    [Fact]
    public void HisServiceComesOffAndGoesBackOn()
    {
        var watch = new PenaltyServiceWatch();
        Assert.Null(watch.Update(At(0, false), black: false));
        Assert.Equal(PitTicks.Clear, watch.Update(At(1, true), black: true));
        Assert.Null(watch.Update(At(1.1, true, ticked: PitService.None), black: true));
        Assert.Null(watch.Update(At(4, true, ticked: PitService.None), black: true));
        Assert.True(watch.Holding);
        Assert.Null(watch.Update(At(90, false, ticked: PitService.None), black: false));
        Assert.Equal(new PitTicks(Ticked, 36), watch.Update(At(92, false, ticked: PitService.None), black: false));
        Assert.Null(watch.Update(At(95, false), black: false));
        Assert.False(watch.Holding);
    }

    /// <summary>iRacing ticks its own as he leaves the pits (12-11), so they come off again; what he ticks later is his.</summary>
    [Fact]
    public void LeavingThePitsWithItStillOnTheyComeOffAgain()
    {
        var watch = new PenaltyServiceWatch();
        watch.Update(At(0, true, pits: true), black: true);
        Assert.Null(watch.Update(At(1, true), black: true));
        Assert.Equal(PitTicks.Clear, watch.Update(At(3.1, true), black: true));
        Assert.Null(watch.Update(At(5.2, true, ticked: PitService.None), black: true));
        Assert.Null(watch.Update(At(20, true, ticked: PitService.Fuel), black: true));
    }

    [Fact]
    public void AskedThreeTimesAtMost()
    {
        var watch = new PenaltyServiceWatch();
        Assert.Equal(3, Enumerable.Range(0, 40).Count(t => watch.Update(At(t, true), black: true) is not null));
    }

    /// <summary>The fuel window or a box call sets a service meanwhile: that one goes back on, with the tearoff he had.</summary>
    [Fact]
    public void AServiceSetMeanwhileIsTheOnePutBack()
    {
        var watch = new PenaltyServiceWatch();
        watch.Update(At(0, true), black: true);
        watch.Keep(new PitPlan(Tyres: false, Litres: 41));
        watch.Update(At(50, false, ticked: PitService.None), black: false);
        Assert.Equal(new PitTicks(PitService.Fuel | PitService.Tearoff, 41), watch.Update(At(53, false, ticked: PitService.None), black: false));
    }
}
