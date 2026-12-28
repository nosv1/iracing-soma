namespace Soma.Tests;

/// <summary>"Wait" / "Safe to rejoin" (Chris, 12-13): the spotter, while he's stopped or slow on track after his own
/// off, spin or incident (the out lap too, 12-27), from clips rendered ahead.</summary>
public class RejoinTests
{
    /// <summary>snmp_spin: 12-13 Southern National race, 412-472 s. Contact with car 11 at 444 s spun him on the track
    /// (P4, never off it); stopped facing backwards, turned round in reverse from 460 s, pulled forward at 463.5 s, back
    /// up to speed about 469 s. Gaps on iRacing's reference lap (15.74 s). At 448 s the first gap of 4 s or more was
    /// after car 11, stopped just up the road (a lap away, so its time held at 15 s), until it got going; from 451 s none
    /// was, so the biggest (2 s, after the car then P5) counted down to the 5 s that opened at 462.1 s. He went at
    /// 463.5 s: quiet from there (before this rule: "Wait" at 463.7 s as he pulled away). 12-23: nothing until he can decide
    /// (stopped at 445.4 s; it was 443.9 s, still spinning), and at 447.5 s car 11, stopped just up the road, reads a lap away. 12-15: "Safe" needs 6 s, so the 5.6 s opening he took isn't called.</summary>
    [Fact]
    public void TheSpinAtSouthernNational()
    {
        List<string> said = [.. Said("snmp_spin").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")];

        Assert.Equal([
            "445.4 Wait, After P6, 2 seconds, 4 second gap",
            "447.5 Wait, 15 seconds",
            "447.7 Wait, After P10, 15 seconds, 4 second gap",
            "449.8 Wait, 15 seconds",
            "451.1 Wait, After P5, 12 seconds, 2 second gap",
            "453.2 Wait, 9 seconds",
            "455.3 Wait, 7 seconds",
            "457.4 Wait, 5 seconds",
            "459.5 Wait, 3 seconds",
            "461.6 Wait, 1 second",
        ], said);
    }

    /// <summary>glen_stale_estimate: 12-14, an AI race at the Glen, 380-415 s, racing through the Inner Loop at 100-155
    /// kph. Live, Soma reads iRacing at 60 Hz; at 410.07 s his estimated lap time hadn't moved for a frame or two, so read
    /// frame to frame his pace was 0, "stopped", and the spotter said "Wait, After P10, 5 seconds" at speed (his flag).
    /// The recording is 10 Hz, so the two stale frames are put back: nothing to say.</summary>
    [Fact]
    public void AStaleEstimateAtSpeedIsNotAStop()
    {
        var frames = new List<Frame>();
        foreach (Frame frame in Recordings.Loader("glen_stale_estimate").Frames())
        {
            frames.Add(frame);
            if (frame.SessionTime is > 409.95 and < 410.05)
            {
                frames.Add(frame with { SessionTime = frame.SessionTime + 0.033, SessionTick = frame.SessionTick + 2 });
                frames.Add(frame with { SessionTime = frame.SessionTime + 0.067, SessionTick = frame.SessionTick + 4 });
            }
        }
        Assert.Empty(SaidIn(frames));
    }

    /// <summary>glen_estimate_steps_back: the 12-20 IMSA race at the Glen, driving normally at 102 kph at 1051.4 s. iRacing's
    /// estimated lap time stepped back 0.02 s between two frames while he drove on (its table, not his car), read as slow,
    /// and the spotter said "Wait" (his: "twice I got a wait call for my normal driving"); again at 1531.4 s.</summary>
    [Fact]
    public void AnEstimateSteppingBackAtSpeedIsNotAStop()
    {
        List<Frame> frames = Recordings.Frames("glen_estimate_steps_back");
        Assert.Contains(frames.Zip(frames.Skip(1)), p => Est(p.Second) < Est(p.First) && Dist(p.Second) > Dist(p.First)); // the step is in there
        Assert.Empty(SaidIn(frames));

        static double Est(Frame f) => f.CarIdxEstTime[f.PlayerCarIdx];
        static double Dist(Frame f) => f.CarIdxLapDistPct[f.PlayerCarIdx];
    }

    /// <summary>glen_spin: the 12-15 league race, spun at 4810 s and turning round until 4819 s. Live it said "Safe to
    /// rejoin" at 4811.7 s with P10 5.4 s back and took it back at 4813.3 s; again at 4818.2 and 4819.2 s (P12, 4.9 s).
    /// No gap of 6 s came before he went, so it's never "Safe".</summary>
    [Fact]
    public void SafeIsNotTakenBackASecondLater()
    {
        List<string> said = [.. Said("glen_spin").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")];
        Assert.NotEmpty(said);
        Assert.DoesNotContain(said, s => s.Contains(RejoinPhrases.Safe, StringComparison.Ordinal));
    }

    /// <summary>The GTP leader was "After P1" at 4819.2 s: only his own class's cars are named by place.</summary>
    [Fact]
    public void AnotherClassHasNoPlace() =>
        Assert.DoesNotContain(Said("glen_spin"), s => s.Fact.ToSpeech().Contains("After P1,", StringComparison.Ordinal));

    /// <summary>glen_run_wide: the 12-15 league race, off at 3121 s, slowest 84 kph at 3123.2 s, never stopped. Live "Wait"
    /// came 6 times, to 3131.3 s and 195 kph. Quiet once he's driving on; since 12-23 quiet throughout (never under 50 kph,
    /// so never a moment to decide).</summary>
    [Fact]
    public void DrivingOnWithoutStoppingIsQuiet() => Assert.Empty(Said("glen_run_wide"));

    [Fact]
    public void EveryPhraseHasAClip()
    {
        string[] all = [.. RejoinPhrases.All()];
        Assert.Equal(all.Length, all.Distinct().Count());
        Assert.Contains("After P5", all);
        Assert.Contains("14 seconds", all);
        Assert.Contains("1 second", all);
        Assert.Contains("2 second gap", all);
        Assert.Equal("Wait, After P5, 14 seconds", new RejoinFact([RejoinPhrases.Wait, RejoinPhrases.After(5), RejoinPhrases.Seconds(14)]).ToSpeech());
    }

    /// <summary>glen_wreck_ahead: the BWRL Glen race 12-15, lap 1, 390-415 s. Two GT3s stopped in the esses; he braked on track
    /// from 213 to 20 kph to miss them, no incident, never off, the car straight (yaw under 0.35 rad/s), and the spotter said
    /// "Wait, 7 seconds" at 401.4 s (backlog Bugs: "only watch when he's the one in trouble"). Nothing to say.</summary>
    [Fact]
    public void BrakingForAWreckAheadIsNoRejoin() => Assert.Empty(Said("glen_wreck_ahead"));

    /// <summary>practice_spin: 12-23 Oschersleben practice (FF1600), 2640 s to the end. Off at turn 8 (incident 1 at
    /// 2659.8 s), then a spin off the track (incident 2 at 2662.0 s, yaw to 2.4 rad/s, down to 6 m/s); a car on a hot lap
    /// 3 to 5 s behind ("Hot lap behind, 3 seconds"). Practice had no rejoin watch (races only): nothing was said. His
    /// call, 12-23: every session, "just in case I want to rejoin without going to the pits". Worked from iRacing's
    /// estimated times at 2661.9 s: him 72.0; P8 66.2 (5.8 s back), P12 61.6 (10.4 s), the next over a minute back. P8 to
    /// P12 is 4.6 s, under the 6 s clear gap; the first that big opens after P12. At 2663.9 s: 72.3 against 63.5, 8.8 s.
    /// He reset to the pits at 2665.7 s: nothing more. Said from 2662.3 s, off the track and under 50 kph (12-23).</summary>
    [Fact]
    public void ASpinInPracticeSaysWait()
    {
        List<string> said = [.. Said("practice_spin").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")];

        Assert.Equal([
            "2662.3 Wait, After P12, 10 seconds",
            "2664.3 Wait, 8 seconds",
        ], said);
    }

    /// <summary>ring_out_lap_off: practice at the Red Bull Ring, 12-09, 110-132 s. Off on his out lap at 127 s, 38 kph, everyone on their
    /// first lap and so without a place: on iRacing's clock one car 0.8 s back, one 3.1, the next 9.3. It said "Safe to rejoin". At
    /// 129.3 s the last two are 5.9 s apart, under the 6 s he needs, so the gap is after the last.</summary>
    [Fact]
    public void ItIsntSafeWithCarsOnTheirFirstLapComing()
    {
        List<string> said = [.. Said("ring_out_lap_off").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")];

        Assert.Equal(["127.2 Wait, 3 seconds", "129.2 Wait, 2 seconds", "129.3 Wait, 8 seconds"], said);
    }

    /// <summary>glen_practice_spin: the Glen practice of 12-20, 1338-1360 s; he spun at 1355 s and stood on the track. On iRacing's clock at
    /// 1356.5 s the cars coming were 1.6, 4.9, 8.1 and 9.6 s back, the next over 6 s after those. The last of them (car 11) had no timed
    /// lap, so Soma didn't know it was there: "Wait, 8 seconds", for a gap that car was driving in.</summary>
    [Fact]
    public void ACarWithNoTimedLapIsComingToo()
    {
        List<string> said = [.. Said("glen_practice_spin").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")];

        Assert.Equal(["1356.5 Wait, 10 seconds"], said); // and he reset to the pits before the next
    }

    /// <summary>The same moment with every place taken away and only that car left on the road: 9.6 s is safe, 4 s isn't.</summary>
    [Theory]
    [InlineData(0, "Safe to rejoin")]
    [InlineData(6, "Wait, 4 seconds")]
    public void SafeKnowsACarWithNoTimedLap(double closerS, string first)
    {
        const int Unplaced = 11;
        IEnumerable<Frame> frames = Recordings.Frames("glen_practice_spin").Select(f => f with
        {
            CarIdxPosition = [.. f.CarIdxPosition.Select(_ => 0)],
            CarIdxTrackSurface = [.. f.CarIdxTrackSurface.Select((s, i) => i == f.PlayerCarIdx || i == Unplaced ? s : (int)TrackSurface.NotInWorld)],
            CarIdxEstTime = [.. f.CarIdxEstTime.Select((s, i) => i == Unplaced ? s + closerS : s)],
        });
        Assert.Equal(first, SaidIn(frames)[0].Fact.ToSpeech());
    }

    /// <summary>glen_quali_slide: 12-15 BWRL Glen qualifying (Merc GT3), 150-175 s. Braking from 55 m/s at 0.84 of the lap,
    /// the car stepped out: yaw 1.13 rad/s at 164.3 s (over the 1.0 spin mark), 56° sideways at 165.3 s and 31 m/s; he
    /// caught it, then ran off the track at 168.3 s at 32 kph and rolled back on at 170.4 s. With qualifying watched (12-23)
    /// it first said "Safe to rejoin" at 165.8 s, mid-slide at 98 kph. His rule, 12-23: "I need to hear wait when I can
    /// finally decide": under 50 kph, and stopped or off the track. So once, as he goes off at 32 kph.</summary>
    [Fact]
    public void ASlideIsSaidOnlyOnceHeCanDecide() =>
        Assert.Equal(["168.1 Safe to rejoin"], [.. Said("glen_quali_slide").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")]);

    /// <summary>glen_spin_pit_entry: 12-20 IMSA Glen race (Merc GT3), 9815-9850 s. Just before pit entry the car stepped
    /// out at 108 kph (yaw -1.2 rad/s at 9832.0 s, 65° of slip), slid into the pit-entry lane (iRacing's surface
    /// "approaching pits" from 9833.0 s) and stopped there at 9835 s; back on the track at 9842 s. The watch counted only
    /// on or off track, so it ended in the pit-entry lane: nothing said while he sat there.</summary>
    [Fact]
    public void ASpinIntoThePitEntryLaneIsWatched()
    {
        List<(double Time, EventFact Fact)> said = Said("glen_spin_pit_entry");

        Assert.Contains(said, s => s.Time is > 9833 and < 9842);
    }

    /// <summary>road_america_out_lap_spin: 12-27 Road America 180 min race (Merc GT3), 2630-2690 s. Off pit road at 2644 s
    /// after the lap-18 repair, on cold tyres; spun at turn 1 (yaw to -1.27 rad/s at 2654 s, incidents 10 to 12 at 2655 s),
    /// stopped off the track 2659 to 2667 s, back on at 2672 s, with cars lapping him (Fonseca Correa 1 s back at 2668.7 s).
    /// Nothing was said: the watch armed only after a second at 0.9 of a normal pace, and pit road disarmed it; the out lap
    /// reached 0.85. His rule, 12-27: "if I'm on track I need to be aware of other drivers". On iRacing's clock at 2658.7 s
    /// (stopped, 8 kph) six cars were coming, 0.6 to 9.0 s back, none 6 s apart; the next after P25 (9.0 s) was 19 s back.
    /// He pulled away at about 2667 s, as P25 went by.</summary>
    [Fact]
    public void ASpinOnTheOutLapSaysWait()
    {
        List<string> said = [.. Said("road_america_out_lap_spin").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")];

        Assert.Equal([
            "2658.7 Wait, After P25, 9 seconds",
            "2660.7 Wait, 7 seconds",
            "2662.7 Wait, 5 seconds",
            "2664.7 Wait, 3 seconds",
            "2666.7 Wait, 1 second",
        ], said);
    }

    private static List<(double Time, EventFact Fact)> Said(string fixture) => SaidIn(Recordings.Loader(fixture).Frames());

    private static List<(double Time, EventFact Fact)> SaidIn(IEnumerable<Frame> frames)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<(double, EventFact)>();
        foreach (Frame frame in frames)
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.Where(f => f is RejoinFact).Select(f => (frame.SessionTime, f)));
        }
        return said;
    }
}
