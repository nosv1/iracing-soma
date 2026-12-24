namespace Soma.Tests;

/// <summary>Leave the pits (his rules, 12-20, after the Glen's last stop). A 3600 m track, pit exit 0.05, his stall at the
/// line, 72 kph: 9 s to drive out, 2.1 s to launch. Everyone laps in 100 s, so a car's seconds to pit exit are its distance
/// to it × 100. Him P3; the leader P1; P4 behind him on his lap.</summary>
public class PitLeaveTests
{
    private const double Out = 9 + PitLeaveWatch.DefaultLaunchS, Cushion = PitLeaveWatch.DefaultCushionS, OutLap = PitLeaveWatch.DefaultOutLapPercent; // percent of his 100 s lap: seconds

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
        Assert.Equal(["To not get lapped, spare 21 of 60 seconds of optional repair", "Leave in 30 or lose a lap", "10", "Go now"],
            Said(At(0, 40 + extra), At(1, 29.5 + extra), At(2, 9.5 + extra), At(3, -0.5 + extra)));
    }

    /// <summary>P4 behind him on his lap comes by sooner than the leader: the count is for his place, the earlier of the two.</summary>
    [Fact]
    public void APlaceBehindHimCountsWhenItsSooner()
    {
        double extra = Out + Cushion + OutLap;
        Assert.Equal(["To stay ahead of P4, spare 21 of 60 seconds of optional repair", "Leave in 30 to stay ahead of P4"], Said(At(0, 80, 40 + extra), At(1, 79, 29.5 + extra)));
    }

    /// <summary>Too late for the leader on stopping, with repairs to do: let it by. It's at pit exit in 14 s; he'd be there
    /// in 11.1 s, so 3 s after leaving now it's by.</summary>
    [Fact]
    public void TooLateLetsTheLeaderBy() =>
        Assert.Equal(["Let the leader by, 3 seconds"], Said(At(0, 14), At(1, 13)));

    /// <summary>A long repair (his, 12-20): once he's let a car go, only the cars he let go count, as they come round again.</summary>
    [Fact]
    public void AfterAMissedCountOnlyTheLeader()
    {
        double extra = Out + Cushion + OutLap;
        Assert.DoesNotContain(Said(At(0, 80, 10 + extra), At(1, 79, -0.5 + extra), At(2, 78, 30), At(3, 77, 25), At(4, 30 + extra, 9 + extra),
            At(5, 29 + extra, 8 + extra)), s => s.Contains("ahead of P4", StringComparison.Ordinal) && s.StartsWith("Leave in 30", StringComparison.Ordinal));
    }

    /// <summary>talladega_leaves_caution (12-23): he left at 711.1 s, before "Go now", and was out 4.7 s ahead of the pace car
    /// (719.8 against 724.45 s), 8.7 s from the stall. "Go now" was due at 716.6 s: out at 725.3, behind it. Said now, the
    /// same getaway has him out ahead with time to react.</summary>
    [Fact]
    public void UnderCautionGoNowIsInTimeForThePaceCar()
    {
        const double PaceCarAtExitS = 724.45, HisDriveOutS = 8.7, ReactionS = 1;
        var watch = new PitLeaveWatch();
        Session? session = null;
        double? thirtyAt = null;
        foreach (Frame frame in Recordings.Loader("talladega_leaves_caution").Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            session.PriorPitExitPct = 0.978;
            if (watch.Update(session) is LeaveFact { SecondsLeft: 30, SpareOptionalS: null })
            {
                thirtyAt = session.SessionTime;
            }
        }
        double goAt = Assert.NotNull(thirtyAt) + 30;
        Assert.InRange(PaceCarAtExitS - (goAt + HisDriveOutS + ReactionS), 0.5, 3);
    }

    /// <summary>Counting from the first mark to "Go now", so the repair countdown is back after it.</summary>
    [Fact]
    public void TheCountRunsFromItsFirstMarkToGoNow()
    {
        double extra = Out + Cushion + OutLap;
        var watch = new PitLeaveWatch();
        bool[] counting = [.. new[] { At(0, 40 + extra), At(1, 29.5 + extra), At(2, 9.5 + extra), At(3, -0.5 + extra), At(4, -1.5 + extra) }
            .Select(f => { watch.Update(f); return watch.Counting; })];
        Assert.Equal([false, true, true, false, false], counting);
    }

    [Fact]
    public void NoRepairsNoCount() => Assert.Empty(Said(At(0, 60, optional: 0), At(1, 25, optional: 0)));
}

/// <summary>Rain calls (his, 12-20: "when rain starts and stops ... a hint of where the wetness could go").</summary>
public class RainTests
{
    [Theory]
    [InlineData(0.0, RainBand.None)]
    [InlineData(0.005, RainBand.None)]
    [InlineData(0.03, RainBand.Drizzle)]
    [InlineData(0.15, RainBand.Drizzle)]
    [InlineData(0.168, RainBand.Light)] // the Glen's wettest
    [InlineData(0.4, RainBand.Moderate)]
    [InlineData(0.7, RainBand.Heavy)]
    internal void Bands(double precipitation, RainBand band) => Assert.Equal(band, RainWatch.BandOf(precipitation));

    [Theory]
    [InlineData(RainBand.Light, RainBand.None, 5, "Rain starting, light. Track is moderately wet, it'll get wetter")]
    [InlineData(RainBand.None, RainBand.Light, 5, "Rain stopped. Track is moderately wet, it'll start drying")]
    [InlineData(RainBand.Heavy, RainBand.Light, 4, "Rain getting heavier, now heavy. Track is lightly wet, it'll get wetter")]
    [InlineData(RainBand.Drizzle, RainBand.Light, 4, "Rain easing, now drizzle")]
    internal void Said(RainBand band, RainBand was, int wetness, string said) => Assert.Equal(said, new RainFact(band, was, wetness).ToSpeech());

    /// <summary>The Glen IMSA race: dry on laps 5 and 6, rain back on 7 (drizzle from 1112 s). Said once it's held 30 s (at 1150 s); what it was
    /// when he got in isn't news.</summary>
    [Fact]
    public void AChangeIsSaidOnceItHolds()
    {
        var watch = new RainWatch();
        Session At(double t, double rain)
        {
            Session s = SessionFlagTests.SessionWith(SessionFlags.None);
            (s.SessionTime, s.Precipitation, s.TrackWetness, s.PlayerInCar) = (t, rain, 5, true);
            return s;
        }
        string[] said = [.. new[] { (900.0, 0.066), (940, 0.0), (1000, 0.0), (1112, 0.057), (1122, 0.093), (1150, 0.088), (1153, 0.088) }
            .Select(f => watch.Update(At(f.Item1, f.Item2))?.ToSpeech() ?? "-")];
        Assert.Equal(["-", "-", "Rain stopped. Track is moderately wet, it'll start drying", "-", "-", "Rain starting, drizzle. Track is moderately wet, it'll get wetter", "-"], said);
    }
}
