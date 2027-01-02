namespace Soma.Tests;

/// <summary>Box ahead of the class leader (Chris, 12-13, from his old endurance sheet).</summary>
public class BoxAheadTests
{
    /// <summary>The live fill under Full, then even with spare (his, 12-27): the even part and the spare while another stop is to come,
    /// a tank at most; the last stop what's needed; Even stints no spare.</summary>
    [Theory]
    [InlineData(120, (int)Strategy.FullThenEvenSpare, 19.88, 79.88)]
    [InlineData(160, (int)Strategy.FullThenEvenSpare, 30, 84.8)]
    [InlineData(50, (int)Strategy.FullThenEvenSpare, 19.88, 50)]
    [InlineData(120, (int)Strategy.Aggressive, 19.88, 60)]
    [InlineData(120, (int)Strategy.AggressiveTwo, 19.88, 60)] // Full, then even: no spare
    [InlineData(120, (int)Strategy.FullTanks, 19.88, 120)]
    public void FillWithTheSpare(double neededL, int strategy, double spareL, double fill) =>
        Assert.Equal(fill, BoxAheadWatch.Fill(neededL, 0, 84.8, (Strategy)strategy, spareL), 6);

    /// <summary>Motegi, Full, then even with spare (12-29): arriving with 1.9 L and 84.3 L to go, the tank must hold 86.2 L, more than
    /// its 84.8: two stops, so the even half and the spare (62.15 L), not a brimmed tank and a lap's splash after it.</summary>
    [Fact]
    public void TheStopsCountWhatHeArrivesWith() =>
        Assert.Equal(42.15 + 20, BoxAheadWatch.Fill(84.3, 1.9, 84.8, Strategy.FullThenEvenSpare, 20), 6);

    [Theory]
    [InlineData(BoxAheadCall.Within, 3, "Box within 3 laps to stay ahead of the leader, no extra stop")]
    [InlineData(BoxAheadCall.Within, 1, "Box this lap to stay ahead of the leader, no extra stop")]
    [InlineData(BoxAheadCall.Missed, 0, "Too late to box ahead of the leader. Stay out till they're by")]
    [InlineData(BoxAheadCall.LeaderBy, 0, "Leader's by. Box this lap")]
    [InlineData(BoxAheadCall.Catching, 0, "The leader will catch you this lap. Box this lap")]
    internal void Says(BoxAheadCall call, int laps, string said) => Assert.Equal(said, new BoxAheadFact(call, laps).ToSpeech());

    /// <summary>His, 12-13: on the lap he's coming in, the service to set.</summary>
    [Fact]
    public void BoxThisLapSaysTheService()
    {
        Assert.Equal("Box this lap to stay ahead of the leader, no extra stop\n4 tyres, add 52 litres",
            new BoxAheadFact(BoxAheadCall.Within, 1) { Service = new PitPlan(true, 52) }.ToSpeech());
        Assert.Equal("The leader will catch you this lap. Box this lap\nFuel only, add 18 litres",
            new BoxAheadFact(BoxAheadCall.Catching) { Service = new PitPlan(false, 18) }.ToSpeech());
    }

    /// <summary>His, 12-14 (the Glen AI race: nothing called his stop and he nearly ran dry): box for fuel, with the
    /// service, whatever the leader is doing.</summary>
    [Fact]
    public void BoxThisLapForFuel() =>
        Assert.Equal("Box this lap\n4 tyres, add 31 litres", new BoxAheadFact(BoxAheadCall.Fuel) { Service = new PitPlan(true, 31) }.ToSpeech());

    /// <summary>Just past pit entry, by distance (his, 12-18): short of the finish and the fuel won't reach his pit box the time
    /// after next (road: 0.0 then, 1 L left since 12-19, see MarginLaps; ovals a lap more). Was: under 2 laps of fuel won't reach the entry after next; a stop must be
    /// due (fuel short of the laps left).</summary>
    [Theory]
    [InlineData(1.6, 10.0, 2.06, true)]
    [InlineData(2.29, 11.02, 2.03, false)] // Monza 12-18 just before the lap-12 line: the box after next is in reach
    [InlineData(1.29, 10.02, 2.03, true)] // a lap on: it isn't; to the box with 0.26 laps (0.95 L) left
    [InlineData(2.29, 11.02, 3.13, true)] // the same on an oval, 1.1 laps more
    [InlineData(1.6, 1.0, 2.06, false)] // fuel to the finish
    internal void MustBoxForFuel(double fuelLaps, double toFinishLaps, double toBoxAfterNextLaps, bool box) =>
        Assert.Equal(box, BoxAheadWatch.MustBoxForFuel(fuelLaps, toFinishLaps, toBoxAfterNextLaps));

