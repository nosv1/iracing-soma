namespace Soma.Tests;

/// <summary>The call queue on its own (01-02, mutation testing's holes: run alone it caught 58 %, its rules reached only through
/// the pit and went-off tests). His car alone at <c>lapDist</c>; no other car, so never racing anyone.</summary>
public class WindowQueueTests
{
    /// <summary>A straight from 0.5 to 0.7 of the lap: 20 s of a 100 s lap.</summary>
    private static readonly StraightWindow[] Straight = [new(0.5, 0.7)];

    /// <summary>"Gridding has started": 3 words, 1.08 s at <see cref="WindowQueue.SecondsPerWord"/>.</summary>
    private static readonly EventFact Short = new GridUpFact();

    private static Session At(double t, double lapDist, double? lastLapS = null, bool newSession = false, bool newLap = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionTime = t;
        var me = new Car(0, 1, 0, t, TrackSurface.OnTrack, lapDist, 3);
        if (lastLapS is { } lap)
        {
            me.Laps[0] = new Dictionary<int, Lap> { [2] = new Lap(0, 0, 2, lap, 0, 0) };
        }
        if (newLap)
        {
            me.Events.Add(CarEvent.NewLap);
        }
        session.Cars[0] = me;
        if (newSession)
        {
            session.Events.Add(new SessionChanged(0, 1));
        }
        return session;
    }

    /// <summary>One call at a time: the next waits until the last is done (1.08 s), then goes.</summary>
    [Fact]
    public void OneLineAtATime()
    {
        var queue = new WindowQueue();
        queue.Hold(Short, 0);
        queue.Hold(new GriddingClosedFact(), 0);
        Assert.Equal(Short, queue.Due(At(0, 0.1), [], alongside: false));
        Assert.Null(queue.Due(At(1.0, 0.1), [], alongside: false));
        Assert.IsType<GriddingClosedFact>(queue.Due(At(1.1, 0.1), [], alongside: false));
    }

    /// <summary>Rule 3: four held at most; a fifth pushes out the oldest.</summary>
    [Fact]
    public void FourHeldAtMost()
    {
        var queue = new WindowQueue();
        EventFact[] facts = [Short, new GriddingClosedFact(), new PitClearFact(), new BestLapFact(90, null, Mine: true, SessionBest: false),
            new TimeLeftFact(300, SessionType.Practice, Gridding: false)];
        foreach (EventFact fact in facts)
        {
            queue.Hold(fact, 0);
        }
        Assert.Equal(facts[1..], queue.Waiting);
        Assert.Equal(WindowQueue.MaxHeld, queue.Count);
    }

    /// <summary>A new session starts it empty.</summary>
    [Fact]
    public void ANewSessionStartsItEmpty()
    {
        var queue = new WindowQueue();
        queue.Hold(Short, 0);
        Assert.Null(queue.Due(At(1, 0.1, newSession: true), [], alongside: false));
        Assert.Equal(0, queue.Count);
        Assert.Null(queue.Due(At(2, 0.1), [], alongside: false));
    }

    /// <summary>Every call gets one chance (12-10): a line held outside the straight is kept past the 20 s it may wait (of a 100 s
    /// lap) until a window opens; then, too old, it goes unsaid, and a line held since, young, is said (15 s of the straight left).</summary>
    [Fact]
    public void EveryCallGetsOneChance()
    {
        var queue = new WindowQueue();
        queue.Hold(Short, 0);
        Assert.Null(queue.Due(At(0, 0.1, lastLapS: 100), Straight, alongside: false));
        Assert.Null(queue.Due(At(30, 0.4, lastLapS: 100), Straight, alongside: false));
        Assert.Equal(1, queue.Count);
        queue.Hold(new GriddingClosedFact(), 28);
        Assert.IsType<GriddingClosedFact>(queue.Due(At(31, 0.55, lastLapS: 100), Straight, alongside: false));
        Assert.Equal(0, queue.Count);
    }

    /// <summary>It may wait 20 % of his lap once it's had its chance: 20 s of a 100 s lap. A car alongside keeps it from being said.</summary>
    [Theory]
    [InlineData(19, 1)]
    [InlineData(21, 0)]
    public void ItWaitsAShareOfHisLap(double t, int held)
    {
        var queue = new WindowQueue();
        queue.Hold(Short, 0);
        _ = queue.Due(At(t, 0.1, lastLapS: 100), [], alongside: true);
        Assert.Equal(held, queue.Count);
    }

    /// <summary>A best lap too old to say in a window is said at his next line instead (12-12, his), and counted while it waits.</summary>
    [Fact]
    public void ABestLapTooOldWaitsForTheLine()
    {
        var queue = new WindowQueue();
        var best = new BestLapFact(90, null, Mine: true, SessionBest: false);
        queue.Hold(best, 0);
        Assert.Null(queue.Due(At(40, 0.1), [], alongside: true));
        Assert.Equal(1, queue.Count);
        Assert.Equal([best], queue.Waiting);
        Assert.Equal(best, queue.Due(At(41, 0.0, newLap: true), [], alongside: true));
        Assert.Equal(0, queue.Count);
    }

    /// <summary>A call longer than every window here (short ovals, 12-10): said at the start of the longest, not the shorter. A 30 s
    /// lap with windows of 0.6 s (0.10 to 0.12) and 1.5 s (0.50 to 0.55); "5 minutes left in practice" is 1.8 s.</summary>
    [Theory]
    [InlineData(0.105, false)]
    [InlineData(0.505, true)]
    public void ALongCallGoesInTheLongestWindow(double lapDist, bool said)
    {
        var queue = new WindowQueue();
        queue.Hold(new TimeLeftFact(300, SessionType.Practice, Gridding: false), 0);
        StraightWindow[] oval = [new(0.10, 0.12), new(0.50, 0.55)];
        Assert.Equal(said, queue.Due(At(1, lapDist, lastLapS: 30), oval, alongside: false) is not null);
    }

    /// <summary>A pit call waiting for its moment goes stale <see cref="CarPitsFact.StaleAfterS"/> after the car was to be out (40 s):
    /// he can see by then. Kept to 44.9, gone at 45.1; a car alongside keeps it from being said.</summary>
    [Theory]
    [InlineData(44.9, 1)]
    [InlineData(45.1, 0)]
    public void APitCallGoesStaleAfterTheCarIsOut(double t, int held)
    {
        var queue = new WindowQueue();
        queue.Hold(new CarPitsFact(CarPitsMoment.Leaving, 1, 8, 2, StopKind.Unknown, new CarExit(40, 6, 0)), 30);
        _ = queue.Due(At(t, 0.1), [], alongside: true);
        Assert.Equal(held, queue.Count);
    }

    /// <summary>A car that went in is held through the pit-road flag's <see cref="CarPitsWatch.FlickerS"/> flicker, then only while it's
    /// on pit road (car 1 isn't in the session here): kept 2 s after, gone 4 s after.</summary>
    [Theory]
    [InlineData(12, 1)]
    [InlineData(14, 0)]
    public void AWentInCallOutlivesTheFlagsFlicker(double t, int held)
    {
        var queue = new WindowQueue();
        queue.Hold(new CarPitsFact(CarPitsMoment.Entered, 1, 8, 2, StopKind.Unknown, new CarExit(60, 6, 0)), 10);
        _ = queue.Due(At(t, 0.1), [], alongside: true);
        Assert.Equal(held, queue.Count);
    }
}
