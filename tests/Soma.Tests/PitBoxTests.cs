namespace Soma.Tests;

/// <summary>Counted into his pit box (Chris, 12-09: 5, 3, 2, 1). A 3600 m track and a 72 kph limit
/// (20 m/s), so one second to the box is 1/180 of a lap.</summary>
public class PitBoxTests
{
    private const double LapsPerS = 1.0 / 180;

    private static Session At(double lapDist, double stallPct = 0.05, bool onPitRoad = true, bool inStall = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.TrackLengthM = 3600;
        session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 3600, PitSpeedLimitKph: 72), [], [], 0, PitStallPct: stallPct);
        session.PlayerOnPitRoad = onPitRoad;
        session.InPitStall = inStall;
        session.Cars[0] = new Car(0, 9, 0, 0, TrackSurface.OnTrack, (lapDist % 1 + 1) % 1, 5);
        return session;
    }

    /// <summary>Seconds to a stall at 0.05, as lap distance.</summary>
    private static double Out(double seconds) => 0.05 - seconds * LapsPerS;

    private static List<string> Said(PitBoxWatch watch, params Session[] frames) =>
        frames.Select(f => watch.Update(f)?.ToSpeech()).OfType<string>().ToList();

    [Fact]
    public void CountsHimIn() =>
        Assert.Equal(["Box in 5", "3", "2", "1"],
            Said(new PitBoxWatch(), At(Out(8)), At(Out(4.9)), At(Out(2.9)), At(Out(1.9)), At(Out(0.9)), At(Out(0.1))));

    [Fact]
    public void TimeIsDistanceAtTheLimit() =>
        Assert.Equal(4.0, PitBoxWatch.TimeToBox(At(Out(4)))!.Value, 6);

    /// <summary>Bugatti (12-09): pit road starts before the line, his stall is after it.</summary>
    [Fact]
    public void StallPastTheLine() =>
        Assert.Equal(["Box in 5", "3", "2", "1"],
            Said(new PitBoxWatch(), At(0.97, 0.01), At(0.985, 0.01), At(0.995, 0.01), At(0.0, 0.01), At(0.006, 0.01)));

    /// <summary>A stall close to pit entry: a mark already passed isn't said late.</summary>
    [Fact]
    public void FirstFrameOnPitRoadOnlyArms() =>
        Assert.Equal(["Box in 3", "2", "1"], Said(new PitBoxWatch(), At(Out(4.5)), At(Out(2.9)), At(Out(1.9)), At(Out(0.9))));

    /// <summary>Queued behind a car at a mark: said once.</summary>
    [Fact]
    public void StoppingShortAtAMarkSaysItOnce() =>
        Assert.Equal(["Box in 3", "1"], Said(new PitBoxWatch(), At(Out(6)), At(Out(2.9)), At(Out(3.1)), At(Out(2.95)), At(Out(0.5))));

    [Fact]
    public void LeavingTheStallSaysNothing() =>
        Assert.Empty(Said(new PitBoxWatch(), At(0.05, inStall: true), At(0.051), At(0.06), At(0.08)));

    [Fact]
    public void OffPitRoadSaysNothing() =>
        Assert.Empty(Said(new PitBoxWatch(), At(Out(8), onPitRoad: false), At(Out(4), onPitRoad: false), At(Out(0.5), onPitRoad: false)));

    [Fact]
    public void NoStallInTheYamlSaysNothing() =>
        Assert.Empty(Said(new PitBoxWatch(), At(Out(8), stallPct: -1), At(Out(4), stallPct: -1), At(Out(0.5), stallPct: -1)));

    [Fact]
    public void MarksComeFromTheSettings() =>
        Assert.Equal(["Box in 10", "1"],
            Said(new PitBoxWatch { MarksS = [10, 1] }, At(Out(12)), At(Out(9)), At(Out(4)), At(Out(0.5))));

    /// <summary>pit_box_in: 12-09 race at Bugatti, his meatball stop. Pit road from before the line,
    /// stall 0.069374 past it, 60 kph; he starts braking at 265.8 s and stops at 267.9 s.</summary>
    [Fact]
    public void RealStopIsCountedIn()
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<(double Time, string Line)>();
        foreach (Frame frame in Recordings.Loader("pit_box_in").Frames())
        {
            Assert.Equal(0.069374, frame.Info.PitStallPct, 6);
            Assert.Equal(60, frame.Info.Weekend.PitSpeedLimitKph, 6);
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.Where(f => f is PitBoxFact or PitServiceFact).Select(f => (frame.SessionTime, f.ToSpeech())));
        }
        Assert.Equal(["Stopping for 4 tyres", "Box in 5", "3", "2", "1"], said.Select(s => s.Line));
        Assert.InRange(said[0].Time, 241.0, 241.5); // onto pit road at 241.2 s
        Assert.InRange(said[^1].Time, 265.0, 266.0); // "1" as he starts braking
    }

    /// <summary>glen_pit_road_touch: the 12-20 IMSA race at the Glen. At 26 kph he touched pit road at the entry for 1.2 s
    /// and drove on; live "Stopping for 4 tyres, 51 litres of fuel and tearoff".</summary>
    [Fact]
    public void TouchingPitRoadIsNotAStop()
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<string>();
        bool pitRoad = false;
        foreach (Frame frame in Recordings.Loader("glen_pit_road_touch").Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            pitRoad |= session.PlayerOnPitRoad;
            said.AddRange(packet.EventFacts.Where(f => f is PitBoxFact or PitServiceFact).Select(f => f.ToSpeech()));
        }
        Assert.True(pitRoad);
        Assert.Empty(said);
    }

    /// <summary>Slow onto pit road but staying on it: said once he's back near the limit, or (a damaged car) has held it.</summary>
    [Theory]
    [InlineData(99, 1 + PitServiceWatch.SlowHoldS)]
    [InlineData(1.4, 1.5)]
    public void ASlowEntryThatStaysIsSaidLater(double fastFrom, double saidAt)
    {
        var watch = new PitServiceWatch();
        var said = new List<double>();
        Car me = new(0, 9, 0, 0, TrackSurface.OnTrack, 0.9, 5);
        double metres = 0;
        for (int i = 0; i <= 50; i++) // rule 2: 5 s at 10 Hz; 36 kph (the limit is 72), pit road from 1 s
        {
            double now = i / 10.0;
            Session session = Driving(onPitRoad: now >= 1);
            session.SessionTime = now;
            metres += now > fastFrom + 0.05 ? 2 : 1; // 72 or 36 kph
            me.UpdateCar(new Car(0, 9, 0, now, TrackSurface.OnTrack, 0.9 + (metres / 3600), 5));
            session.Cars[0] = me;
            if (watch.Update(session) is not null)
            {
                said.Add(now);
            }
        }
        Assert.Equal([saidAt], said.Select(t => Math.Round(t, 1)));
    }

    [Theory]
    [InlineData(0x3fu, 76, "Stopping for 4 tyres, 76 litres of fuel and tearoff")]
    [InlineData(0x6fu, 0, "Stopping for 4 tyres, tearoff and fast repair")]
    [InlineData(0x10u, 0, "Stopping for fuel")]
    [InlineData(0x05u, 0, "Stopping for left side tyres")]
    [InlineData(0x18u, 20.4, "Stopping for 1 tyre and 20 litres of fuel")]
    [InlineData(0u, 40, "No service ticked")]
    public void ServiceIsSaid(uint flags, double fuelL, string said) => // PitSvFlags as iRacing sends them
        Assert.Equal(said, new PitServiceFact((PitService)flags, fuelL).ToSpeech());

    private static Session Driving(bool onPitRoad, bool inCar = true, bool inStall = false, TrackSurface surface = TrackSurface.OnTrack)
    {
        Session session = At(0.9, onPitRoad: onPitRoad, inStall: inStall);
        session.PlayerInCar = inCar;
        session.PitService = PitService.Tyres;
        session.Cars[0] = new Car(0, 9, 0, 0, surface, 0.9, 5);
        return session;
    }

    private static List<string> ServiceSaid(params Session[] frames)
    {
        var watch = new PitServiceWatch();
        return frames.Select(f => watch.Update(f)?.ToSpeech()).OfType<string>().ToList();
    }

    [Fact]
    public void ServiceSaidOnceOnEnteringFromTheTrack() =>
        Assert.Equal(["Stopping for 4 tyres"], ServiceSaid(
            Driving(false), Driving(false, surface: TrackSurface.ApproachingPits), Driving(true), Driving(true), Driving(true, inStall: true)));

    /// <summary>Getting in the car at the stall, then driving out: nothing until he comes back in.</summary>
    [Fact]
    public void ServiceNotSaidLeavingTheStall() =>
        Assert.Equal(["Stopping for 4 tyres"], ServiceSaid(
            Driving(false, inCar: false, surface: TrackSurface.NotInWorld), Driving(true, inStall: true, surface: TrackSurface.InPitStall),
            Driving(true), Driving(false), Driving(true)));

    /// <summary>Getting in the car at pit exit (practice at Bugatti, 12-09): nothing.</summary>
    [Fact]
    public void ServiceNotSaidGettingInAtPitExit() =>
        Assert.Empty(ServiceSaid(Driving(false, inCar: false, surface: TrackSurface.NotInWorld), Driving(true), Driving(true)));

    /// <summary>Leave or lose a lap (Chris, 12-09). Timing checked on his Bugatti meatball stop: the
    /// count reached 0 at 744.8 s against 744.1 s worked back from the leader at pit exit; Pocono
    /// said "Leave in 30" twice and he was out with about 15 s spare (golden transcripts).</summary>
    [Theory]
    [InlineData(30, true, "Leave in 30 or lose a lap")]
    [InlineData(5, false, "5")]
    [InlineData(0, false, "Go now")]
    public void LeaveIsSaid(int seconds, bool first, string said) =>
        Assert.Equal(said, new LeaveFact(seconds, first).ToSpeech());

    [Fact]
    public void LeaveForAPlaceAndLetByAreSaid()
    {
        Assert.Equal("Leave in 30 to stay ahead of P7", new LeaveFact(30, First: true) { For = LeaveFor.Place, Position = 7 }.ToSpeech());
        Assert.Equal("Let the leader by, 12 seconds", new LetByFact(12, 1).ToSpeech());
        Assert.Equal("Let the leader and 2 more by, 1 second", new LetByFact(1, 3).ToSpeech());
    }

    /// <summary>On stopping, the optional repair he'll leave behind (Chris, 12-11): required + optional - margin,
    /// at most the optional; nothing when it all fits.</summary>
    [Theory]
    [InlineData(20, 60, 50, 30)]    // 80 s of repairs, 50 to leave: 30 s of optional stays
    [InlineData(20, 60, 78.5, 2)]   // 1.5 s over: 2
    [InlineData(20, 60, 79.5, null)] // under a second over: the countdown covers it
    [InlineData(20, 60, 90, null)]  // it all fits
    [InlineData(20, 0, 30, null)]   // no optional repair
    public void SpareOptional(double required, double optional, double marginS, int? spare)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.PitRepairLeftS = required;
        session.PitOptRepairLeftS = optional;
        Assert.Equal(spare, PitLeaveWatch.SpareOptionalS(session, marginS));
    }

    /// <summary>The countdowns are rendered ahead (12-15, his: "a second or two late when saying leave pits"; each number
    /// took 0.75 s to make after its moment).</summary>
    [Fact]
    public void CountdownsAreRenderedAhead()
    {
        IReadOnlyList<string> ready = CountdownPhrases.All();
        Assert.All(PitLeaveWatch.DefaultMarksS, m => Assert.Contains(new LeaveFact(m, First: m >= 10).ToSpeech(), ready));
        Assert.All([5, 3, 2, 1], m => Assert.Contains(new PitBoxFact(m, First: m == 5).ToSpeech(), ready));
        Assert.Contains(new LeaveFact(0, First: false).ToSpeech(), ready);
        Assert.All(["Box, box", "Blue flag", "Yellow cleared", "1 second", "3 seconds", "Blue flag car ahead, 3 seconds", "Prototype approaching, 5 seconds", "3 seconds to approaching prototype"],
            line => Assert.Contains(line, ready)); // 12-15: the Glen's most repeated
        Assert.Equal(ready.Count, ready.Distinct().Count());
    }

    /// <summary>Minutes once the repair is over two (his, 12-15: "hearing 200 some seconds out of 300 some seconds is
    /// tough to work out").</summary>
    [Theory]
    [InlineData(30, 60, "spare 30 of 60 seconds of optional repair")]
    [InlineData(51, 120, "spare 51 of 120 seconds of optional repair")]
    [InlineData(51, 133, "spare 51 seconds of 2 minutes 13 optional repair")]
    [InlineData(220, 320, "spare 3 minutes 40 of 5 minutes 20 optional repair")]
    [InlineData(320, 320, "spare 5 minutes 20 of 5 minutes 20 optional repair")]
    public void SpareOptionalIsSaid(int spare, int optional, string said) =>
        Assert.Equal($"To not get lapped, {said}", new LeaveFact(50, First: false, spare, optional).ToSpeech());
}
