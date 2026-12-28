namespace Soma.Tests;

/// <summary>Incidents (Chris, 12-09): each settled change said with the next line and the budget;
/// his laps marked clean or not. Lines from 12-08's YAML: DQ 25, penalty at 17 then every 17.</summary>
public class IncidentTests
{
    private static readonly IncidentLimits Official = new(Dq: 25, FirstPenalty: 17, PenaltyEvery: 17);

    [Theory]
    [InlineData(0, 17, false)]
    [InlineData(16, 17, false)]
    [InlineData(17, 25, true)]
    [InlineData(24, 25, true)]
    public void NextLineIsTheNearestPenaltyOrTheDq(int count, int at, bool isDq) =>
        Assert.Equal((at, isDq), Official.NextLine(count));

    [Fact]
    public void PenaltiesRepeatPastTheFirstWithoutADq()
    {
        var noDq = new IncidentLimits(FirstPenalty: 17, PenaltyEvery: 17);
        Assert.Equal((34, false), noDq.NextLine(17));
        Assert.Equal((51, false), noDq.NextLine(40));
    }

    [Fact]
    public void UnlimitedHasNoLine()
    {
        Assert.Null(IncidentLimits.None.NextLine(5));
        Assert.Null(IncidentLimits.None.FirstLine);
        Assert.Equal(17, Official.FirstLine);
    }

