namespace Soma.Tests;

/// <summary>Leave the pits (his rules, 12-20, after the Glen's last stop). A 3600 m track, pit exit 0.05, his stall at the
/// line, 72 kph: 9 s to drive out, 2.1 s to launch. Everyone laps in 100 s, so a car's seconds to pit exit are its distance
/// to it × 100. Him P3; the leader P1; P4 behind him on his lap.</summary>
public class PitLeaveTests
{
    private const double Out = 9 + PitLeaveWatch.DefaultLaunchS, Cushion = PitLeaveWatch.DefaultCushionS, OutLap = PitLeaveWatch.DefaultOutLapPercent; // percent of his 100 s lap: seconds

    private static Session At(double time, double leaderToExitS, double? placeToExitS = null, double optional = 60,
        SessionType type = SessionType.Race, double[]? myLaps = null)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2, type: type);
        (session.SessionTime, session.InPitStall, session.PitOptRepairLeftS, session.TrackLengthM, session.PriorPitExitPct) = (time, true, optional, 3600, 0.05);
        session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 3600, PitSpeedLimitKph: 72), [], [], 0, PitStallPct: 0.0);
        Car Add(int idx, int position, double dist, int lapsDone)
        {
            Car car = PaceWindowTests.WithLaps(idx, idx == 0 && myLaps is not null ? myLaps : [100, 100, 100, 100, 100]);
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

    /// <summary>The leader so far from pit exit that his margin is <paramref name="marginS"/>.</summary>
    private static double Margin(double marginS) => marginS + Out + Cushion + OutLap;

    /// <summary>Another car, so far from pit exit (s), its laps done (his are 20, the leader's 22) and class (his is 0).</summary>
    private static Session WithCar(Session session, int idx, double toExitS, int lapsDone = 21, int classId = 0)
    {
        Car car = PaceWindowTests.WithLaps(idx, 100, 100, 100, 100, 100);
        (car.LapDist, car.EventLapsCompleted, car.ClassId) = ((((0.05 - (toExitS / 100)) % 1) + 1) % 1, lapsDone, classId);
        session.Cars[idx] = car;
        return session;
    }

    /// <summary>The next mark's line, rendered ahead while the count runs: "Leave in 30" before it starts, then each mark after
    /// the one said, none after "Go now".</summary>
    [Fact]
    public void TheNextMarkIsReadyAhead()
    {
        var watch = new PitLeaveWatch();
        string[] next = [.. new[] { Margin(40), Margin(29.5), Margin(9.5), Margin(-0.5) }
            .Select((m, i) => { watch.Update(At(i, m)); return watch.Next?.ToSpeech() ?? "-"; })];
        Assert.Equal(["Leave in 30 or lose a lap", "10", "5", "-"], next);
    }

    /// <summary>A mark is said once: the margin creeping back over it (the leader's lap varies) doesn't say it again; nor "Go now".</summary>
    [Fact]
    public void EachMarkOnce() =>
        Assert.Equal(["To not get lapped, spare 21 of 60 seconds of optional repair", "Leave in 30 or lose a lap", "Go now"],
            Said(At(0, Margin(40)), At(1, Margin(29.5)), At(2, Margin(31)), At(3, Margin(29.5)), At(4, Margin(-0.5)), At(5, Margin(0.5)), At(6, Margin(-0.5))));

    /// <summary>Two marks passed between frames: the lower one, the time left now.</summary>
    [Fact]
    public void MarksPassedTogetherSayTheLower() =>
        Assert.Equal("5", Said(At(0, Margin(40)), At(1, Margin(29.5)), At(2, Margin(4)))[^1]);

    /// <summary>After "Go now" only that car counts, as it comes round (his, 12-20): P4, sooner now, isn't counted.</summary>
    [Fact]
    public void AfterGoNowOnlyThatCarComesRound() =>
        Assert.Equal("Leave in 30 or lose a lap",
            Said(At(0, Margin(40)), At(1, Margin(29.5)), At(2, Margin(-0.5)), At(3, Margin(40), Margin(35)), At(4, Margin(29.5), Margin(25)))[^1]);

    /// <summary>A new stop counts every car again: out of the stall between them, P4 is counted.</summary>
    [Fact]
    public void ANewStopCountsEveryCarAgain()
    {
        Session left = At(3, Margin(60));
        left.InPitStall = false;
        Assert.Equal("Leave in 30 to stay ahead of P4",
            Said(At(0, Margin(40)), At(1, Margin(29.5)), At(2, Margin(-0.5)), left, At(4, Margin(60), Margin(35)), At(5, Margin(59), Margin(29.5)))[^1]);
    }

    /// <summary>The car being counted stays the one counted when every margin has gone: P4 to "Go now", though the leader is
    /// also just past its own.</summary>
    [Fact]
    public void TheCountedCarToGoNow() =>
        Assert.Equal("Go now", Said(At(0, Margin(80), Margin(40)), At(1, Margin(79), Margin(29.5)), At(2, Margin(-1), Margin(-0.5)))[^1]);

    /// <summary>The repair he'd leave is said once a stop, not again when the count moves to another car.</summary>
    [Fact]
    public void TheSpareRepairOnceAStop() =>
        Assert.Equal(["To not get lapped, spare 21 of 60 seconds of optional repair"], Said(At(0, Margin(40)), At(1, Margin(39), Margin(35))));

    /// <summary>Optional repair left when he must go: what runs past the margin, the required first; whole seconds up; none under 1.</summary>
    [Theory]
    [InlineData(59, 0, 60, 1)]
    [InlineData(59.5, 0, 60, null)]
    [InlineData(0, 0, 60, 60)]
    [InlineData(-10, 0, 60, 60)]
    [InlineData(70, 0, 60, null)]
    [InlineData(30, 20, 60, 50)]
    [InlineData(29.5, 0, 60, 31)]
    [InlineData(10, 0, 0, null)]
    [InlineData(double.NaN, 0, 60, null)]
    public void TheSpareRepair(double marginS, double required, double optional, int? spare)
    {
        Session session = At(0, 100, optional: optional);
        session.PitRepairLeftS = required;
        Assert.Equal(spare, PitLeaveWatch.SpareOptionalS(session, marginS));
    }

    /// <summary>The leader exactly on the line (0 of the lap) is still a car: 5 s from pit exit, too late, let it by.</summary>
    [Fact]
    public void TheLeaderOnTheLine() => Assert.Equal(["Let the leader by, 1 second"], Said(At(0, 5)));

    /// <summary>Letting the leader by (it's at pit exit in 14 s, he'd be there in 11.1): the cars in his class ahead of him on
    /// the road, each within 2 s of the one before, go by with it.</summary>
    [Theory]
    [InlineData(15.5, 21, 0, "Let the leader and 1 more by, 5 seconds")]
    [InlineData(16.5, 21, 0, "Let the leader by, 3 seconds")]
    [InlineData(15.5, 21, 1, "Let the leader by, 3 seconds")]
    [InlineData(15.5, 19, 0, "Let the leader by, 3 seconds")]
    public void WhoGoesByWithTheLeader(double toExitS, int lapsDone, int classId, string said) =>
        Assert.Equal([said], Said(WithCar(At(0, 14), 5, toExitS, lapsDone, classId)));

    /// <summary>A string: each within 2 s of the one before, 15.5 then 17.0, though 17.0 is 3 s behind the leader.</summary>
    [Fact]
    public void AStringGoesByTogether() =>
        Assert.Equal(["Let the leader and 2 more by, 6 seconds"], Said(WithCar(WithCar(At(0, 14), 5, 15.5), 6, 17.0)));

    /// <summary>Under caution the pace car is what he must beat (the field is behind it), with 3 s more cushion than under green.
    /// It runs a hundredth of a lap a second from 0.51 (pit exit 0.05): its speed from the second frame, 53 s out there, a margin
    /// of 53 - 11.1 - 3 = 38.9; 30 passed at 10 s. A jump of over half a lap (in the pits, on again) is no speed: nothing said.</summary>
    [Fact]
    public void UnderCautionThePaceCar()
    {
        var watch = new PitLeaveWatch();
        var said = new List<(double, string)>();
        for (int t = 0; t <= 12; t++)
        {
            Session session = At(t, 500);
            (session.UnderCaution, session.PaceCarLapDist) = (true, t < 12 ? 0.51 + (0.01 * t) : 0.21);
            if (watch.Update(session) is { } fact)
            {
                said.Add((t, fact.ToSpeech()));
            }
        }
        Assert.Equal([(1.0, "To not get lapped, spare 22 of 60 seconds of optional repair"), (10.0, "Leave in 30 or lose a lap")], said);
    }

    /// <summary>The margin creeping back over a mark said: the line ready next is still the mark below, not the one said.</summary>
    [Fact]
    public void TheNextMarkIsNotOneAlreadySaid()
    {
        var watch = new PitLeaveWatch();
        foreach ((double m, int i) in new[] { Margin(40), Margin(29.5), Margin(31) }.Select((m, i) => (m, i)))
        {
            watch.Update(At(i, m));
        }
        Assert.Equal("10", watch.Next?.ToSpeech());
    }

    /// <summary>Him leading: no lap to lose. P2 behind him on his lap is counted, then it's too late for it: nothing more
    /// (letting by is for the leader).</summary>
    [Fact]
    public void LeadingTooLateForTheNextPlace()
    {
        Session Leading(double time, double p2ToExitS)
        {
            Session session = WithCar(At(time, 100), 5, p2ToExitS, lapsDone: 19);
            (session.Positions[1], session.Positions[2], session.Cars[0].Position, session.Cars[5].Position) = (0, 5, 1, 2);
            return session;
        }
        string said = Assert.Single(Said(Leading(0, Margin(40)), Leading(1, 14)));
        Assert.StartsWith("To stay ahead of P2, spare", said, StringComparison.Ordinal);
    }

    /// <summary>Before he has a typical lap (two laps, 110 and 105) his out lap goes by his best: 4.2 s, nothing gained without a
    /// typical to compare. Margin 47.4 - 11.1 - 2 - 4.2 = 30.1, then 47.2: 29.9.</summary>
    [Fact]
    public void TheOutLapByHisBestBeforeATypical()
    {
        Session Mine(double time, double toExitS)
        {
            Session session = At(time, toExitS, myLaps: [110, 105]);
            session.Cars[0].UpdateBestLap(session.Cars[0].Laps[2][2]);
            return session;
        }
        Assert.Equal("Leave in 30 or lose a lap", Said(Mine(0, 47.4), Mine(1, 47.2))[^1]);
    }

    /// <summary>Only in a race: a practice stop with repairs has no lap to lose.</summary>
    [Fact]
    public void OnlyInARace() =>
        Assert.Empty(Said(At(0, Margin(40), type: SessionType.Practice), At(1, Margin(29.5), type: SessionType.Practice)));

    /// <summary>His out lap goes by his own typical lap (110 here, his best 105), plus what the leader gains on him in a lap (10):
    /// 4.4 + 10. So 30 is passed between 57.8 s out and 57.4 (margins 30.3 and 29.9), not by his best or the leader's lap.</summary>
    [Fact]
    public void TheOutLapIsHisTypicalAndTheirGain()
    {
        Session Mine(double time, double toExitS)
        {
            Session session = At(time, toExitS, myLaps: [110, 110, 110, 110, 105]);
            session.Cars[0].UpdateBestLap(session.Cars[0].Laps[2][5]);
            return session;
        }
        Assert.Equal(["To not get lapped, spare 30 of 60 seconds of optional repair", "Leave in 30 or lose a lap"], Said(Mine(0, 57.8), Mine(1, 57.4)));
    }

    /// <summary>What's said over a fixture, with pit exit where races.db (or the cars leaving pit road) put it.</summary>
    private static List<(double T, string Line)> Replay(string fixture, double exitPct, double exitEstS)
    {
        var watch = new PitLeaveWatch();
        Session? session = null;
        var said = new List<(double, string)>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            (session.PriorPitExitPct, session.PriorPitExitEstS) = (exitPct, exitEstS);
            if (watch.Update(session) is { } fact)
            {
                said.Add((session.SessionTime, fact.ToSpeech()));
            }
        }
        return said;
    }

    /// <summary>glen_long_repair: the Glen IMSA race 12-20, 4080-4930 s, every 6th frame; pit exit 0.0408 (races.db). His 4-minute
    /// optional repair under green, in class P17. Armed at 4703.5 with the class leader 12 s from his "Go now": the repair he'd leave.
    /// "Go now" at 4716.1; the leader (car 7) is by pit exit at 4738.3, 22.2 s on (his drive out and launch, the 2 s cushion, his
    /// out lap). Too late 3 s on: "Let the leader by, 5 seconds", and it's by 19.2 s after that, his 14 s drive out after the 5.
    /// From then only the leader counts (his, 12-20), as it comes round: "Go now" at 4821.7, by at 4843.3; again from 4896.1.</summary>
    [Fact]
    public void TheGlensLongRepair()
    {
        var said = Replay("glen_long_repair", 0.04083940386772156, 3.343003511428833);
        Assert.Equal(
        [
            "To not get lapped, spare 4 minutes of 4 minutes 12 optional repair", "Leave in 10 or lose a lap", "5", "3", "2", "1", "Go now",
            "Let the leader by, 5 seconds",
            "Leave in 30 or lose a lap", "10", "5", "3", "2", "1", "Go now",
            "Leave in 30 or lose a lap", "10", "5", "3",
        ], said.Select(s => s.Line));
        Assert.Equal([4716.1, 4719.1, 4821.7], said.Where(s => s.Line is "Go now" || s.Line.StartsWith("Let", StringComparison.Ordinal)).Select(s => Math.Round(s.T, 1)));
    }

    /// <summary>bugatti_let_by: Super Formula Lights at Bugatti 12-09, the race from the start to 750 s, every 6th frame; pit exit
    /// 0.0897 of the lap (36 cars leaving pit road there in practice and qualifying). He's in for repairs; the leader and P2 go by pit
    /// exit together at 650.7, as he's told to leave with a minute of his 2 minutes 13 of optional repair to spare against their next lap.
    /// Counted from 707.1, "Go now" at 737.7; 3 s late, the two are still within 2 s of each other: "Let the leader and 1 more by".</summary>
    [Fact]
    public void BugattiLetsTwoBy()
    {
        var said = Replay("bugatti_let_by", 0.0897, 6.61);
        Assert.Equal(
        [
            "To not get lapped, spare 1 minute of 2 minutes 13 optional repair", "Leave in 30 or lose a lap", "10", "5", "3", "2", "1", "Go now",
            "Let the leader and 1 more by, 4 seconds",
        ], said.Select(s => s.Line));
        Assert.Equal([650.7, 707.1, 737.7, 740.7], said.Where(s => s.Line.Length > 3).Select(s => Math.Round(s.T, 1)));
    }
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
