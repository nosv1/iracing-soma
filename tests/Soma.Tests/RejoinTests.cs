namespace Soma.Tests;

/// <summary>"Wait" / "Safe to rejoin" (Chris, 12-13): the spotter, while he's stopped or slow after being up to
/// speed, from clips rendered ahead.</summary>
public class RejoinTests
{
    /// <summary>snmp_spin: 12-13 Southern National race, 412-472 s. Contact with car 11 at 444 s spun him on the track
    /// (P4, never off it); stopped facing backwards, turned round in reverse from 460 s, pulled forward at 463.5 s, back
    /// up to speed about 469 s. Gaps on iRacing's reference lap (15.74 s). At 448 s the first gap of 4 s or more was
    /// after car 11, stopped just up the road (a lap away, so its time held at 15 s), until it got going; from 451 s none
    /// was, so the biggest (2 s, after the car then P5) counted down to the 5 s that opened at 462.1 s. He went at
    /// 463.5 s: quiet from there (before this rule: "Wait" at 463.7 s as he pulled away). 12-15: "Safe" needs 6 s, so the 5.6 s opening he took isn't called.</summary>
    [Fact]
    public void TheSpinAtSouthernNational()
    {
        List<string> said = [.. Said("snmp_spin").Select(s => $"{s.Time:F1} {s.Fact.ToSpeech()}")];

        Assert.Equal([
            "443.9 Wait, After P6, 3 seconds, 4 second gap",
            "446.0 Wait, 1 second",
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
    /// came 6 times, to 3131.3 s and 195 kph. Quiet once he's driving on.</summary>
    [Fact]
    public void DrivingOnWithoutStoppingIsQuiet()
    {
        List<(double Time, EventFact Fact)> said = Said("glen_run_wide");
        Assert.NotEmpty(said);
        Assert.All(said, s => Assert.True(s.Time < 3124.5, $"{s.Time:F1} {s.Fact.ToSpeech()}"));
    }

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
