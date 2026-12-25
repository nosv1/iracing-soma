namespace Soma.Tests;

/// <summary>When to leave the box in timed qualifying (his sheet, 12-14). The BWRL Glen on 12-15: a 20 minute session
/// (Minutes is the session's, his reading) split by class, GT3 first, so his window ends with 10:00 on the clock; 6
/// laps at 1:42.6, pit drive-through 29 s, 10 s buffer.</summary>
public class QualiExitTests
{
    private static readonly QualiExitCosts Glen = new(102.6, 29, 10);

    /// <summary>League (a lap started before the flag finishes): leave by 10:00 + 5 laps + 29 s + 10 s = 19:12; from
    /// 10:00 + 6 laps + 29 s = 20:45, so from the window's start (20:00).</summary>
    [Fact]
    public void LeagueLeavesByTheLastLapsStart()
    {
        var ask = new QualiAsk(new RaceLength(null, 20), LastLapFinishes: true, WindowEndS: 600);
        QualiExitPlan p = Briefing.QualiExit(ask, new QualiPlan(6, 6, 0), Glen)!;
        Assert.Equal(600 + (5 * 102.6) + 29 + 10, p.ByS, 6);
        Assert.Equal(600 + (6 * 102.6) + 29, p.FromS, 6);
        Assert.Equal(1200, p.StartS, 6);
    }

    /// <summary>Official (the flag ends it): every lap run finishes before the flag, so 5 laps need as long as 6 do above.</summary>
    [Fact]
    public void OfficialLeavesByTheLastLapsFinish()
    {
        var ask = new QualiAsk(new RaceLength(null, 20), LastLapFinishes: false, WindowEndS: 600);
        QualiExitPlan p = Briefing.QualiExit(ask, new QualiPlan(5, 5, 0), Glen)!;
        Assert.Equal(600 + (5 * 102.6) + 29 + 10, p.ByS, 6);
        Assert.Equal(600 + (6 * 102.6) + 29, p.FromS, 6);
    }

    [Fact]
    public void LoneQualifyingHasNoClock() =>
        Assert.Null(Briefing.QualiExit(new QualiAsk(new RaceLength(2, null)), new QualiPlan(3, 3, 0), Glen));

    private static Session Waiting(double remain, bool inCar = false, SessionType type = SessionType.OpenQualify)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.SessionType = type;
        session.SessionTimeRemain = remain;
        session.SessionTimeTotal = 1200;
        session.PlayerInCar = inCar;
        return session;
    }

    private static List<string> Said(QualiExitWatch watch, params Session[] frames) =>
        [.. frames.Select(watch.Update).OfType<QualiExitFact>().Select(f => f.ToSpeech())];

    /// <summary>In the garage, counting down to 19:12 (1152 s left) at 60, 30 and 10 s, then go.</summary>
    [Fact]
    public void CountsDownToLeaveBy()
    {
        var watch = new QualiExitWatch { LeaveByS = 1152 };
        Assert.Equal(["Leave your box in 60 seconds", "30", "10", "Go now"],
            Said(watch, Waiting(1215), Waiting(1211.5), Waiting(1181), Waiting(1170), Waiting(1161), Waiting(1151.9), Waiting(1140)));
    }

    /// <summary>Out on track, or not in qualifying, or no plan: nothing.</summary>
    [Fact]
    public void QuietOnTrackInARaceOrWithoutAPlan()
    {
        Assert.Empty(Said(new QualiExitWatch { LeaveByS = 1152 }, Waiting(1215, inCar: true), Waiting(1150, inCar: true)));
        Assert.Empty(Said(new QualiExitWatch { LeaveByS = 1152 }, Waiting(1215, type: SessionType.Race), Waiting(1150, type: SessionType.Race)));
        Assert.Empty(Said(new QualiExitWatch(), Waiting(1215), Waiting(1150)));
    }

    /// <summary>Sitting in the box in the car counts as waiting.</summary>
    [Fact]
    public void InTheBoxCounts()
    {
        Session box = Waiting(1215, inCar: true), go = Waiting(1150, inCar: true);
        box.InPitStall = true;
        go.InPitStall = true;
        Assert.Equal(["Go now"], Said(new QualiExitWatch { LeaveByS = 1152 }, box, go));
    }
}