    /// <summary>Practice and test drives (his, 01-02, after "No box this lap call?" in the Motegi test drive 12-28): the race's rule
    /// with the session's clock for the finish, "Box this lap or you run out next lap" and no service. The Glen's 5.47 L at 3.242 L a lap, just past pit entry: 1.7
    /// laps of fuel, the box after next 2.1 away. A test drive's clock is a week (604800 s); with a minute left and 104 s laps the
    /// fuel reaches the end; with plenty of fuel, nothing.</summary>
    [Theory]
    [InlineData(SessionType.Testing, 604800, 5.47, true)]
    [InlineData(SessionType.Practice, 1743, 5.47, true)]
    [InlineData(SessionType.Practice, 60, 5.47, false)]
    [InlineData(SessionType.Practice, 1743, 40, false)]
    internal void PracticeBoxesForFuel(SessionType type, double timeLeftS, double fuelL, bool box)
    {
        Session Frame(double lapDist)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2, type: type);
            (session.SessionTimeRemain, session.FuelLevelL, session.TrackLengthM, session.PriorPitEntryPct) = (timeLeftS, fuelL, 5430, 0.953);
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 5430), [], [], 0, PitStallPct: 0.99) { FuelMaxL = 106 };
            Car me = PaceWindowTests.WithLaps(0, 104.05, 104.05, 104.05, 104.05, 104.05);
            (me.Position, me.LapDist, me.EventLapsCompleted, me.SessionNum) = (1, lapDist, 5, 2);
            (session.Cars[0], session.Positions[1]) = (me, 0);
            return session;
        }
        var watch = new BoxAheadWatch();
        var fuel = new FuelWatch { PriorLitresPerLap = 3.242 };
        watch.Update(Frame(0.957), fuel, new PaceWindow());
        BoxAheadFact? said = watch.Update(Frame(0.959), fuel, new PaceWindow());
        Assert.Equal(box ? "Box this lap or you run out next lap" : null, said?.ToSpeech());
    }

    /// <summary>The same stop (12-20, the Glen, 8205.0 s): 5.47 L at 3.242 L a lap, 0.959 into the lap. Live it set 57 L, for
    /// 86 laps, and two laps were left at the flag; with the stop's 43.5 s off the laps it's a lap less, the reserve kept.
    /// With no stop known here it's still the 19 laps, but no lap more can come, so only the spare goes on them (12-25).
    /// The 3 % of the laps after the stop is 1.7 L of either.</summary>
    [Theory]
    [InlineData(43.5, 56)]
    [InlineData(null, 56)]
    internal void TheFillCountsTheStopsTime(double? fixedS, double litres)
    {
        Session Frame(double lapDist)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
            (session.SessionTimeRemain, session.FuelLevelL, session.TrackLengthM, session.PriorPitEntryPct) = (1743, 5.47, 5430, 0.953);
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 5430), [], [], 0, PitStallPct: 0.99) { FuelMaxL = 106 };
            Car leader = PaceWindowTests.WithLaps(1, 92.53, 92.53, 92.53, 92.53, 92.53);
            (leader.Position, leader.LapDist, leader.EventLapsCompleted) = (1, 0.434, 78);
            Car me = PaceWindowTests.WithLaps(0, 104.05, 104.05, 104.05, 104.05, 104.05);
            (me.Position, me.LapDist, me.EventLapsCompleted, me.SessionNum) = (6, lapDist, 67, 2);
            (session.Cars[1], session.Cars[0], session.Positions[1]) = (leader, me, 1);
            return session;
        }
        var watch = new BoxAheadWatch { Prior = fixedS is { } s ? new StopPrior(s, 2.02) : null };
        var fuel = new FuelWatch { PriorLitresPerLap = 3.242 };
        watch.Update(Frame(0.957), fuel, new PaceWindow());
        BoxAheadFact box = watch.Update(Frame(0.959), fuel, new PaceWindow())!;
        Assert.Equal((BoxAheadCall.Fuel, litres), (box.Call, box.Service!.Litres));
    }

    /// <summary>An oval's green stop takes tyres by the caution call's even share (his, 12-28: "we can have that call for a green
    /// flag pit stop too"): this set at its share, 4 tyres; short of it, or no share (no set limit), fuel only. A road course
    /// keeps its own rule whatever the share says. The fuel call of <see cref="TheFillCountsTheStopsTime"/>.</summary>
    [Theory]
    [InlineData(true, 20, true)]
    [InlineData(true, 19, false)]
    [InlineData(true, null, false)]
    [InlineData(false, 20, false)]
    internal void AnOvalsGreenStopTakesTyresByTheShare(bool oval, int? greenLapsOnSet, bool tyres)
    {
        Session Frame(double lapDist)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
            (session.SessionTimeRemain, session.FuelLevelL, session.TrackLengthM, session.PriorPitEntryPct) = (1743, 5.47, 5430, 0.953);
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 5430, IsOval: oval), [], [], 0, PitStallPct: 0.99) { FuelMaxL = 106 };
            Car leader = PaceWindowTests.WithLaps(1, 92.53, 92.53, 92.53, 92.53, 92.53);
            (leader.Position, leader.LapDist, leader.EventLapsCompleted) = (1, 0.434, 78);
            Car me = PaceWindowTests.WithLaps(0, 104.05, 104.05, 104.05, 104.05, 104.05);
            (me.Position, me.LapDist, me.EventLapsCompleted, me.SessionNum) = (6, lapDist, 67, 2);
            (session.Cars[1], session.Cars[0], session.Positions[1]) = (leader, me, 1);
            return session;
        }
        var watch = new BoxAheadWatch { OvalTyres = greenLapsOnSet is { } on ? new TyreStintFact(1, on, 20) : null };
        var fuel = new FuelWatch { PriorLitresPerLap = 3.242 };
        watch.Update(Frame(0.957), fuel, new PaceWindow());
        BoxAheadFact? box = watch.Update(Frame(0.959), fuel, new PaceWindow());
        Assert.Equal(tyres, box?.Service?.Tyres);
    }

    /// <summary>Motegi in the Merc, Full, then even with its 10 minutes spare (12-28, his: "if the final stop is going to be a splash
    /// and dash or a shorter stint, that tyre switch should go to the stop before it"): the first stop, lap 25 with 2.5 L and about
    /// 82 L burnt on the set, 27 laps left. The fill is the even half and the spare (63 L, 19 laps; 7 after), so a shorter last stint follows. This set
    /// with the next stint (145 L of green running) is short of its life and the tyres waited for the last stop; it won't reach the
    /// flag (169 L), a new one here will (86 L): four tyres here, as the briefing has it. At 155 % (164.3 L): his 160 % fits this race
    /// on green running only (12-28).</summary>
    [Fact]
    public void TyresAtTheStopBeforeAShortLastStint()
    {
        Session Frame(double fuelL)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
            (session.SessionTimeRemain, session.FuelLevelL, session.TrackLengthM, session.PriorPitEntryPct) = (2792, fuelL, 4746.6, 0.953);
            session.State = SessionState.Racing; // green: the set's age counts
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 4746.6), [], [], 0, PitStallPct: 0.99) { FuelMaxL = 84.8, FuelTankL = 106 };
            Car leader = PaceWindowTests.WithLaps(1, 107.79, 107.79, 107.79, 107.79, 107.79);
            (leader.Position, leader.LapDist, leader.EventLapsCompleted) = (1, 0.96, 24);
            Car me = PaceWindowTests.WithLaps(0, 108.65, 108.65, 108.65, 108.65, 108.65);
            (me.Position, me.LapDist, me.EventLapsCompleted, me.SessionNum) = (6, 0.95, 24, 2);
            (session.Cars[1], session.Cars[0], session.Positions[1]) = (leader, me, 1);
            return session;
        }
        var watch = new BoxAheadWatch { Strategy = Strategy.FullThenEvenSpare, TyreLifePercent = 155 };
        var fuel = new FuelWatch { PriorLitresPerLap = 3.316, PriorLapS = 108.65 }; // 10 min spare: 18.3 L
        for (double f = 84.8; f > 2.5; f -= 0.9) // the set's first stint, burnt in steps the watch counts
        {
            watch.Update(Frame(f), fuel, new PaceWindow());
        }
        Session entry = Frame(2.5);
        PitPlan service = watch.ServiceFor(entry, entry.Cars[0], fuel)!;
        Assert.InRange(watch.SetAgeL, 81, 83);
        Assert.Equal(27, fuel.Now(entry)!.LapsLeft);
        Assert.Equal(63, service.Litres);
        Assert.True(service.Tyres);
    }

    /// <summary>A costed plan's tyres, priced again at the stop (12-29, his: "we should try and rework the optimal strat"): the same
    /// Motegi stop at his 160 %, where the set reaches the flag and the life rule takes none. About 25 laps on the set, 19 to the next
    /// stop and 7 after. At 0.05 s a lap per lap: kept, 0.05 × (646 + 329) = 48.75 s of wear; changed here, 21 + 0.05 × (171 + 154)
    /// = 37.25 s; at the last stop, 54.35 s. Four tyres here. No falloff: none. A plain plan (null): the life rule, none.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData(0.0, false)]
    [InlineData(0.05, true)]
    public void ACostedPlanPricesItsTyresAtTheStop(double? falloff, bool tyres)
    {
        Session Frame(double fuelL)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
            (session.SessionTimeRemain, session.FuelLevelL, session.TrackLengthM, session.PriorPitEntryPct) = (2792, fuelL, 4746.6, 0.953);
            session.State = SessionState.Racing;
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 4746.6), [], [], 0, PitStallPct: 0.99) { FuelMaxL = 84.8, FuelTankL = 106 };
            Car leader = PaceWindowTests.WithLaps(1, 107.79, 107.79, 107.79, 107.79, 107.79);
            (leader.Position, leader.LapDist, leader.EventLapsCompleted) = (1, 0.96, 24);
            Car me = PaceWindowTests.WithLaps(0, 108.65, 108.65, 108.65, 108.65, 108.65);
            (me.Position, me.LapDist, me.EventLapsCompleted, me.SessionNum) = (6, 0.95, 24, 2);
            (session.Cars[1], session.Cars[0], session.Positions[1]) = (leader, me, 1);
            return session;
        }
        var watch = new BoxAheadWatch { Strategy = Strategy.FullThenEvenSpare, TyreLifePercent = 160, CostedTyreSPerLap = falloff };
        var fuel = new FuelWatch { PriorLitresPerLap = 3.316, PriorLapS = 108.65 };
        for (double f = 84.8; f > 2.5; f -= 0.9)
        {
            watch.Update(Frame(f), fuel, new PaceWindow());
        }
        Session entry = Frame(2.5);
        Assert.Equal(tyres, watch.ServiceFor(entry, entry.Cars[0], fuel)!.Tyres);
    }

    /// <summary>Ricard 12-22 (league, GTP and GT3; Ricard debrief A1), his last lap. The GTP leader took the checkered at 5826.4
    /// s: iRacing's state went to Checkered and its clock jumped from 0 to 174.6 s, counting down its own end of the session.
    /// At 5891 s, just past pit entry (0.9305, the median of 55 cars entering that race) with 3.10 L at 3.55 L a lap, Soma
    /// read 110 s of racing left and said "Box this lap, fuel only, add 9 litres"; his own checkered flag came 0.3 s later,
    /// and he finished with 2.8 L. Once the state is Checkered the lap he's on is his last: nothing to box for.</summary>
    [Fact]
    public void NoBoxCallOnTheLastLap()
    {
        Session Frame(double lapDist)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.White, sessionNum: 2);
            (session.State, session.SessionTimeRemain, session.FuelLevelL, session.TrackLengthM, session.PriorPitEntryPct) =
                (SessionState.Checkered, 110.26, 3.10, 5741, 0.9305);
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 5741), [], [], 0, PitStallPct: 0.006) { FuelMaxL = 84.8 };
            Car leader = PaceWindowTests.WithLaps(7, 112.65, 114.30, 117.95, 115.40, 114.30);
            (leader.Position, leader.LapDist, leader.EventLapsCompleted) = (1, 0.168, 48);
            Car me = PaceWindowTests.WithLaps(18, 126.17, 126.26, 126.50, 126.42, 126.50);
            (me.Position, me.LapDist, me.EventLapsCompleted, me.SessionNum) = (16, lapDist, 43, 2);
            (session.Cars[7], session.Cars[18], session.Positions[1], session.PlayerCarIdx) = (leader, me, 7, 18);
            return session;
        }
        var watch = new BoxAheadWatch();
        var fuel = new FuelWatch { PriorLitresPerLap = 3.55 };
        Assert.Equal(1, Frame(0.9366).HisLapsLeft);
        watch.Update(Frame(0.934), fuel, new PaceWindow());
        Assert.Null(watch.Update(Frame(0.9366), fuel, new PaceWindow()));
    }

    /// <summary>Road courses keep litres (his, 12-19, Ricard: he reached the box with 0.43 L; it stutters at 0.3 to 0.4):
    /// 1 L at 3.58 L a lap is 0.28 laps more. Ovals keep their laps.</summary>
    [Theory]
    [InlineData(false, 1.1, 1.0, 3.58, 0.279)]
    [InlineData(false, 1.1, 0.0, 3.58, 0.0)]
    [InlineData(true, 1.1, 1.0, 3.58, 1.1)]
    internal void MarginLaps(bool oval, double ovalLaps, double roadL, double perLap, double laps) =>
        Assert.Equal(laps, BoxAheadWatch.MarginLaps(oval, ovalLaps, roadL, perLap), 3);

    /// <summary>Ricard 12-19, a lap before he boxed: 7.2 L at the line, 3.58 L a lap (2.01 laps), the box after next 2.05
    /// laps on. At 0.0 L it was already a box; at 1 L too, and with 0.28 laps to spare it's a box earlier on a lap like it.</summary>
    [Theory]
    [InlineData(2.01, 2.05, 0.0, true)]
    [InlineData(2.20, 2.05, 0.0, false)]
    [InlineData(2.20, 2.05, 0.279, true)]
    internal void RoadMarginBoxesEarlier(double fuelLaps, double toBoxAfterNextLaps, double marginLaps, bool box) =>
        Assert.Equal(box, BoxAheadWatch.MustBoxForFuel(fuelLaps, 10, toBoxAfterNextLaps + marginLaps));

    /// <summary>Just past pit entry at 0.95, stall at 0.02: the next entry is nearly a lap on, the stall 0.07 past it, and
    /// the time after next a lap more. No entry known: the line.</summary>
    [Theory]
    [InlineData(0.956, 0.95, 0.02, 2.064)]
    [InlineData(0.003, null, 0.02, 2.017)]
    [InlineData(0.003, null, -1, 1.997)]
    internal void TheBoxAfterNextIsADistance(double here, double? entry, double stall, double laps) =>
        Assert.Equal(laps, BoxAheadWatch.BoxAfterNextLaps(here, entry, stall), 3);

    /// <summary>Just past pit entry, the leader 60 s back on the road, a 40 s stop, 3 s clear: 17 s of cushion. At 6 s a lap
    /// it's 11 at the next entry, 5 at the one after, gone at the third: 2 entries left.</summary>
    [Theory]
    [InlineData(60, 40, 3, 5.0, 3)]
    [InlineData(60, 40, 3, 6.0, 2)]
    [InlineData(60, 40, 3, 16.0, 1)]
    [InlineData(60, 40, 3, 17.0, 0)] // exactly gone at the next entry: that one's too late
    [InlineData(60, 40, 3, 100.0, 0)]
    [InlineData(43, 40, 3, 6.0, 0)] // no cushion now
    [InlineData(30, 40, 3, 6.0, 0)]
    internal void PitEntriesLeft(double behindS, double stopS, double marginS, double gainS, int entries) =>
        Assert.Equal(entries, BoxAheadWatch.BoxesLeft(behindS, stopS, marginS, gainS));

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-0.5)] // he's the quicker one
    internal void NotClosingIsNoCall(double? gainS) => Assert.Null(BoxAheadWatch.BoxesLeft(60, 40, 3, gainS));

    [Fact]
    public void AnUnknownStopIsNoCall() => Assert.Null(BoxAheadWatch.BoxesLeft(60, double.NaN, 3, 6));

    /// <summary>The Glen in the Merc (12-13): 29 s lane + 1.0 box in + 1.4 launch + 1.3 fill fixed, 2.6 L/s; 52 L and tyres.</summary>
    [Fact]
    public void AStopIsTheFixedPartTheFillAndTheTyres() =>
        Assert.Equal(32.7 + 20 + 21, BoxAheadWatch.StopSeconds(new StopPrior(32.7, 2.6), 52, 21), 6);

    [Fact]
    public void FuelOnlyLeavesTheTyresOut() =>
        Assert.Equal(32.7 + 20, BoxAheadWatch.StopSeconds(new StopPrior(32.7, 2.6), 52, 0), 6);
}

