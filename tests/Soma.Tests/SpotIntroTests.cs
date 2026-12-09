namespace Soma.Tests;

/// <summary>Where the spots are (Chris, 12-09): "Radio call 1/2" as he passes them on his first lap
/// of practice or qualifying; never in a race, never on the pit lane, once per session.</summary>
public class SpotIntroTests
{
    private static readonly TrackSpots Spots = new(0.0, 0.5);

    private static Session At(double lapDist, SessionType type = SessionType.Practice, TrackSurface surface = TrackSurface.OnTrack)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: type);
        session.PlayerInCar = true;
        session.Cars[0] = new Car(0, 1, 0, 0, surface, lapDist, 0);
        return session;
    }

    private static List<string> Said(SpotIntro intro, IEnumerable<double> dists, SessionType type = SessionType.Practice,
        TrackSurface surface = TrackSurface.OnTrack) =>
        dists.Select(d => intro.Update(At(d, type, surface), Spots)?.ToSpeech()).OfType<string>().ToList();

    private static readonly double[] OutLapAndMore = [0.7, 0.9, 0.02, 0.3, 0.55, 0.9, 0.05, 0.6];

    [Fact]
    public void FirstLapSaysEachSpotOnce() =>
        Assert.Equal(["Radio call 1", "Radio call 2"], Said(new SpotIntro(), OutLapAndMore));

    [Fact]
    public void NeverInARace() =>
        Assert.Empty(Said(new SpotIntro(), OutLapAndMore, SessionType.Race));

    [Fact]
    public void NotOnThePitLane() =>
        Assert.Empty(Said(new SpotIntro(), OutLapAndMore, surface: TrackSurface.ApproachingPits));

    /// <summary>out_lap_no_position: 12-09 South Boston practice, 104-145 s. Out of the pits, on
    /// track from 127.5 s; iRacing gives him no position until his first timed lap, so Soma had no
    /// car for him and both calls came two laps late. Halfway at ~130.8 s, the line at ~139.2 s.</summary>
    [Fact]
    public void OutLapWithNoPositionYet()
    {
        Session? session = null;
        var intro = new SpotIntro();
        var said = new List<(double Time, string Line)>();
        foreach (Frame frame in Recordings.Loader("out_lap_no_position").Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            if (intro.Update(session, Spots) is { } spot)
            {
                said.Add((frame.SessionTime, spot.ToSpeech()));
            }
        }
        Assert.Equal(["Radio call 2", "Radio call 1"], said.Select(s => s.Line));
        Assert.InRange(said[0].Time, 130, 132);
        Assert.InRange(said[1].Time, 138.5, 140);
    }
}
