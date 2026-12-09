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
            said.AddRange(packet.EventFacts.OfType<PitBoxFact>().Select(f => (frame.SessionTime, f.ToSpeech())));
        }
        Assert.Equal(["Box in 5", "3", "2", "1"], said.Select(s => s.Line));
        Assert.InRange(said[^1].Time, 265.0, 266.0); // "1" as he starts braking
    }
}