/// <summary>Does boxing now add a stop (his, 12-20, the Glen IMSA race)? A tank is 32 laps there.</summary>
public class BoxNowTests
{
    [Theory]
    [InlineData(1, 21, 73, true, 21)] // lap 10: live "Box this lap to stay ahead of the leader"; 2 stops to go, 3 if he'd come in
    [InlineData(1, 31, 54, true, 31)] // lap 30, just out of the pits: 1 stop, 2 if he'd come in
    [InlineData(1, 1, 18, false, 1)] // lap 69: out of fuel, and a tank makes it
    [InlineData(2, 10, 34, false, 10)] // a tank covers the rest from here: no extra stop
    [InlineData(2, 10, 35, true, 10)] // one lap more and it doesn't
    [InlineData(1, 20, 20, true, null)] // fuel to the flag: any stop is extra, none planned
    internal void Adds(int boxLaps, int fuelLaps, int lapsLeft, bool adds, int? planned) =>
        Assert.Equal(new BoxNow(adds, planned), BoxAheadWatch.Compare(boxLaps, fuelLaps, 32, lapsLeft));

    [Theory]
    [InlineData(true, 31, "The leader will lap you in 2 laps. Boxing now adds a stop, stay out, planned stop in 31 laps")]
    [InlineData(false, 10, "The leader will lap you in 2 laps")] // the box calls say when
    [InlineData(true, null, "The leader will lap you in 2 laps")] // no stop left: nothing to wonder about
    internal void SaidWithTheLapping(bool adds, int? planned, string said) =>
        Assert.Equal(said, new LappedFact(1, 1, 2) { Box = new BoxNow(adds, planned) }.ToSpeech());
}

