using Soma.App;

namespace Soma.Tests;

/// <summary>A call the spotter cut off is said again with its gap measured again (his, 12-13: at Southern National
/// "Blue flag car ahead, 3 seconds" was cut by "Clear" after 0.3 s and repeated as it was, 3.5 s late).</summary>
public class CutOffTests
{
    /// <summary>Him (car 0) on a 90 s lap at half a lap; one other car <paramref name="ahead"/> of him on the road (laps;
    /// negative = behind), on <paramref name="laps"/>: 0.01 lap = 0.9 s.</summary>
    private static Session With(double ahead, int laps = 5)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.State = SessionState.Racing;
        var me = new Car(0, 9, 0, 0, TrackSurface.OnTrack, 0.5, 5);
        me.Laps[0] = new Dictionary<int, Lap> { [5] = new Lap(0, 0, 5, 90.0, 0, 0) };
        session.Cars[0] = me;
        session.Cars[1] = new Car(1, 1, 0, 0, TrackSurface.OnTrack, 0.5 + ahead, laps);
        return session;
    }

    [Theory]
    [InlineData(-0.02, "P1 lapping you, 2 seconds back")] // 1.8 s: closer than the 3 said
    [InlineData(-0.01, "P1 lapping you, 1 second back")]
    public void ALappingCountdownGetsTheGapNow(double ahead, string said) =>
        Assert.Equal(said, Handler.Again(new BlueFact(1, 3, First: true, CarIdx: 1), With(ahead))?.ToSpeech());

    [Theory]
    [InlineData(0.001)] // just past him
    [InlineData(-0.004)] // 0.36 s: too late to help
    public void ALappingCountdownIsDroppedOnceTheCarIsThere(double ahead) =>
        Assert.Null(Handler.Again(new BlueFact(1, 3, First: true, CarIdx: 1), With(ahead)));

    [Fact]
    public void ABlueFlagAheadGetsTheGapNow() =>
        Assert.Equal("Blue flag ahead of P1, 2 seconds",
            Handler.Again(new LappedAheadFact(1, 3, [1], CarIdx: 1), With(0.02, laps: 4))?.ToSpeech());

    [Fact]
    public void AHotLapGetsTheGapNow() =>
        Assert.Equal("Hot lap behind, 4 seconds", Handler.Again(new HotLapFact(5, First: true, CarIdx: 1), With(-0.045))?.ToSpeech());

    /// <summary>His, 12-25 Langley: "Catching P6 Seams next lap" cut off at 207 s, then he passed Seams (car 2), and at 218 s it was said
    /// again as "You're P6 / Catching P7 Seams next lap". Said while Seams is ahead; nothing once he's behind.</summary>
    [Fact]
    public void ACarHeHasPassedIsntCaughtAgain()
    {
        var caught = new CaughtFact(6, 0.3, new GapFact(6, 0.4, CarIdx: 2), new CatchProjection(1, 0));
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        var said = new List<(bool Ahead, string? Said)>();
        foreach (Frame frame in Recordings.Loader("langley_passed_seams").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
            if (session is { PlayerCar: { } me } && session.Cars.TryGetValue(2, out Car? seams))
            {
                said.Add((seams.Position < me.Position, Handler.Again(caught, session)?.ToSpeech()));
            }
        }
        Assert.Contains(said, s => s.Ahead);
        Assert.All(said.Where(s => s.Ahead), s => Assert.NotNull(s.Said));
        Assert.Contains(said, s => !s.Ahead);
        Assert.All(said.Where(s => !s.Ahead), s => Assert.Null(s.Said));
    }

    /// <summary>The same for every call about a car ahead or behind (car 1; him P3): nothing once it's on his other side.</summary>
    [Theory]
    [InlineData(4, false)]
    [InlineData(2, true)]
    public void ACallAboutACarStopsWhenItChangesSides(int position, bool ahead)
    {
        Session session = With(ahead ? 0.02 : -0.02);
        session.Cars[0].Position = 3;
        session.Cars[1].Position = position;
        EventFact[] aheadOfHim = [new SlowestAheadFact(2, 0.1) { CarAbout = 1 }, new WentOffFact(2, 1, 3, 1, Damage: false), new PassFact(2, 2, null, null) { CarAbout = 1 }];
        EventFact[] behindHim = [new BehindFact(4, 0.3, 1.8, CarIdx: 1), new PullingAwayFact(4, 1)];
        Assert.All(aheadOfHim, f => Assert.Equal(ahead, Handler.Again(f, session) is not null));
        Assert.All(behindHim, f => Assert.Equal(!ahead, Handler.Again(f, session) is not null));
    }

    [Fact]
    public void ACallWithNoGapIsSaidAsItWas() =>
        Assert.Equal("Checkered flag", Handler.Again(new FlagsChangedFact(SessionFlags.Checkered), With(0.1))?.ToSpeech());

    /// <summary>blue_behind_p1 (12-13 Southern National, him P2): "Blue flag ahead of P1, 3 seconds" at 651.2 s, cut off;
    /// on the next frame it's said again from where the cars are then, once: a repeat cut off again isn't said a third
    /// time.</summary>
    [Fact]
    public void TheCutOffBlueFlagAtSouthernNational()
    {
        var said = new List<(double Time, EventFact Fact)>();
        Pipeline? pipeline = null;
        pipeline = new Pipeline(new Player(new PlayerConstants([])), null, (_, _) => { }, (fact, t) => said.Add((t, fact))) { NameDrivers = false };
        EventFact? cut = null;
        foreach (Frame frame in Recordings.Loader("blue_behind_p1").Frames())
        {
            pipeline.Handle(frame);
            if (cut is null && said.LastOrDefault().Fact is LappedAheadFact first)
            {
                cut = first;
                pipeline.SayAgain(first); // the spotter's "Clear" cut it off
            }
        }
        (double Time, EventFact Fact)[] blue = [.. said.Where(s => s.Fact is LappedAheadFact)];
        Assert.Equal(2, blue.Length);
        Assert.Equal("Blue flag ahead of P1, 3 seconds", blue[0].Fact.ToSpeech());
        Assert.InRange(blue[1].Time - blue[0].Time, 0.05, 0.15); // the next frame
        Assert.StartsWith("Blue flag ahead of P1, ", blue[1].Fact.ToSpeech(), StringComparison.Ordinal);
        Assert.True(pipeline.IsRepeat(blue[1].Fact));
        Assert.False(pipeline.IsRepeat(blue[0].Fact));
    }
}
