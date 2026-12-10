namespace Soma.Tests;

/// <summary>Live gaps from iRacing's estimated times (12-09), on a 100 s reference lap.</summary>
public class GapTests
{
    private static Session WithLap()
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.Info = new SessionInfo(new WeekendInfo(0, 0), [], [], EstLapTimeS: 100);
        return session;
    }

    private static Car At(int idx, int lapsDone, double lapDist, double est) =>
        new(idx, 1, 0, 0, TrackSurface.OnTrack, lapDist, lapsDone) { EstTimeS = est };

    [Fact]
    public void SameLapIsTheEstimateDifference() =>
        Assert.Equal(4.0, Gaps.LiveS(WithLap(), At(1, 3, 0.55, 55), At(0, 3, 0.51, 51))!.Value, 6);

    [Fact]
    public void AheadJustOverTheLine() =>
        Assert.Equal(3.0, Gaps.LiveS(WithLap(), At(1, 4, 0.01, 1), At(0, 3, 0.98, 98))!.Value, 6);

    /// <summary>Side by side the estimates can cross: never a whole lap ("133.6 seconds").</summary>
    [Fact]
    public void SideBySideIsNotALap() =>
        Assert.Equal(0.0, Gaps.LiveS(WithLap(), At(1, 1, 0.6606, 87.68), At(0, 1, 0.6599, 87.84))!.Value, 6);

    [Fact]
    public void ALapUpAddsALap() =>
        Assert.Equal(104.0, Gaps.LiveS(WithLap(), At(1, 4, 0.55, 55), At(0, 3, 0.51, 51))!.Value, 6);

    /// <summary>Lap 1: one car still on lap -1 behind the line, one over it: no whole lap.</summary>
    [Fact]
    public void LapOneHasNoWholeLaps() =>
        Assert.Equal(2.0, Gaps.LiveS(WithLap(), At(1, 0, 0.01, 1), At(0, -1, 0.99, 99))!.Value, 6);
}