/// <summary>Lap by lap with a stop due (12-13, his): every lap from 3 out; missed, once, then once when the leader is by.</summary>
public class BoxAheadStepTests
{
    private static List<string> Said(BoxAheadWatch watch, params (bool By, int? Laps)[] laps) =>
        laps.Select(l => watch.Step(l.By, l.Laps, lapsOfFuel: 10)?.ToSpeech()).OfType<string>().ToList();

    [Fact]
    public void EveryLapFromThreeOut() =>
        Assert.Equal(["Box within 3 laps to stay ahead of the leader, no extra stop", "Box within 2 laps to stay ahead of the leader, no extra stop",
            "Box this lap to stay ahead of the leader, no extra stop"],
            Said(new BoxAheadWatch(), (false, 5), (false, 4), (false, 3), (false, 2), (false, 1)));

    [Fact]
    public void MissedItStaysOutUntilTheLeaderIsBy() =>
        Assert.Equal(["Box this lap to stay ahead of the leader, no extra stop", "Too late to box ahead of the leader. Stay out till they're by",
            "Leader's by. Box this lap"],
            Said(new BoxAheadWatch(), (false, 1), (false, 0), (false, 0), (false, 0), (true, null), (true, null)));

    /// <summary>His call (12-13): box on the lap the leader catches him, so he's in the pits as they come by.</summary>
    [Fact]
    public void MissedItBoxesTheLapTheLeaderCatchesHim()
    {
        var watch = new BoxAheadWatch();
        Assert.Equal("Too late to box ahead of the leader. Stay out till they're by", watch.Step(false, 0, 10)?.ToSpeech());
        Assert.Null(watch.Step(false, 0, 10));
        Assert.Equal("The leader will catch you this lap. Box this lap", watch.Step(false, 0, 10, catchesThisLap: true)?.ToSpeech());
        Assert.Null(watch.Step(true, null, 10)); // then by: already said
    }

