namespace Soma.Tests;

/// <summary>Leave the pits (his rules, 12-20, after the Glen's last stop). A 3600 m track, pit exit 0.05, his stall at the
/// line, 72 kph: 9 s to drive out, 2.1 s to launch. Everyone laps in 100 s, so a car's seconds to pit exit are its distance
/// to it × 100. Him P3; the leader P1; P4 behind him on his lap.</summary>
public class PitLeaveTests
{
    private const double Out = 9 + PitLeaveWatch.DefaultLaunchS, Cushion = PitLeaveWatch.DefaultCushionS, OutLap = PitLeaveWatch.DefaultOutLapS;

    private static Session At(double time, double leaderToExitS, double? placeToExitS = null, double optional = 60)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        (session.SessionTime, session.InPitStall, session.PitOptRepairLeftS, session.TrackLengthM, session.PriorPitExitPct) = (time, true, optional, 3600, 0.05);
        session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 3600, PitSpeedLimitKph: 72), [], [], 0, PitStallPct: 0.0);
        Car Add(int idx, int position, double dist, int lapsDone)
        {
            Car car = PaceWindowTests.WithLaps(idx, 100, 100, 100, 100, 100);
            (car.Position, car.LapDist, car.EventLapsCompleted) = (position, ((dist % 1) + 1) % 1, lapsDone);
            (session.Cars[idx], session.Positions[position]) = (car, idx);
            return car;
        }
        Add(0, 3, 0.0, 20);
        Add(1, 1, 0.05 - (leaderToExitS / 100), 22);
        if (placeToExitS is { } p)
        {
            Add(2, 4, 0.05 - (p / 100), 19);
        }
        return session;
    }

    private static List<string> Said(params Session[] frames)
    {
        var watch = new PitLeaveWatch();
        return [.. frames.Select(f => watch.Update(f)?.ToSpeech()).OfType<string>()];
    }

    /// <summary>Zero leaves him out ahead by the cushion and his out lap's loss: the count is that much earlier than the
    /// leader's arrival at pit exit less his drive out.</summary>
    [Fact]
    public void TheCountKeepsHimAheadThroughTheOutLap()
    {
        double extra = Out + Cushion + OutLap;
        Assert.Equal(["To not get lapped, spare 20 of 60 seconds of optional repair", "Leave in 30 or lose a lap", "10", "Go now"],
            Said(At(0, 40 + extra), At(1, 29.5 + extra), At(2, 9.5 + extra), At(3, -0.5 + extra)));
    }

    /// <summary>P4 behind him on his lap comes by sooner than the leader: the count is for his place, the earlier of the two.</summary>
    [Fact]
    public void APlaceBehindHimCountsWhenItsSooner()
    {
        double extra = Out + Cushion + OutLap;
        Assert.Equal(["To stay ahead of P4, spare 20 of 60 seconds of optional repair", "Leave in 30 to stay ahead of P4"], Said(At(0, 80, 40 + extra), At(1, 79, 29.5 + extra)));
    }

    /// <summary>Too late for the leader on stopping, with repairs to do: let it by. It's at pit exit in 14 s; he'd be there
    /// in 11.1 s, so 3 s after leaving now it's by.</summary>
    [Fact]
    public void TooLateLetsTheLeaderBy() =>
        Assert.Equal(["Let the leader by, 3 seconds"], Said(At(0, 14), At(1, 13)));

    /// <summary>A long repair: once a count has run out, the cars going by after it aren't counted, the leader still is.</summary>
    [Fact]
    public void AfterAMissedCountOnlyTheLeader()
    {
        double extra = Out + Cushion + OutLap;
        Assert.DoesNotContain(Said(At(0, 80, 10 + extra), At(1, 79, -0.5 + extra), At(2, 78, 30), At(3, 77, 25), At(4, 30 + extra, 9 + extra),
            At(5, 29 + extra, 8 + extra)), s => s.Contains("ahead of P4", StringComparison.Ordinal) && s.StartsWith("Leave in 30", StringComparison.Ordinal));
    }

    [Fact]
    public void NoRepairsNoCount() => Assert.Empty(Said(At(0, 60, optional: 0), At(1, 25, optional: 0)));
}
