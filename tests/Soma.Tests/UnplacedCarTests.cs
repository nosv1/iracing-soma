using System.Text.RegularExpressions;

namespace Soma.Tests;

/// <summary>Cars iRacing gives no place: practice and qualifying, until their first timed lap (12-24, from the Glen practice of
/// 12-20). He meets them on the road like any other, and nothing ranks them, counts them by place or says "P0".</summary>
public partial class UnplacedCarTests
{
    private const int Gt3 = 1, Gtp = 2;
    private const double LengthM = 5000;

    /// <summary>One car in a frame; <paramref name="Dist"/> in laps, 100 s a lap on iRacing's clock.</summary>
    private sealed record On(int Idx, double Dist, int Position = 0, int LapsDone = 0, bool PitRoad = false, int ClassId = Gt3,
        TrackSurface Surface = TrackSurface.OnTrack);

    private static Frame At(double time, string type, params On[] cars)
    {
        T[] Each<T>(T none, Func<On, T> of) => [.. Enumerable.Range(0, 12).Select(i => Array.Find(cars, c => c.Idx == i) is { } car ? of(car) : none)];
        DriverEntry Driver(int idx) => new(idx, $"Driver {(char)('A' + idx)}", UserId: idx + 1, CarClassId: Array.Find(cars, c => c.Idx == idx)?.ClassId ?? Gt3,
            CarClassName: Array.Find(cars, c => c.Idx == idx)?.ClassId == Gtp ? "GTP" : "GT3 Class", CarClassEstLapS: Array.Find(cars, c => c.Idx == idx)?.ClassId == Gtp ? 90 : 100);
        return new Frame
        {
            SessionTick = (int)(time * 60) + 1,
            SessionTime = time,
            SessionNum = type == "Race" ? 2 : 0,
            SessionUniqueId = 1,
            SessionFlags = 0,
            PlayerCarIdx = 0,
            SessionTimeTotal = 3600,
            SessionTimeRemain = 3600 - time,
            SessionLapsRemainEx = 32767,
            CarIdxPosition = Each(0, c => c.Position),
            CarIdxLapCompleted = Each(-1, c => c.LapsDone),
            CarIdxLapDistPct = Each(-1.0, c => c.Dist),
            CarIdxTrackSurface = Each((int)TrackSurface.NotInWorld, c => (int)c.Surface),
            CarIdxOnPitRoad = Each(false, c => c.PitRoad),
            CarIdxEstTime = Each(0.0, c => c.Dist * 100),
            CarLeftRight = 0,
            IsOnTrack = true,
            SessionState = SessionState.Racing,
            Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: LengthM),
                [new SessionEntry(type == "Race" ? 2 : 0, type, "unlimited")], [.. Enumerable.Range(0, 12).Select(Driver)], 0, EstLapTimeS: 100),
        };
    }

    private static Session Replay(params Frame[] frames)
    {
        Session? session = null;
        foreach (Frame frame in frames)
        {
            session = Handler.OnFrame(session, frame, null).Session;
        }
        return session!;
    }

    private static readonly On Me = new(0, 0.5, Position: 3, LapsDone: 4);

    [Theory]
    [InlineData("Practice")]
    [InlineData("Open Qualify")]
    public void IsOnTheRoadAndNowhereElse(string type)
    {
        Session session = Replay(At(10, type, Me, new On(1, 0.4), new On(2, 0.6, Position: 1)));

        Assert.Equal([0, 1, 2], session.OnRoad.Select(c => c.Idx).Order());
        Assert.Equal([0, 2], session.Cars.Keys.Order());
        Assert.Equal(new Dictionary<int, int> { [1] = 2, [3] = 0 }, session.Positions);
    }

    /// <summary>In lone qualifying the others aren't on his track; in a race every car has a place, on track.</summary>
    [Fact]
    public void LoneQualifyingAndRacesAreAsTheyWere()
    {
        Assert.DoesNotContain(Replay(At(10, "Lone Qualify", Me, new On(1, 0.4))).OnRoad, c => c.Idx == 1);

        Session race = Replay(At(10, "Race", Me, new On(1, 0.4)));
        Assert.Empty(race.Unplaced);
        Assert.Same(race.Cars.Values, race.OnRoad);
        Assert.Equal([1, 2], race.Cars.Values.Select(c => c.Position).Order());
    }

    /// <summary>Its out lap is known from pit road, or from no lap counted yet when it's first seen out on the track.</summary>
    [Fact]
    public void KnowsItsOutLap()
    {
        Session session = Replay(At(10, "Practice", Me, new On(1, 0.01, LapsDone: 3, PitRoad: true), new On(2, 0.3, LapsDone: -1), new On(4, 0.3, LapsDone: 2)),
            At(11, "Practice", Me, new On(1, 0.02, LapsDone: 3), new On(2, 0.31, LapsDone: -1), new On(4, 0.31, LapsDone: 2)));
        Assert.True(session.CarOf(1)!.OnOutLap);
        Assert.True(session.CarOf(2)!.OnOutLap);
        Assert.False(session.CarOf(4)!.OnOutLap);
        Assert.Equal(0.01, session.CarOf(1)!.LapsPerS!.Value, 6); // followed from frame to frame, so it has a speed

        session.HandleFrame(Session.FromFrame(At(80, "Practice", Me, new On(1, 0.99, LapsDone: 3), new On(2, 0.99, LapsDone: -1))));
        session.HandleFrame(Session.FromFrame(At(81, "Practice", Me, new On(1, 0.005, LapsDone: 4), new On(2, 0.005, LapsDone: 0))));
        Assert.False(session.CarOf(1)!.OnOutLap);
        Assert.False(session.CarOf(2)!.OnOutLap);
    }

    /// <summary>Placed on its out lap, it's still on it; its place taken away (Ricard practice 12-22: iRacing's results gone for
    /// two minutes, 31 cars with no place) it's followed on, and its old self, where it lost it, isn't on the road.</summary>
    [Fact]
    public void KeepsItsOutLapWhenItGetsOrLosesItsPlace()
    {
        Session session = Replay(At(10, "Practice", Me, new On(1, 0.01, LapsDone: 3, PitRoad: true)), At(11, "Practice", Me, new On(1, 0.02, LapsDone: 3)),
            At(12, "Practice", Me, new On(1, 0.03, Position: 5, LapsDone: 3)));
        Assert.Empty(session.Unplaced);
        Assert.True(session.Cars[1].OnOutLap);
        Assert.Equal(5, session.Cars[1].Position);

        session.HandleFrame(Session.FromFrame(At(13, "Practice", Me, new On(1, 0.04, LapsDone: 3))));
        Assert.True(session.CarOf(1)!.OnOutLap);
        Assert.Equal(0.04, Assert.Single(session.OnRoad, c => c.Idx == 1).LapDist);
        Assert.False(session.Cars[1].InFrame(session));

        session.HandleFrame(Session.FromFrame(At(14, "Practice", Me)));
        Assert.Equal(TrackSurface.NotInWorld, session.CarOf(1)!.TrackSurface); // back in the garage: not left where it was
    }

    /// <summary>What ranks and compares by place is as it was before these cars were followed: a lap timed while it had no place isn't
    /// one of its laps (a race opens on qualifying's).</summary>
    [Fact]
    public void ALapBeforeItsPlaceIsntCompared()
    {
        Session session = Replay(At(10, "Practice", Me, new On(1, 0.99, LapsDone: -1)), At(11, "Practice", Me, new On(1, 0.005, LapsDone: 0)),
            At(110, "Practice", Me, new On(1, 0.99, LapsDone: 0)), At(111, "Practice", Me, new On(1, 0.005, LapsDone: 1)));
        Assert.Equal(100, session.CarOf(1)!.BestLap(0)!.LapTimeS!.Value, 6);

        session.HandleFrame(Session.FromFrame(At(112, "Practice", Me, new On(1, 0.015, Position: 2, LapsDone: 1))));
        Assert.Null(session.Cars[1].BestLap(0));
    }

    [Fact]
    public void ANewSessionForgetsThem()
    {
        Session session = Replay(At(10, "Practice", Me, new On(1, 0.4)));
        session.HandleFrame(Session.FromFrame(At(1, "Race", Me)));
        Assert.Empty(session.Unplaced);
        Assert.Null(session.CarOf(1));
    }

    /// <summary>Him on his out lap at half a lap; the other <paramref name="backS"/> behind, no place, no lap of its own that counts.</summary>
    private static Session HotLapAt(double time, double backS, bool itsOutLap = false)
    {
        double back = 0.5 - (backS / 100);
        return Replay(At(time - 0.1, "Practice", Me with { Dist = 0.499, PitRoad = true }, new On(1, back - 0.001, LapsDone: 2, PitRoad: itsOutLap)),
            At(time, "Practice", Me, new On(1, back, LapsDone: 2)));
    }

    [Fact]
    public void AHotLapIsCountedIn()
    {
        var watch = new HotLapWatch();
        Assert.Equal(["Hot lap behind, 5 seconds", "3 seconds", "1 second"],
            [.. new[] { 7, 4.9, 2.9, 0.9 }.Select((back, i) => watch.Update(HotLapAt(10 + i, back))?.ToSpeech()).OfType<string>()]);
        Assert.Null(new HotLapWatch().Update(HotLapAt(10, 2.9, itsOutLap: true)));
    }

    /// <summary>The same gap for a car with a place, when Soma has timed no lap yet, its or his (the Glen practice of 12-20, 1288.5 s: Soma
    /// just started, P17 on a hot lap 0.7 s back, nothing said).</summary>
    [Fact]
    public void NoLapTimedYetIsNoReasonToSayNothing()
    {
        Session session = Replay(At(9.9, "Practice", Me with { Dist = 0.499, PitRoad = true }, new On(1, 0.47, Position: 1, LapsDone: 2)),
            At(10, "Practice", Me, new On(1, 0.471, Position: 1, LapsDone: 2)));
        Assert.Equal("Hot lap behind, 3 seconds", new HotLapWatch().Update(session)?.ToSpeech());
    }

    /// <summary>A lap with minutes in its box in it isn't its pace: its class's lap is.</summary>
    [Fact]
    public void ALapSpentInItsBoxIsntItsPace()
    {
        Session session = HotLapAt(10, 2.9);
        session.CarOf(1)!.Laps[0] = new Dictionary<int, Lap> { [2] = new Lap(1, 0, 2, 600, 0, 0) };
        Assert.Equal("Hot lap behind, 3 seconds", new HotLapWatch().Update(session)?.ToSpeech());
    }

    [Fact]
    public void AFasterClassIsApproaching()
    {
        var watch = new ApproachWatch();
        Session Coming(double time, double backS) => Replay(At(time, "Practice", Me, new On(1, 0.5 - (backS / 90), ClassId: Gtp)));
        Assert.Equal(["Prototype approaching, 5 seconds", "3 seconds"],
            [.. new[] { 10, 4.9, 2.9 }.Select((back, i) => watch.Update(Coming(10 + i, back))?.ToSpeech()).OfType<string>()]);
    }

    /// <summary>Cut off by the spotter, both counts are said again with the gap as it is now.</summary>
    [Fact]
    public void ACutOffCountIsMeasuredAgain()
    {
        Assert.Equal("Hot lap behind, 4 seconds", Handler.Again(new HotLapFact(5, First: true, 1), HotLapAt(10, 4))?.ToSpeech());
        Session coming = Replay(At(10, "Practice", Me, new On(1, 0.5 - (4 / 90.0), ClassId: Gtp)));
        Assert.Equal("Prototype approaching, 4 seconds", Handler.Again(new ApproachFact(5, First: true, 1, 1, "prototype"), coming)?.ToSpeech());
    }

    /// <summary>A yellow for one is a yellow: no name, no place, and not the placed car further on.</summary>
    [Fact]
    public void AYellowForOneDoesntNameIt()
    {
        EventFact Yellow(params On[] others)
        {
            Session session = Replay(At(10, "Practice", [Me, .. others]));
            return DriverNames.About(new FlagsChangedFact(SessionFlags.Yellow, Yellows.Find(session)), session);
        }
        var off = new On(1, 0.53, Surface: TrackSurface.OffTrack);
        var further = new On(2, 0.55, Position: 1, LapsDone: 4, Surface: TrackSurface.OffTrack);

        Assert.Equal("Yellow", Yellow(off).ToSpeech());
        Assert.Equal(-1, Yellow(off).CarAbout); // not him, the only car the positions have at 0
        Assert.Equal("Yellow, 2 cars", Yellow(off, further).ToSpeech());
        Assert.Equal("Yellow. A prototype caused it", Yellow(off with { ClassId = Gtp }).ToSpeech());
        Assert.Equal("Yellow. P1 caused it", Yellow(further).ToSpeech());
    }

    /// <summary>Half a second from one on the road he's racing it: a call that can wait does.</summary>
    [Fact]
    public void ACallThatCanWaitWaitsForItToo()
    {
        var best = new BestLapFact(99, null, Mine: true, SessionBest: false);
        EventFact? Due(params On[] others)
        {
            var queue = new WindowQueue();
            queue.Hold(best, 10);
            return queue.Due(Replay(At(10, "Practice", [Me, .. others])), [], alongside: false);
        }
        Assert.Null(Due(new On(1, 0.503)));
        Assert.Equal(best, Due(new On(1, 0.52)));
    }

    /// <summary>Everything Soma has said over his recordings: a place is never 0.</summary>
    [Fact]
    public void NoTranscriptSaysP0() =>
        Assert.Empty(Directory.GetFiles(Path.Combine(Recordings.RepoRoot, "tests", "transcripts"), "*.txt")
            .SelectMany(file => File.ReadLines(file).Where(line => NoPlace().IsMatch(line)).Select(line => $"{Path.GetFileName(file)}: {line}")));

    [GeneratedRegex(@"\bP0\b")]
    private static partial Regex NoPlace();
}
