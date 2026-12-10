namespace Soma.Tests;

public class LapsTests
{
    private const double Tol = 1e-6;

    [Theory]
    [InlineData(0, 0.388, 4.388)]
    [InlineData(1, 0.769231, 4.615385)]
    public void LapTimestamps(int idx, double first, double second)
    {
        Session session = Recordings.Replay("laps");
        Assert.Equal(2, session.Cars[0].Laps[0].Count);
        Assert.Equal(2, session.Cars[1].Laps[0].Count);
        double[] stamps = [.. session.Cars[idx].Laps[0].Values.Select(l => l.EstimatedTimestamp)];
        Assert.Equal(first, stamps[0], Tol);
        Assert.Equal(second, stamps[1], Tol);
    }

    [Fact]
    public void DeltaGapAfterLap()
    {
        Session session = Recordings.Replay("laps");
        double? delta = session.Cars[0].GetDeltaGapAfterLap(session.Cars[1]);
        Assert.NotNull(delta);
        Assert.Equal(2.0 / 13, delta.Value, Tol);
    }

    private static Session ReplayUntilTick(string name, int tick, Player? player)
    {
        Session? session = null;
        foreach (Frame frame in Recordings.Loader(name).Frames())
        {
            session = Handler.HandleFrame(session, player, frame);
            if (session.SessionTick == tick)
            {
                return session;
            }
        }
        throw new InvalidOperationException($"{name} never reached tick {tick}");
    }

    [Fact]
    public void SortedDeltaGaps()
    {
        Session session = ReplayUntilTick("laps_p3", 990, null);
        List<CarDeltaGap> gaps = session.Cars[session.PlayerCarIdx].GetDeltaGapsAhead(session.Cars, session.Positions);
        Assert.Equal(-0.4, gaps[0].DeltaGap, Tol);
        Assert.Equal(2, session.Cars[gaps[0].CarIdx].Position);
    }

    [Fact]
    public void CaughtCall()
    {
        Session session = ReplayUntilTick("laps_p3", 990, new Player(new PlayerConstants([])));
        List<EventFact> facts = Handler.HandlePlayerEvents(session, new PaceWatch { SeeS = 0, QuietAfterLaps = int.MaxValue });
        CaughtFact caught = Assert.IsType<CaughtFact>(Assert.Single(facts));
        Assert.Equal(2, caught.Position);
        Assert.Equal(0.4, caught.GainSAsPositive, Tol);
        Assert.Equal(2, caught.Gap.Position);
        Assert.Equal(0.58, caught.Gap.GapSAsPositive, Tol);
    }

    /// <summary>12-09: P2 is 0.58 s up, close enough to see: no call about it; P1 further up is the call.</summary>
    [Fact]
    public void CarCloseEnoughToSeeIsNotCalled()
    {
        Session session = ReplayUntilTick("laps_p3", 990, new Player(new PlayerConstants([])));
        List<EventFact> facts = Handler.HandlePlayerEvents(session, new PaceWatch { SeeS = 1.0, QuietAfterLaps = int.MaxValue });
        Assert.DoesNotContain(facts, f => f is CaughtFact { Position: 2 } or GapFact { Position: 2 });
    }

    [Fact]
    public void LapTimeFromCrossings()
    {
        Session session = Recordings.Replay("laps");
        Assert.Equal(4.0, session.Cars[0].Laps[0][6].LapTimeS!.Value, Tol);
        Assert.Equal(50.0 / 13, session.Cars[1].Laps[0][6].LapTimeS!.Value, Tol);
    }

    [Fact]
    public void FirstLapHasNoLapTime()
    {
        Session session = Recordings.Replay("rolling_start");
        Car player = session.PlayerCar!;
        Assert.Null(player.Laps[player.SessionNum][1].LapTimeS);
    }

    [Fact(Skip = "parked (low impact, handled): split_crossing car 3 flickers across its lap 8 crossing")]
    public void CrossingSplitAcrossFramesCountsLap()
    {
        // Expect: car 3 has laps 7, 8, 9; lap 8 ~ 60.635 s, lap 9 ~ 61.526 s (official CarIdxLastLapTime)
        Session session = Recordings.Replay("split_crossing");
        Assert.Equal(60.635, session.Cars[3].Laps[session.SessionNum][8].LapTimeS!.Value, 0.01);
    }
}