    /// <summary>A lap race of 20 laps where the player (car 0) is <paramref name="distance"/> laps in.</summary>
    private static Session Race(int incidents, double time, double distance = 5.5, bool crossing = false)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.DurationType = DurationType.Laps;
        session.SessionLapsTotal = 20;
        session.SessionTime = time;
        session.PlayerIncidents = incidents;
        session.IncidentLimits = Official;
        var car = new Car(0, 2, 0, 0, TrackSurface.OnTrack, 0, 1) { EventLapsCompleted = (int)distance, LapDist = distance % 1 };
        if (crossing)
        {
            car.Events.Add(CarEvent.NewLap);
        }
        session.Cars[0] = car;
        return session;
    }

    /// <summary>His lap for a timed race's rate: his typical lap, not his best (Chris, 12-11). Laps 60, 61, 59 (best),
    /// 62, 70: the middle 3 average 61.</summary>
    [Fact]
    public void HisLapIsHisTypicalLap()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        Car car = PaceWindowTests.WithLaps(0, 60, 61, 59, 62, 70);
        car.UpdateBestLap(car.Laps[2][3]);
        session.Cars[0] = car;
        Assert.Equal(61, IncidentWatch.LapS(session, car)!.Value, 9);
    }

    [Fact]
    public void StepsCloseTogetherAreSaidOnceSettled()
    {
        var watch = new IncidentWatch();
        Assert.Null(watch.Update(Race(0, 100)));
        Assert.Null(watch.Update(Race(4, 101)));
        Assert.Null(watch.Update(Race(8, 102))); // still climbing
        IncidentFact? said = watch.Update(Race(8, 104.5));
        Assert.NotNull(said);
        Assert.Equal(8, said.Added);
        Assert.Equal(8, said.Total);
        Assert.Null(watch.Update(Race(8, 110)));
    }

    /// <summary>Ricard debrief A2 (12-22): "Off track" came 3.3 s after the count, 2.0 s of settle and 1.4 s of render. The
    /// line is known on the frame the count moves, so it renders during the settle; a count that moves on is a new line, and
    /// what's said is the last one.</summary>
    [Fact]
    public void TheLineIsKnownWhenTheCountMoves()
    {
        var watch = new IncidentWatch();
        watch.Update(Race(0, 100));
        Assert.Null(watch.Pending);
        watch.Update(Race(1, 101));
        Assert.Equal("Off track, you're at 1x", watch.Pending?.ToSpeech());
        watch.Update(Race(1, 102));
        Assert.Null(watch.Pending); // once per step
        watch.Update(Race(2, 102.5));
        string? pending = watch.Pending?.ToSpeech();
        Assert.Equal("Loss of control, you're at 2x", pending);
        Assert.Equal(pending, watch.Update(Race(2, 104.6))?.ToSpeech());
    }

    [Fact]
    public void CountAtJoiningIsNotSaid()
    {
        var watch = new IncidentWatch();
        Assert.Null(watch.Update(Race(6, 100)));
        Assert.Null(watch.Update(Race(6, 105)));
    }

    /// <summary>Line 17 over 20 laps: 0.85 a lap. 5.5 laps in that's 4.7; 8 is over by 3.</summary>
    [Fact]
    public void BudgetIsTheFirstLineSpreadOverTheRace()
    {
        Assert.Equal(8 - 4.675, IncidentWatch.Budget(Race(8, 0), 8)!.Value, 6);
        Session timed = Race(8, 0);
        timed.DurationType = DurationType.Timed;
        timed.SessionTimeTotal = 1200;
        timed.SessionTimeRemain = 900; // a quarter done: 4.25
        Assert.Equal(8 - 4.25, IncidentWatch.Budget(timed, 8)!.Value, 6);
    }

    [Fact]
    public void NoBudgetOutsideARace()
    {
        Session practice = Race(3, 0);
        practice.SessionType = SessionType.Practice;
        Assert.Null(IncidentWatch.Budget(practice, 3));
    }

    /// <summary>12-18 (his): every incident is said with his count; within his rate, no laps to get back. 4 of 17 at 5.5
    /// of 20 laps is under the 4.7 allowed.</summary>
    [Fact]
    public void WithinHisRateJustTheCount()
    {
        var watch = new IncidentWatch();
        Assert.Null(watch.Update(Race(0, 100)));
        Assert.Null(watch.Update(Race(4, 101)));
        IncidentFact? said = watch.Update(Race(4, 104.5));
        Assert.NotNull(said);
        Assert.Equal("Contact, you're at 4x", said.ToSpeech());
        Assert.Null(IncidentWatch.LapsToGetBack(Race(4, 0), 4));
    }

    /// <summary>D3 (his, 12-21; the Glen: over from lap 37, back on 49): told he's over, then once at the crossing that
    /// brings him back, for the next spot. Hosted, 17 over 20 laps: 8 at 5.5 laps is over (4 clean laps); 7 laps in allows
    /// 5.95, still over; 10 laps in allows 8.5, back. Not said again on later laps.</summary>
    [Fact]
    public void BackInsideTheRateIsSaidOnce()
    {
        var watch = new IncidentWatch();
        watch.Update(Race(0, 100));
        watch.Update(Race(8, 101));
        Assert.True(watch.Update(Race(8, 104.5))!.Over);
        watch.Update(Race(8, 200, distance: 7.0, crossing: true));
        Assert.Null(watch.Back);
        watch.Update(Race(8, 300, distance: 10.0, crossing: true));
        Assert.Equal("Incident rate is back on track", watch.Back?.ToSpeech());
        Assert.True(watch.Back!.AtNextSpot);
        watch.Update(Race(8, 400, distance: 11.0, crossing: true));
        Assert.Null(watch.Back);
    }

    /// <summary>Never told he was over: nothing to come back from.</summary>
    [Fact]
    public void NoBackCallWhenNeverOver()
    {
        var watch = new IncidentWatch();
        watch.Update(Race(0, 100));
        watch.Update(Race(1, 101));
        Assert.False(watch.Update(Race(1, 104.5))!.Over);
        watch.Update(Race(1, 200, distance: 7.0, crossing: true));
        Assert.Null(watch.Back);
    }

    /// <summary>Hosted: the first penalty over the race. 17 over 20 laps is 0.85 a lap; 5.5 laps in allows 4.675, so 8
    /// is 3.325 over: 3.9 laps, 4 clean laps get it back.</summary>
    [Fact]
    public void HostedLapsToGetBackAreTheOverageOverTheLineALap() =>
        Assert.Equal(4, IncidentWatch.LapsToGetBack(Race(8, 0), 8));

    /// <summary>Hosted, timed: his lap's share of the clock. 17 over 1200 s at a 60 s lap is 0.85 a lap again; a
    /// quarter done allows 4.25, 8 is 3.75 over: 5 laps.</summary>
    [Fact]
    public void HostedTimedRaceGoesByHisLap()
    {
        Session timed = SessionFlagTests.SessionWith(SessionFlags.None, sessionNum: 2);
        timed.DurationType = DurationType.Timed;
        timed.SessionTimeTotal = 1200;
        timed.SessionTimeRemain = 900;
        timed.IncidentLimits = Official;
        timed.Cars[0] = PaceWindowTests.WithLaps(0, 60, 60, 60);
        Assert.Equal(5, IncidentWatch.LapsToGetBack(timed, 8));
    }

    /// <summary>An official race at the Glen (11 corners) on an A 3.00 licence, which needs 48 corners an incident:
    /// 0.229 a lap. 5.5 laps in allows 1.26: 1 is within it; 2 is 0.74 over, 3.2 laps, so 4.</summary>
    [Fact]
    public void OfficialGoesByTheCornersThatHoldHisRating()
    {
        Assert.Null(IncidentWatch.LapsToGetBack(OfficialRace(Race(1, 0), "A 3.00"), 1));
        Assert.Equal(4, IncidentWatch.LapsToGetBack(OfficialRace(Race(2, 0), "A 3.00"), 2));
    }

    [Fact]
    public void OfficialWithoutHisLicenceSaysNothing() =>
        Assert.Null(IncidentWatch.LapsToGetBack(OfficialRace(Race(8, 0), ""), 8));

    [Fact]
    public void NoRateOutsideARace()
    {
        Session practice = Race(8, 0);
        practice.SessionType = SessionType.Practice;
        Assert.Null(IncidentWatch.LapsToGetBack(practice, 8));
    }

    /// <summary>The session info of an official race at an 11-corner track, with his licence.</summary>
    private static Session OfficialRace(Session session, string licString)
    {
        session.Info = new SessionInfo(
            new WeekendInfo(1, 1, IsOfficial: true, Turns: 11), [],
            [new DriverEntry(0, "Me", UserId: 1, LicString: licString)], DriverCarIdx: 0);
        return session;
    }

    /// <summary>His chart (12-18): a straight climb within each whole SR, back down at the next; a class sits a step
    /// above the one below it.</summary>
    [Theory]
    [InlineData("A 3.00", 48)]
    [InlineData("A 3.50", 70.5)]
    [InlineData("A 2.99", 63.69)]
    [InlineData("B 4.00", 48)]
    [InlineData("D 1.00", 8)]
    [InlineData("R 0.50", 5)]
    [InlineData("P 4.99", 197.05)]
    public void RequiredCpiFollowsHisChart(string licString, double cpi) =>
        Assert.Equal(cpi, SafetyRating.RequiredCpi(licString)!.Value, 6);

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("X 3.00")]
    [InlineData("A three")]
    public void UnreadableLicenceHasNoCpi(string licString) => Assert.Null(SafetyRating.RequiredCpi(licString));

    /// <summary>12-18, his words, after the incident.</summary>
    [Theory]
    [InlineData(3, "Off track, you're at 6x. You're over your incident rate, 3 clean laps to get it back")]
    [InlineData(1, "Off track, you're at 6x. You're over your incident rate, 1 clean lap to get it back")]
    public void OverHisRateSaysTheLapsToGetItBack(int laps, string said) =>
        Assert.Equal(said, new IncidentFact(1, 6, (25, false), laps).ToSpeech());

    /// <summary>Close to a hard line (4 or fewer, 12-09), how close; with the rate when he's over that too.</summary>
    [Theory]
    [InlineData(1, 24, 25, true, null, "Off track, you're at 24x. 1 to the DQ")]
    [InlineData(2, 14, 17, false, null, "Loss of control, you're at 14x. 3 to the penalty")]
    [InlineData(2, 14, 17, false, 2, "Loss of control, you're at 14x. 3 to the penalty. You're over your incident rate, 2 clean laps to get it back")]
    public void CloseToALineSaysHowClose(int added, int total, int at, bool isDq, int? laps, string said) =>
        Assert.Equal(said, new IncidentFact(added, total, (at, isDq), laps).ToSpeech());

    /// <summary>12-09: the kind of incident, not the points ("off track, you're at 2x").</summary>
    [Theory]
    [InlineData(1, "Off track")]
    [InlineData(2, "Loss of control")]
    [InlineData(4, "Contact")]
    [InlineData(6, "Incidents")]
    public void KindFromThePoints(int added, string kind) => Assert.Equal(kind, IncidentFact.Kind(added));

    /// <summary>The allowance (his, 12-23), worked by hand for this morning's Oschersleben race: 14 turns, his formula licence
    /// B 1.47, about 10 laps. Holding 1.47 in B needs 16 + 0.47 × (30 − 16) = 22.58 corners per incident: 10 × 14 ÷ 22.58 =
    /// 6.2, so 6. His default 4.00 in B is the chart's 48 at once: 10 × 14 ÷ 48 = 2.9, so 2 (rounded down, never promised).</summary>
    [Theory]
    [InlineData(1.47, 10, 6)]
    [InlineData(4.0, 10, 2)]
    [InlineData(4.0, 0, 0)]
    public void AllowanceIsTheLapsTurnsOverTheDesiredRatingsCpi(double desiredSr, int laps, int allowance)
    {
        var info = new SessionInfo(new WeekendInfo(449, 1, IsOfficial: true, Turns: 14), [],
            [new DriverEntry(0, "Me", UserId: 1, LicString: "B 1.47")], DriverCarIdx: 0);
        Assert.Equal(allowance, IncidentWatch.For(info, laps, desiredSr));
    }

    /// <summary>Okayama, 12-24: A 2.85 wanting 3.00, 19 laps of 11 turns. The 4x that holds a 3.00 (48 corners each) took him
    /// down: getting past 3.00 takes 64, so 3x, from anywhere below it. At or above it, the 48 that holds it.</summary>
    [Theory]
    [InlineData("A 2.85", 3)]
    [InlineData("A 3.00", 4)]
    [InlineData("A 3.10", 4)]
    [InlineData("A 1.45", 3)]
    public void BelowTheWantedRatingTheAllowanceIsWhatGetsHimThere(string licString, int allowance)
    {
        var info = new SessionInfo(new WeekendInfo(166, 1, IsOfficial: true, Turns: 11), [],
            [new DriverEntry(0, "Me", UserId: 1, LicString: licString)], DriverCarIdx: 0);
        Assert.Equal(allowance, IncidentWatch.For(info, 19, desiredSr: 3.0));
    }

    /// <summary>Corners per incident to race at: the climb past the last whole number on the way, or what holds the wanted
    /// rating when that's more, or when there's none to cross.</summary>
    [Theory]
    [InlineData("A 2.85", 3.0, 63.69)]
    [InlineData("A 3.00", 3.0, 48)]
    [InlineData("A 3.10", 3.0, 48)]
    [InlineData("A 2.85", 3.5, 70.5)] // holding 3.50 takes more than the climb past 3.00
    [InlineData("A 3.20", 3.5, 70.5)]
    [InlineData("A 0.80", 1.5, 33.5)] // no step under 1.00 on the chart
    public void TheCpiToRaceAt(string licString, double wanted, double cpi) =>
        Assert.Equal(cpi, SafetyRating.CpiToward(licString, wanted)!.Value, 2);

    /// <summary>The settings page's note: his licence and what the allowance goes by, official sessions only.</summary>
    [Fact]
    public void TheSettingsNoteKnowsHisLicence()
    {
        static SessionInfo Info(bool official, string lic) => new(new WeekendInfo(166, 1, IsOfficial: official, Turns: 11), [],
            [new DriverEntry(0, "Me", UserId: 1, LicString: lic)], DriverCarIdx: 0);
        var now = Soma.App.LicenceNow.From(Info(true, "A 2.85"), 3.0);
        Assert.NotNull(now);
        Assert.Equal(("A 2.85", true, 48.0), (now.Text, now.Climbing, now.Holds));
        Assert.Equal(63.69, now.Cpi, 2);
        Assert.Equal(5.79, now.LapsPerIncident!.Value, 2);
        Assert.False(Soma.App.LicenceNow.From(Info(true, "A 3.10"), 3.0)!.Climbing);
        Assert.Null(Soma.App.LicenceNow.From(Info(false, "R 0.01"), 3.0));
        Assert.Null(Soma.App.LicenceNow.From(Info(true, ""), 3.0));
    }

    /// <summary>The desired rating in his licence's class: B 1.47 wanting 4.00 is the chart's B 4.00.</summary>
    [Fact]
    public void DesiredRatingKeepsHisClass() =>
        Assert.Equal(SafetyRating.RequiredCpi(3, 4.0), SafetyRating.RequiredCpi("B 1.47", 4.0));

    /// <summary>His words (12-23).</summary>
    [Theory]
    [InlineData(1, 1, 5, "Off track, you're at 1x, 5x left")]
    [InlineData(2, 6, 0, "Loss of control, you're at 6x, allowance used, keep it clean")]
    [InlineData(4, 10, -4, "Contact, you're at 10x, 4 over your allowance, keep it clean")]
    public void AnIncidentSaysWhatsLeftOfTheAllowance(int added, int total, int left, string said) =>
        Assert.Equal(said, new IncidentFact(added, total, null, null, left).ToSpeech());

    [Fact]
    public void TheAllowanceOnTheGrid() => Assert.Equal("Incident allowance, 6x", new IncidentAllowanceFact(6).ToSpeech());

    /// <summary>12-23's Oschersleben official race (this PC only). In the car on the grid at 46.1 s, iRacing's time left is
    /// the gridding countdown (73 s); the race is 720 s. His lap this event: qualifying's 93.48. 720 ÷ 93.48 = 7.7, so 7 + 1
    /// (the finish rule) = 8 laps; × 14 turns ÷ 43.9 (from B 1.47 up past his default 3.00) = 2.55: "Incident allowance, 2x". No P1 on the
    /// grid, so the leader's estimate is empty there. Qualifying's incidents stay as they were (official races only).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void OscherslebenAllowanceOnTheGrid()
    {
        if (!Recordings.Full().TryGetValue("20261223-101650", out string? dir))
        {
            return; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        var said = new List<string>();
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.Where(f => f is IncidentFact or IncidentAllowanceFact)
                .Select(f => $"S{frame.SessionNum} {frame.SessionTime:F1} {f.ToSpeech()}"));
        }
        Assert.Equal([
            "S1 369.0 Off track, you're at 1x",
            "S1 384.2 Loss of control, you're at 3x",
            "S2 46.1 Incident allowance, 2x",
        ], said);
    }

    /// <summary>12-18 (his, in qualifying): an off track there is said too.</summary>
    [Fact]
    public void QualifyingSaysTheCount() =>
        Assert.Equal("Off track, you're at 3x", new IncidentFact(1, 3, null, null).ToSpeech());

    [Fact]
    public void LapWithAnIncidentIsNotClean()
    {
        var watch = new IncidentWatch();
        watch.Update(Race(0, 100, crossing: true));
        watch.Update(Race(0, 190, crossing: true));
        Assert.True(watch.LastLapClean);
        watch.Update(Race(2, 230));
        watch.Update(Race(2, 280, crossing: true));
        Assert.False(watch.LastLapClean);
        watch.Update(Race(2, 370, crossing: true));
        Assert.True(watch.LastLapClean);
    }
}
