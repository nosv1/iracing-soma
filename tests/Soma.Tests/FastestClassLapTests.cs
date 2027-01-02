namespace Soma.Tests;

/// <summary>The fastest class's race lap from qualifying (his, 01-01): the overall pole, 2 % slower.</summary>
public class FastestClassLapTests
{
    /// <summary>Motegi 12-29 (`20261229-190919`), open qualifying (session 1): the Porsche 963 GTP's 98.2961 is pole (class 4029), his
    /// Merc GT3 (class 4011) 108.961. 98.2961 × 1.02 = 100.262; the GTP top three ran 100.37 in the race.</summary>
    private static SessionInfo Motegi(IReadOnlyList<QualifiedEntry> grid, IReadOnlyList<ResultEntry>? qualiResults = null) =>
        new(new WeekendInfo(1, 2, TrackId: 195),
            [new SessionEntry(0, "Practice", "unlimited"), new SessionEntry(1, "Open Qualify", "unlimited", qualiResults), new SessionEntry(2, "Race", "unlimited")],
            [new DriverEntry(13, "Chris", UserId: 1, CarClassId: 4011, CarId: 156), new DriverEntry(23, "A", UserId: 2, CarClassId: 4029),
                new DriverEntry(0, "B", UserId: 3, CarClassId: 4029)],
            DriverCarIdx: 13)
        { Qualified = grid };

    [Fact]
    public void PoleTwoPercentSlower()
    {
        SessionInfo info = Motegi([new QualifiedEntry(23, 1, 1, 98.2961), new QualifiedEntry(0, 2, 2, 98.4604), new QualifiedEntry(13, 3, 1, 108.961)]);

        FastestClassLap lap = FastestClassLap.From(info, FastestClassLap.DefaultRacePercent)!;

        Assert.Equal(98.2961, lap.PoleS);
        Assert.Equal(100.262, lap.LapS, 3);
    }

    /// <summary>Before iRacing's qualifying list has times, the qualifying session's own results.</summary>
    [Fact]
    public void FromTheQualifyingSessionBeforeTheGrid()
    {
        SessionInfo info = Motegi([], [new ResultEntry(0, 1, 98.4604), new ResultEntry(13, 2, 108.961), new ResultEntry(23, 3)]);

        Assert.Equal(98.4604, FastestClassLap.From(info, 2)!.PoleS);
    }

    [Fact]
    public void NoneWithoutATimeOrWithOneClass()
    {
        Assert.Null(FastestClassLap.From(Motegi([new QualifiedEntry(23, 1, 1), new QualifiedEntry(13, 2, 1)]), 2));
        SessionInfo oneClass = Motegi([new QualifiedEntry(13, 1, 1, 108.961)]) with
        {
            Drivers = [new DriverEntry(13, "Chris", UserId: 1, CarClassId: 4011), new DriverEntry(5, "C", UserId: 4, CarClassId: 4011)],
        };
        Assert.Null(FastestClassLap.From(oneClass, 2));
        Assert.Null(FastestClassLap.From(null, 2));
        Assert.Null(FastestClassLap.From(Motegi([new QualifiedEntry(23, 1, 1, 98.2961)]), double.NaN));
    }
}
