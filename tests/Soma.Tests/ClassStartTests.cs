namespace Soma.Tests;

/// <summary>
/// BWRL's split start (his design, 12-13): iRacing's green is for the whole field; a slower class goes when its own
/// leader goes. Made-up field: GTP (class 1, 100 s laps) and GT3 (class 2, 110 s laps); him car 0, a GT3; the GT3
/// leader car 1. A 3.6 km track with a 100 kph pace speed, so 0.01 lap a second is 129.6 kph (30 over pace).
/// </summary>
public class ClassStartTests
{
    private const double TrackM = 3600, PaceKph = 100;

    private static SessionInfo Info(double paceKph = PaceKph, double gtpLap = 100) => new(
        new WeekendInfo(0, 0, PaceSpeedKph: paceKph),
        [],
        [
            new DriverEntry(0, "Chris", UserId: 1, CarClassId: 2, CarClassEstLapS: 110),
            new DriverEntry(1, "GT3 leader", UserId: 2, CarClassId: 2, CarClassEstLapS: 110),
            new DriverEntry(10, "GTP", UserId: 3, CarClassId: 1, CarClassEstLapS: gtpLap),
        ],
        DriverCarIdx: 0);

    /// <summary>A run of frames 0.1 s apart; the GT3 leader moves <paramref name="lapsPerS"/> each second after
    /// <paramref name="state"/> applies. Returns, per frame, whether his class had started and whether Green was new.</summary>
    private sealed class Run(SessionInfo info)
    {
        private Session? _session;
        private double _time;
        private double _leaderDist = 0.90;
        private int _leaderLaps = -1;
        public ClassStartWatch Watch { get; } = new();

        public (bool Started, bool Green) Step(SessionState state, double lapsPerS, bool caution = false)
        {
            _time += 0.1;
            _leaderDist += lapsPerS * 0.1;
            if (_leaderDist >= 1)
            {
                (_leaderDist, _leaderLaps) = (_leaderDist - 1, _leaderLaps + 1);
            }
            Session now = SessionFlagTests.SessionWith(SessionFlags.None);
            now.SessionTime = _time;
            now.State = state;
            now.Info = info;
            now.TrackLengthM = TrackM;
            now.UnderCaution = caution;
            now.Cars[1] = new Car(1, 1, 0, _time, TrackSurface.OnTrack, _leaderDist, _leaderLaps) { ClassId = 2 };
            now.Cars[0] = new Car(0, 2, 0, _time, TrackSurface.OnTrack, _leaderDist - 0.01, _leaderLaps) { ClassId = 2 };
            if (_session is null)
            {
                _session = now;
            }
            else
            {
                _session.HandleFrame(now);
            }
            return (Watch.Update(_session), Watch.NewGreen);
        }

        public List<(bool Started, bool Green)> Steps(int count, SessionState state, double lapsPerS, bool caution = false) =>
            [.. Enumerable.Range(0, count).Select(_ => Step(state, lapsPerS, caution))];
    }

    /// <summary>Pacing at 0.0077 lap/s is 99.8 kph, under the 115 the margin needs.</summary>
    private const double Pacing = 0.0077, Going = 0.01;

    [Fact]
    public void ASlowerClassWaitsForItsLeaderAfterIracingsGreen()
    {
        var run = new Run(Info());
        Assert.All(run.Steps(5, SessionState.ParadeLaps, Going), s => Assert.False(s.Started)); // before the green: not yet
        Assert.All(run.Steps(10, SessionState.Racing, Pacing), s => Assert.False(s.Started)); // green, the GT3s still pacing
        List<(bool Started, bool Green)> going = run.Steps(8, SessionState.Racing, Going);
        Assert.Equal(1, going.Count(s => s.Green)); // "Green" once
        int first = going.FindIndex(s => s.Started);
        Assert.True(first >= 4, $"started at step {first}: before the 0.5 s hold"); // speed from the 2nd frame; held 0.5 s
        Assert.True(going.Skip(first).All(s => s.Started));
    }

    [Fact]
    public void ABurstShorterThanTheHoldIsNotTheStart()
    {
        var run = new Run(Info());
        run.Steps(3, SessionState.Racing, Pacing);
        run.Steps(3, SessionState.Racing, Going); // 0.2 s over pace
        Assert.All(run.Steps(10, SessionState.Racing, Pacing), s => Assert.False(s.Started));
    }

    /// <summary>BWRL: "if they haven't by the S/F line, the race is started anyway".</summary>
    [Fact]
    public void ItsLeaderCrossingTheLineIsTheStart()
    {
        var run = new Run(Info());
        run.Steps(2, SessionState.Racing, Pacing);
        List<(bool Started, bool Green)> toLine = run.Steps(200, SessionState.Racing, Pacing); // 0.9 + 0.0077 x 20 s: over the line
        Assert.Equal(1, toLine.Count(s => s.Green));
    }

    /// <summary>A caution: back to waiting; the restart is his class leader's again.</summary>
    [Fact]
    public void EveryRestartWaitsForItsLeaderAgain()
    {
        var run = new Run(Info());
        run.Steps(2, SessionState.Racing, Pacing);
        Assert.True(run.Steps(10, SessionState.Racing, Going)[^1].Started);
        Assert.All(run.Steps(5, SessionState.Racing, Pacing, caution: true), s => Assert.False(s.Started));
        Assert.All(run.Steps(5, SessionState.Racing, Pacing), s => Assert.False(s.Started)); // restart green, still pacing
        Assert.Equal(1, run.Steps(10, SessionState.Racing, Going).Count(s => s.Green));
    }

    /// <summary>The fastest class goes on iRacing's green, as before: no extra "Green".</summary>
    [Fact]
    public void TheFastestClassGoesOnIracingsGreen()
    {
        var run = new Run(Info(gtpLap: 120)); // the "GTP" is slower here: his class is the fastest
        Assert.All(run.Steps(5, SessionState.Racing, Pacing), s => Assert.Equal((true, false), s));
    }

    /// <summary>No pace speed in the session info: nothing to go by, so iRacing's green.</summary>
    [Fact]
    public void NoPaceSpeedMeansIracingsGreen()
    {
        var run = new Run(Info(paceKph: 0));
        Assert.All(run.Steps(5, SessionState.Racing, Pacing), s => Assert.Equal((true, false), s));
    }

    /// <summary>iRacing's green flag isn't said while his class hasn't gone; its own "Green" comes later.</summary>
    [Fact]
    public void IracingsGreenIsNotSaidBeforeHisClassGoes()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.ClassStarted = false;
        session.HandleFrame(SessionFlagTests.SessionWith(SessionFlags.Green));
        Assert.DoesNotContain(Handler.HandleSessionEvents(session), f => f.ToSpeech() == "Green");
    }

    [Fact]
    public void IracingsGreenIsSaidWhenItIsHis()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.HandleFrame(SessionFlagTests.SessionWith(SessionFlags.Green));
        Assert.Contains(Handler.HandleSessionEvents(session), f => f.ToSpeech() == "Green");
    }
}