    [Theory]
    [InlineData(5, 6.0, true)]
    [InlineData(6, 6.0, true)]
    [InlineData(7, 6.0, false)]
    [InlineData(5, null, false)]
    [InlineData(5, -1.0, false)]
    internal void CatchesBeforeTheNextPitEntry(double behindS, double? gainS, bool catches) =>
        Assert.Equal(catches, BoxAheadWatch.CatchesThisLap(behindS, gainS));

    [Fact]
    public void TheLeaderAlreadyByWithNoMissIsQuiet() =>
        Assert.Empty(Said(new BoxAheadWatch(), (true, null), (true, null)));

    /// <summary>The leader pits: the cushion comes back, and so does the countdown.</summary>
    [Fact]
    public void TheCushionComingBackStartsItAgain() =>
        Assert.Equal(["Too late to box ahead of the leader. Stay out till they're by", "Box within 2 laps to stay ahead of the leader, no extra stop"],
            Said(new BoxAheadWatch(), (false, 0), (false, 20), (false, 2)));

    [Fact]
    public void FuelRunningOutFirstIsTheFuelCalls() =>
        Assert.Null(new BoxAheadWatch().Step(false, 3, lapsOfFuel: 2.4));

    [Fact]
    public void ItsASetting() =>
        Assert.Equal("Box within 5 laps to stay ahead of the leader, no extra stop", new BoxAheadWatch { WithinLaps = 5 }.Step(false, 5, 10)?.ToSpeech());
}

