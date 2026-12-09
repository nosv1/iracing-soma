namespace Soma.Tests;

/// <summary>Rolling start (10-20 race): CarIdxLapCompleted goes -1 -> 0 with a pct wrap at the
/// green; that crossing is not a lap.</summary>
public class RaceStartTests
{
    [Fact]
    public void StartCrossingIsNotALap()
    {
        Session session = Recordings.Replay("rolling_start");
        Car player = session.PlayerCar!;
        Assert.Equal(155.83, player.Laps[player.SessionNum][1].EstimatedTimestamp, 0.01);
    }

    [Fact]
    public void FirstLapCountsAfterStart()
    {
        // The first lap in the session is lap 1 (0 -> 1 + wrap), never lap 0 (the start crossing).
        Session session = Recordings.Replay("rolling_start");
        foreach (Car car in session.Cars.Values)
        {
            if (car.Laps.TryGetValue(session.SessionNum, out var laps))
            {
                Assert.Equal(1, laps.Keys.Min());
            }
        }
    }

    [Fact]
    public void NoCaughtCallAfterFirstLap()
    {
        // Green, then one full lap: no CaughtFact (needs two full laps to compare).
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        foreach (Frame frame in Recordings.Loader("rolling_start").Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            Car? me = session.PlayerCar;
            bool onLapOneOrLess = me is null || !me.Laps.TryGetValue(session.SessionNum, out var laps) || laps.Count < 2;
            if (onLapOneOrLess)
            {
                Assert.DoesNotContain(packet.EventFacts, f => f is CaughtFact);
            }
        }
    }
}
