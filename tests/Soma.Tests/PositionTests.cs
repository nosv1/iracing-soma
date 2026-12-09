namespace Soma.Tests;

/// <summary>
/// Race position is the order on track, worked out by Soma (Chris, 12-08): laps completed plus
/// distance into the lap. iRacing's CarIdxPosition lags passes by up to a few seconds after the
/// line (12-08 race 2: right at 11 of 24 crossings), so calls at the line named the wrong car.
/// </summary>
public class PositionTests
{
    /// <summary>position_lag: 12-08 race 2, lap 7 line crossing at 1084.38 s. iRacing said P16;
    /// on track he was P12, and the car iRacing called P15 was behind him.</summary>
    [Fact]
    public void PositionAtTheLineIsTheOrderOnTrack()
    {
        Session? session = null;
        Session? atCrossing = null;
        foreach (Frame frame in Recordings.Loader("position_lag").Frames())
        {
            session = Handler.DoStuff(session, frame, null).Session;
            if (session.PlayerCar is { NewLapDetected: true })
            {
                atCrossing = session;
                break;
            }
        }
        Assert.NotNull(atCrossing);
        Car me = atCrossing.PlayerCar!;
        Assert.Equal(12, me.Position);
        Car ahead = atCrossing.Cars[atCrossing.Positions[11]];
        Assert.True(Distance(ahead) > Distance(me), "P11 must be ahead on track");
        Car behind = atCrossing.Cars[atCrossing.Positions[13]];
        Assert.True(Distance(behind) < Distance(me), "P13 must be behind on track");
    }

    [Fact]
    public void PositionsAreOneToN()
    {
        Session session = Recordings.Replay("position_lag");
        Assert.Equal(Enumerable.Range(1, session.Positions.Count), session.Positions.Keys.Order());
    }

    /// <summary>12-08 race 1, 330.48 s: at his crossing iRacing gave his lap distance as -0.0
    /// (a hair below zero). That is on track, not iRacing's -1 for "no distance".</summary>
    [Fact]
    public void CarJustOverTheLineStaysInOrder()
    {
        var cars = new Dictionary<int, Car>
        {
            [0] = new(0, position: 2, sessionNum: 2, sessionTime: 330.48, TrackSurface.OnTrack, lapDist: 0.169, eventLapsCompleted: 4),
            [1] = new(1, position: 1, sessionNum: 2, sessionTime: 330.48, TrackSurface.OnTrack, lapDist: -0.00001, eventLapsCompleted: 4),
            [2] = new(2, position: 3, sessionNum: 2, sessionTime: 330.48, TrackSurface.OnTrack, lapDist: 0.873, eventLapsCompleted: 3),
            [3] = new(3, position: 4, sessionNum: 2, sessionTime: 330.48, TrackSurface.NotInWorld, lapDist: -1, eventLapsCompleted: -1),
        };
        Session.RankOnTrack(cars);
        Assert.Equal([1, 2, 3, 4], new[] { cars[0].Position, cars[1].Position, cars[2].Position, cars[3].Position });
    }

    private static double Distance(Car car) => car.EventLapsCompleted + car.LapDist;
}