/// <summary>Pit entry, learned from the cars that drive onto pit road (12-13: the box-ahead call decides there).</summary>
public class PitEntryTests
{
    private static Session Frame(double time, params (int Idx, double Dist, bool OnPitRoad)[] cars)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionTime = time;
        foreach ((int idx, double dist, bool pit) in cars)
        {
            session.Cars[idx] = new Car(idx, idx + 1, 0, time, TrackSurface.OnTrack, dist, 10) { OnPitRoad = pit };
        }
        return session;
    }

    /// <summary>The Glen (12-13): pit road starts at 0.9533.</summary>
    [Fact]
    public void ThreeCarsDrivingInTeachIt()
    {
        Session session = Frame(0);
        session.HandleFrame(Frame(1, (1, 0.951, false), (2, 0.952, false), (3, 0.950, false)));
        session.HandleFrame(Frame(2, (1, 0.9533, true), (2, 0.9534, true), (3, 0.9532, true)));
        Assert.Equal(0.9533, session.PitEntryPct!.Value, 4);
    }

    [Fact]
    public void ATowIsntAnEntry()
    {
        Session session = Frame(0);
        session.HandleFrame(Frame(1, (1, 0.40, false), (2, 0.41, false), (3, 0.42, false)));
        session.HandleFrame(Frame(2, (1, 0.97, true), (2, 0.97, true), (3, 0.97, true)));
        Assert.Null(session.PitEntryPct);
    }
}

/// <summary>"Box, box" a call window or two before pit entry (his, 12-13). Pit entry at 0.95; straights at 0.10–0.20,
/// 0.55–0.70 and 0.80–0.88.</summary>
public class BoxReminderTests
{
    private static readonly StraightWindow[] Glen = [new(0.10, 0.20), new(0.55, 0.70), new(0.80, 0.88)];

    [Theory]
    [InlineData(1, 0.80)] // the last straight before pit entry
    [InlineData(2, 0.55)]
    [InlineData(5, 0.55)] // only two within half a lap: the furthest
    internal void SaidAtTheStartOfAWindowBeforePitEntry(int before, double at) =>
        Assert.Equal(at, BoxReminder.Point(0.95, Glen, before, 100), 6);

    /// <summary>A window running into pit entry ends after it: too late for a reminder.</summary>
    [Fact]
    public void AWindowPastPitEntryDoesntCount() =>
        Assert.Equal(0.80, BoxReminder.Point(0.95, [.. Glen, new StraightWindow(0.93, 0.02)], 1, 100), 6);

    [Fact]
    public void NoWindowsIsTenSecondsBefore() =>
        Assert.Equal(0.85, BoxReminder.Point(0.95, [], 1, 100), 6);

