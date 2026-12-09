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
}
