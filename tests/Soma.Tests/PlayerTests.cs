namespace Soma.Tests;

/// <summary>Player: race milestones, a fresh copy per session, each reached one said once.</summary>
public class PlayerTests
{
    /// <summary>A lap race where the player (car 0) just crossed the line.</summary>
    private static Session CrossingWith(int lapsRemaining, SessionType type = SessionType.Race)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionType = type;
        session.DurationType = DurationType.Laps;
        session.SessionLapsTotal = 20;
        session.SessionLapsRemain = lapsRemaining;
        var car = new Car(0, 2, 0, 0, TrackSurface.OnTrack, 0, 1);
        car.Events.Add(CarEvent.NewLap);
        session.Cars[0] = car;
        return session;
    }

    private static Player PlayerWith(params RaceDistanceMilestone[] milestones) => new(new PlayerConstants(milestones));

    [Fact]
    public void FirstSessionIsArmed()
    {
        Player player = PlayerWith(new LapsRemainingMilestone(5));
        Assert.Equal([new LapsRemainingMilestone(5)], player.RaceMilestones);
    }

    [Fact]
    public void SessionCopyIsNotTheConstants()
    {
        Player player = PlayerWith(new LapsRemainingMilestone(5), new LapsRemainingMilestone(3));
        player.HandleReachedRaceMilestone(null, null);
        Assert.Single(player.RaceMilestones);
        Assert.Equal(2, player.Constants.RaceMilestones.Count);
    }

    [Fact]
    public void SessionChangeResetsMilestones()
    {
        Player player = PlayerWith(new LapsRemainingMilestone(5), new LapsRemainingMilestone(3));
        player.HandleReachedRaceMilestone(null, null);
        player.HandleSessionChange();
        Assert.Equal(2, player.RaceMilestones.Count);
    }

    [Fact]
    public void NoMilestonesNoCrash()
    {
        Session? session = null;
        Player player = PlayerWith();
        foreach (Frame frame in Recordings.Loader("laps_p3").Frames())
        {
            session = Handler.DoStuff(session, frame, player).Session;
            Assert.Empty(player.Events);
        }
    }

    [Fact]
    public void AllMilestonesFiredNoCrash()
    {
        Player player = PlayerWith(new LapsRemainingMilestone(5));
        player.HandleFrame(CrossingWith(5));
        Assert.Single(player.Events);
        player.HandleFrame(CrossingWith(4));
        player.HandleFrame(CrossingWith(3));
        Assert.Empty(player.Events);
    }

    [Fact]
    public void LapMilestoneFiresOnce()
    {
        Player player = PlayerWith(new LapsRemainingMilestone(5));
        int events = 0;
        foreach (int left in new[] { 6, 5, 5 })
        {
            player.HandleFrame(CrossingWith(left));
            events += player.Events.Count;
        }
        Assert.Equal(1, events);
    }

    [Fact]
    public void PercentMilestoneFromTime()
    {
        Player player = PlayerWith(new PercentRemainingMilestone(0.5));
        Session before = CrossingWith(0);
        before.DurationType = DurationType.Timed;
        before.SessionTimeTotal = 1200;
        before.SessionTimeRemain = 601;
        player.HandleFrame(before);
        Assert.Empty(player.Events);
        Session after = CrossingWith(0);
        after.DurationType = DurationType.Timed;
        after.SessionTimeTotal = 1200;
        after.SessionTimeRemain = 540;
        player.HandleFrame(after);
        Assert.Single(player.Events);
    }

    [Fact]
    public void MilestonesOnlyInRace()
    {
        Player player = PlayerWith(new LapsRemainingMilestone(5));
        player.HandleFrame(CrossingWith(5, SessionType.Practice));
        Assert.Empty(player.Events);
    }

    [Fact]
    public void RepeatedTickNoRepeatEvents()
    {
        // rolling_start: GREEN at tick 77047. The same frame twice: the second has no facts.
        Session? session = null;
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            StuffPacket first = Handler.DoStuff(session, frame, null);
            StuffPacket again = Handler.DoStuff(first.Session, frame, null);
            Assert.Empty(again.EventFacts);
            session = first.Session;
        }
    }

    [Fact(Skip = "his call: two milestones on one crossing -> both popped, which one is said?")]
    public void TwoMilestonesSameLapOneEvent()
    {
    }

    [Fact(Skip = "his call: Lap(10) passed without a crossing at 10 (11 -> 9) -> said now, or silent?")]
    public void PassedMilestoneNotSaidLate()
    {
    }
}