    [Theory]
    [InlineData(0.79, 0.81, 0.80, true)]
    [InlineData(0.80, 0.81, 0.80, false)] // already past
    [InlineData(0.99, 0.01, 0.00, true)] // across the line
    [InlineData(0.81, 0.79, 0.80, false)] // backwards
    [InlineData(-1, 0.81, 0.80, false)] // no last frame
    internal void Crossing(double last, double now, double point, bool crossed) =>
        Assert.Equal(crossed, BoxReminder.Crossed(last, now, point));

    /// <summary>After the practice box call (his 12-19 suite, built 01-02): armed, "Box, box" comes in practice and test drives as in
    /// a race, 10 s before pit entry with no call windows (0.85 of a 100 s lap, entry 0.95); never in qualifying.</summary>
    [Theory]
    [InlineData(SessionType.Practice, true)]
    [InlineData(SessionType.Testing, true)]
    [InlineData(SessionType.Race, true)]
    [InlineData(SessionType.LoneQualify, false)]
    internal void SaidInPracticeToo(SessionType type, bool said)
    {
        Session At(double lapDist)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
            (session.PriorPitEntryPct, session.TrackLengthM) = (0.95, 5000);
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 5000), [], [], 0, EstLapTimeS: 100);
            (session.Cars[0], session.Positions[1]) = (new Car(0, 1, 2, 0, TrackSurface.OnTrack, lapDist, 3), 0);
            return session;
        }
        var watch = new BoxReminder();
        watch.Arm();
        Assert.Null(watch.Update(At(0.84)));
        Assert.Equal(said, watch.Update(At(0.86)) is not null);
    }

    /// <summary>Chicagoland 12-30 (`20261230-191349`, his: "i missed the bloody pit entry, box call came too late compared to
    /// when i needed to brake for pit entry"): "Box, box" came at 56 % of the lap, the window before pit entry (89 %); he
    /// brakes for it from 59 %. On an oval it's at spot 2 now (his, 01-01), halfway by default: each one at 50 %.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void OnAnOvalAtSpotTwo()
    {
        if (!Recordings.Full().TryGetValue("20261230-191349", out string? dir))
        {
            return; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        List<double> at = [];
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            FrameResult result = Handler.OnFrame(session, frame, player);
            session = result.Session;
            if (result.EventFacts.OfType<BoxReminderFact>().Any() && session.PlayerCar is { } me)
            {
                at.Add(me.LapDist);
            }
        }

        Assert.NotEmpty(at);
        Assert.All(at, d => Assert.InRange(d, 0.5, 0.52)); // his braking starts at 0.586
    }
}

/// <summary>The whole watch, frame by frame (his, 12-13: "better check I'm actually not in pit road" before "too late").
/// A 5.4 km lap of 100 s, pit entry at 0.95 (three cars drive in), the decision 30 m past it at 0.9556. He's P2 on 20 L
/// with 30 laps left at 3.4 L: a stop is due, 64.8 L and tyres, about 76 s; the leader is 40 s back on the road, so
/// it's too late.</summary>
public class BoxAheadWatchTests
{
    private static Session Frame(double time, double myDist, TrackSurface mySurface = TrackSurface.OnTrack, bool myPit = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionTime = time;
        session.DurationType = DurationType.Laps;
        session.SessionLapsRemain = 25; // a tank is 24 laps: boxing next time by is the one stop he needs anyway
        session.FuelLevelL = 20;
        session.TrackLengthM = 5400;
        session.Info = new SessionInfo(new WeekendInfo(1, 2, TrackId: 9, TrackLengthM: 5400), [], [], 0, EstLapTimeS: 100, FuelMaxL: 84.8);
        session.Cars[0] = new Car(0, 2, 0, time, mySurface, myDist, 10) { OnPitRoad = myPit, EstTimeS = myDist * 100 };
        session.Cars[1] = new Car(1, 1, 0, time, TrackSurface.OnTrack, 0.55, 10) { EstTimeS = 55 }; // 40 s back on the road
        bool entered = time >= 1;
        for (int idx = 3; idx <= 5; idx++)
        {
            session.Cars[idx] = new Car(idx, idx, 0, time, TrackSurface.OnTrack, entered ? 0.95 : 0.949, 9) { OnPitRoad = entered };
        }
        return session;
    }

    private static Session Race()
    {
        Session session = Frame(-1, 0.94);
        foreach ((int idx, double lapS) in new[] { (0, 102.0), (1, 100.0) })
        {
            session.Cars[idx].Laps[0] = Enumerable.Range(4, 6).ToDictionary(n => n, n => new Lap(idx, 0, n, lapS, n * lapS, 0));
        }
        session.HandleFrame(Frame(0, 0.94));
        session.HandleFrame(Frame(1, 0.945)); // the three cars drive in: pit entry 0.95
        return session;
    }

