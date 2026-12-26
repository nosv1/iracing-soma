namespace Soma.Tests;

/// <summary>A hot lap closing on his out lap (Chris, 12-12). Practice. Player car 0 at half a lap, just out of the pits;
/// the hot car (1) laps in 90 s, so 0.01 lap behind him is 0.9 s: 0.07 is 6.3 s, 0.055 is 4.95 s, 0.03 is 2.7 s.</summary>
public class HotLapTests
{
    private static Car NewCar(int idx, double time, double lapDist, int laps, bool onPitRoad = false) =>
        new(idx, idx + 1, 0, time, TrackSurface.OnTrack, lapDist, laps) { OnPitRoad = onPitRoad };

    /// <summary>A car that was on pit road a moment ago this lap and is now on track.</summary>
    private static Car OutOfThePits(int idx, double time, double lapDist, int laps)
    {
        Car car = NewCar(idx, time - 0.2, lapDist - 0.001, laps);
        car.HandleFrame(NewCar(idx, time - 0.1, lapDist - 0.0005, laps, onPitRoad: true));
        car.HandleFrame(NewCar(idx, time, lapDist, laps));
        return car;
    }

    private static Session At(double time, double hotBehindLaps, bool meOnOutLap = true, bool hotOnOutLap = false,
        SessionType type = SessionType.Practice)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        session.SessionTime = time;
        session.Cars[0] = meOnOutLap ? OutOfThePits(0, time, 0.5, 3) : NewCar(0, time, 0.5, 3);
        double hotDist = 0.5 - hotBehindLaps;
        Car hot = hotOnOutLap ? OutOfThePits(1, time, hotDist, 3) : NewCar(1, time, hotDist, 3);
        hot.Laps[0] = new Dictionary<int, Lap> { [3] = new Lap(1, 0, 3, 90.0, 0, 0) };
        session.Cars[1] = hot;
        return session;
    }

    private static List<string> Said(HotLapWatch watch, params Session[] frames) =>
        frames.Select(f => watch.Update(f)?.ToSpeech()).OfType<string>().ToList();

    [Fact]
    public void CountsTheHotLapIn() =>
        Assert.Equal(["Hot lap behind, 5 seconds", "3 seconds", "1 second"],
            Said(new HotLapWatch(), At(0, 0.07), At(1, 0.055), At(2, 0.03), At(3, 0.01)));

    /// <summary>Out of the pits with it already 2.7 s back: said at once, at the 3 s mark.</summary>
    [Fact]
    public void AlreadyCloseIsSaidAtOnce() =>
        Assert.Equal(["Hot lap behind, 3 seconds", "1 second"], Said(new HotLapWatch(), At(0, 0.03), At(1, 0.02), At(2, 0.01)));

    /// <summary>Counted in late in practice, then again in qualifying, where the session clock starts over: the 60 s of quiet don't carry (12-25).</summary>
    [Fact]
    public void CountedInPracticeIsNoQuietInQualifying()
    {
        var watch = new HotLapWatch();
        Assert.NotNull(watch.Update(At(1500, 0.03)));
        Session garage = At(1, 0.03, meOnOutLap: false, type: SessionType.OpenQualify), qualifying = At(100, 0.03, type: SessionType.OpenQualify);
        (garage.SubSessionId, qualifying.SubSessionId) = (1, 1);
        Assert.Null(watch.Update(garage));
        Assert.Equal("Hot lap behind, 3 seconds", watch.Update(qualifying)?.ToSpeech());
    }

    [Fact]
    public void QuietOnHisHotLap() =>
        Assert.Empty(Said(new HotLapWatch(), At(0, 0.07, meOnOutLap: false), At(1, 0.03, meOnOutLap: false)));

    [Fact]
    public void ACarOnItsOutLapIsNotAHotLap() =>
        Assert.Empty(Said(new HotLapWatch(), At(0, 0.07, hotOnOutLap: true), At(1, 0.03, hotOnOutLap: true)));

    [Fact]
    public void NotInARace() =>
        Assert.Empty(Said(new HotLapWatch(), At(0, 0.07, type: SessionType.Race), At(1, 0.03, type: SessionType.Race)));

    /// <summary>12-08 (20261208-174230), after a server switch: three cars from the old server, missing from every frame,
    /// sat frozen on track; he drove past each and was told "Hot lap behind, 1 second". A car not in this frame isn't there.</summary>
    [Fact]
    public void ACarMissingFromTheFrameIsNotThere()
    {
        Session session = At(100, 0.07);
        session.Cars[1] = NewCar(1, 40, 0.5 - 0.005, 3); // last seen at 40 s, now just behind him as he drives by
        session.Cars[1].Laps[0] = new Dictionary<int, Lap> { [3] = new Lap(1, 0, 3, 90.0, 0, 0) };
        Assert.Null(new HotLapWatch().Update(session));
    }

    /// <summary>12-25, Talladega (20261225-111653): disqualified on his out lap in lone qualifying at 92 s, out of the world from
    /// 94 s. With no position yet, iRacing's frames had no car of his, so his last place stayed, still on an out lap, and at
    /// 285 s a truck going past it was "Hot lap behind, 5 seconds", 3, 1. His flag.</summary>
    [Fact]
    public void NotOnceHeIsDisqualified()
    {
        var watch = new HotLapWatch();
        var said = new List<string>();
        Session? session = null;
        foreach (Frame frame in Recordings.Frames("quali_disqualified"))
        {
            session = Handler.OnFrame(session, frame, null).Session;
            // As open qualifying, where the others are on his track: only his own absence keeps it quiet.
            session.SessionType = SessionType.OpenQualify;
            if (watch.Update(session)?.ToSpeech() is { } line)
            {
                said.Add(line);
            }
        }
        Assert.Empty(said);
        Assert.Equal(TrackSurface.NotInWorld, session!.PlayerCar!.TrackSurface);
    }

    /// <summary>Lone qualifying: the others aren't on his track.</summary>
    [Fact]
    public void NotInLoneQualifying() =>
        Assert.Empty(Said(new HotLapWatch(), At(0, 0.07, type: SessionType.LoneQualify), At(1, 0.03, type: SessionType.LoneQualify)));

    [Fact]
    public void OutLapEndsAtTheLine()
    {
        Car me = OutOfThePits(0, 10, 0.98, 3);
        Assert.True(me.OnOutLap);
        me.HandleFrame(NewCar(0, 10.5, 0.01, 4));
        Assert.False(me.OnOutLap);
    }
}
