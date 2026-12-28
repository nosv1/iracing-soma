namespace Soma.Tests;

/// <summary>The caution's two moments (<see cref="CautionClock"/>, his 12-09 after Pocono): his first crossing behind the pace car,
/// and his first after a whole lap with the pits open; and whether he has pitted in it. 12-28, from the mutation run (20%
/// caught): only the golden transcripts ran it. The Pocono caution itself, then each edge on a session set by hand. Stryker on
/// the file after: 24 of 24 (100%).</summary>
public class CautionClockTests
{
    /// <summary>pocono_caution: 12-09 ARCA race at Pocono, 600-975 s, 2 frames a second. Caution 613.7 s, his first line 632.9,
    /// pits open 705.7, he pitted 726.6 to 761.9, his first line after a whole lap with them open 852.1, green 964.6 (the
    /// times CautionClock was built on).</summary>
    [Fact]
    public void ThePoconoCautionsMoments()
    {
        var clock = new CautionClock();
        var moments = new List<string>();
        double? pittedAt = null;
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        foreach (Frame frame in Recordings.Loader("pocono_caution").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
            if (clock.Update(session) is { } moment)
            {
                moments.Add($"{frame.SessionTime:F0} {moment}");
            }
            pittedAt ??= clock.PittedThisCaution ? frame.SessionTime : null;
        }

        Assert.Equal(["633 FirstLine", "852 AfterPits"], moments);
        Assert.InRange(pittedAt ?? 0, 726, 728);
        Assert.False(clock.PittedThisCaution); // green: the caution is over
    }

    /// <summary>One frame: the time, whether a caution is out, whether the pits are open, whether he's on pit road, whether
    /// he crossed the line.</summary>
    private sealed record Tick(double Time, bool Caution = true, bool PitsOpen = false, bool OnPitRoad = false, bool Crossed = false);

    private static Session At(Tick tick, SessionType type = SessionType.Race)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        (session.SessionTime, session.UnderCaution, session.PitsOpen, session.PlayerOnPitRoad) =
            (tick.Time, tick.Caution, tick.PitsOpen, tick.OnPitRoad);
        var me = new Car(0, 9, 0, tick.Time, TrackSurface.OnTrack, 0.5, 5);
        if (tick.Crossed)
        {
            me.Events.Add(CarEvent.NewLap);
        }
        session.Cars[0] = me;
        return session;
    }

    private static List<string> Said(CautionClock clock, params Tick[] ticks) =>
        [.. ticks.Select(t => clock.Update(At(t)) is { } m ? $"{t.Time:F0} {m}" : null).OfType<string>()];

    [Fact]
    public void TheFirstLineIsHisFirstCrossingOnly() =>
        Assert.Equal(["20 FirstLine"], Said(new CautionClock(), new Tick(10), new Tick(20, Crossed: true), new Tick(80, Crossed: true)));

    /// <summary>Pits open at 100 s. The lap from 90 s started before they opened: not yet. The lap from 150 s: whoever was stopping
    /// has. Once.</summary>
    [Fact]
    public void AfterThePitsIsAWholeLapWithThemOpen() =>
        Assert.Equal(["90 FirstLine", "210 AfterPits"], Said(new CautionClock(),
            new Tick(90, Crossed: true), new Tick(100, PitsOpen: true), new Tick(150, PitsOpen: true, Crossed: true),
            new Tick(210, PitsOpen: true, Crossed: true), new Tick(270, PitsOpen: true, Crossed: true)));

    /// <summary>Pits open at 100 s, closed at 120, open again at 130: the whole lap counts from 130.</summary>
    [Fact]
    public void PitsClosingAgainStartsTheLapOver() =>
        Assert.Equal(["90 FirstLine", "270 AfterPits"], Said(new CautionClock(),
            new Tick(90, Crossed: true), new Tick(100, PitsOpen: true), new Tick(110, PitsOpen: true, Crossed: true),
            new Tick(120), new Tick(130, PitsOpen: true), new Tick(170, PitsOpen: true, Crossed: true),
            new Tick(270, PitsOpen: true, Crossed: true)));

    /// <summary>Opening the pits doesn't move their time: the lap from 110 s started after the 100 s they opened.</summary>
    [Fact]
    public void ThePitsOpenTimeStaysPut() =>
        Assert.Equal(["90 FirstLine", "170 AfterPits"], Said(new CautionClock(),
            new Tick(90, Crossed: true), new Tick(100, PitsOpen: true), new Tick(110, PitsOpen: true, Crossed: true),
            new Tick(140, PitsOpen: true), new Tick(170, PitsOpen: true, Crossed: true)));

    /// <summary>The pits open on the frame he crosses the line: that lap is a whole one with them open.</summary>
    [Fact]
    public void ALapFromTheMomentThePitsOpenCounts() =>
        Assert.Equal(["40 FirstLine", "160 AfterPits"], Said(new CautionClock(),
            new Tick(40, Crossed: true), new Tick(100, PitsOpen: true, Crossed: true), new Tick(160, PitsOpen: true, Crossed: true)));

    /// <summary>The next caution has its own moments.</summary>
    [Fact]
    public void EachCautionStartsAgain() =>
        Assert.Equal(["20 FirstLine", "300 FirstLine"], Said(new CautionClock(),
            new Tick(20, Crossed: true), new Tick(200, Caution: false, Crossed: true), new Tick(300, Crossed: true)));

    [Fact]
    public void NothingUnderGreenOrOutsideARace()
    {
        Assert.Empty(Said(new CautionClock(), new Tick(20, Caution: false, Crossed: true)));
        Assert.Null(new CautionClock().Update(At(new Tick(20, Crossed: true), SessionType.Practice)));
    }

    /// <summary>On pit road once in the caution is pitted in it, after he's left too; a new caution or the green clears it.</summary>
    [Fact]
    public void PittedThisCautionLastsTheCaution()
    {
        var clock = new CautionClock();
        _ = clock.Update(At(new Tick(10)));
        Assert.False(clock.PittedThisCaution);
        _ = clock.Update(At(new Tick(20, OnPitRoad: true)));
        Assert.True(clock.PittedThisCaution);
        _ = clock.Update(At(new Tick(21, OnPitRoad: true))); // a stop is many frames on pit road
        Assert.True(clock.PittedThisCaution);
        _ = clock.Update(At(new Tick(30)));
        Assert.True(clock.PittedThisCaution);
        _ = clock.Update(At(new Tick(40, Caution: false)));
        Assert.False(clock.PittedThisCaution);
        _ = clock.Update(At(new Tick(50, OnPitRoad: true)));
        _ = clock.Update(At(new Tick(60, Caution: false)));
        _ = clock.Update(At(new Tick(70)));
        Assert.False(clock.PittedThisCaution); // the next caution starts unpitted
    }

    [Fact]
    public void NoSessionIsAnError() => Assert.Throws<ArgumentNullException>(() => new CautionClock().Update(null!));
}