    private static List<string> Said(params Session[] frames)
    {
        Session session = Race();
        var watch = new BoxAheadWatch { Prior = new StopPrior(30, 2.6) };
        var fuel = new FuelWatch { PriorLitresPerLap = 3.4 };
        var said = new List<string>();
        foreach (Session frame in frames)
        {
            session.HandleFrame(frame);
            if (watch.Update(session, fuel, new PaceWindow())?.ToSpeech() is { } line)
            {
                said.Add(line);
            }
        }
        return said;
    }

    [Fact]
    public void PastPitEntryOnTheTrackIsTooLate() =>
        Assert.Equal(["Too late to box ahead of the leader. Stay out till they're by"],
            Said(Frame(2, 0.950), Frame(3, 0.955), Frame(4, 0.957), Frame(5, 0.960)));

    /// <summary>30 laps left: boxing next time by would mean another stop, so there's no window to miss (his, 12-20).</summary>
    [Fact]
    public void QuietWhenBoxingAddsAStop()
    {
        Session[] frames = [Frame(2, 0.950), Frame(3, 0.955), Frame(4, 0.957), Frame(5, 0.960)];
        Array.ForEach(frames, f => f.SessionLapsRemain = 30);
        Assert.Empty(Said(frames));
    }

    [Fact]
    public void OnThePitEntryRoadIsQuiet() =>
        Assert.Empty(Said(Frame(2, 0.950, TrackSurface.ApproachingPits), Frame(3, 0.955, TrackSurface.ApproachingPits),
            Frame(4, 0.957, TrackSurface.ApproachingPits), Frame(5, 0.960, TrackSurface.InPitStall, myPit: true)));

    [Fact]
    public void HisOwnPitRoadFlagIsQuiet() =>
        Assert.Empty(Said(Frame(2, 0.950), Frame(3, 0.955), Frame(4, 0.957, myPit: true)));
}

/// <summary>His rule (12-14): a set lasts 1.5 of the car's tank as built, the Merc's 106 L: 159 L. Tyres at a stop when
/// the set's fuel so far plus the next stint passes it.</summary>
public class TyresRuleTests
{
    [Theory]
    [InlineData(84.8, 84.8, true)] // full tanks, stop 1: 169.6 L
    [InlineData(84.8, 17.9, false)] // then the splash on the new set
    [InlineData(84.8, 51.4, false)] // full, then even, stop 1: 136.2 L
    [InlineData(136.2, 51.4, true)] // and stop 2: 187.6 L
    [InlineData(106, 53, false)] // exactly 159: fuel only
    internal void ASetLastsATankAndAHalf(double ageL, double nextL, bool tyres) =>
        Assert.Equal(tyres, BoxAheadWatch.Tyres(ageL, nextL, 106, 150, 21));

    [Fact]
    public void NoTyreTimeIsNeverTyres() => Assert.False(BoxAheadWatch.Tyres(150, 80, 84.8, 150, 0));
}

/// <summary>The set's age live (12-14): fuel burnt since iRacing counted a new set; a fill adds nothing.</summary>
public class SetAgeTests
{
    /// <summary>12-15 at the Glen: the count stayed at 1, the four ticks cleared one by one in the box.</summary>
    [Fact]
    public void TyresDoneInTheBoxAreANewSet()
    {
        var watch = new BoxAheadWatch();
        var fuel = new FuelWatch();
        var window = new PaceWindow();
        Session Box(PitService service, bool inStall, double fuelL)
        {
            Session session = At(fuelL, 1);
            (session.PitService, session.InPitStall) = (service, inStall);
            return session;
        }
        foreach (Session s in new[] { Box(PitService.Tyres, false, 6), Box(PitService.None, false, 5.5), Box(PitService.Tyres, false, 5.1), Box(PitService.Tyres, true, 5.1), Box(PitService.LeftRear, true, 84.8) })
        {
            watch.Update(s, fuel, window);
        }
        Assert.Equal(0.9, watch.SetAgeL, 6); // unticked on track, or one tyre still to do: the same set
        watch.Update(Box(PitService.None, true, 84.8), fuel, window);
        Assert.Equal(0, watch.SetAgeL, 6);
    }

    private static Session At(double fuelL, int sets)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.FuelLevelL = fuelL;
        session.TireSetsUsed = sets;
        session.State = SessionState.Racing; // under green: the set's age counts (12-28)
        return session;
    }

    [Fact]
    public void BurnAddsUpAFillDoesNotANewSetResets()
    {
        var watch = new BoxAheadWatch();
        var fuel = new FuelWatch();
        var window = new PaceWindow();
        foreach (Session s in new[] { At(84.8, 1), At(84.3, 1), At(83.8, 1), At(84.0, 1), At(83.5, 1) })
        {
            watch.Update(s, fuel, window);
        }
        Assert.Equal(1.5, watch.SetAgeL, 6); // 0.5 + 0.5 + 0.5, the 0.2 L rise not counted
        watch.Update(At(83.0, 2), fuel, window);
        Assert.Equal(0, watch.SetAgeL, 6);
    }
}
