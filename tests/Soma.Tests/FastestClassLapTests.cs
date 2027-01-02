namespace Soma.Tests;

/// <summary>The fastest class's race lap from the loaded session (his, 01-01): the latest best lap, 2 % slower.</summary>
public class FastestClassLapTests
{
    /// <summary>Motegi 12-29 (`20261229-190919`), open qualifying (session 1): the Porsche 963 GTP's 98.2961 is the best (class
    /// 4029), his Merc GT3 (class 4011) 108.961. 98.2961 × 1.02 = 100.262; the GTP top three ran 100.37 in the race.</summary>
    private static SessionInfo Motegi(IReadOnlyList<ResultEntry>? practice, IReadOnlyList<ResultEntry>? quali, IReadOnlyList<ResultEntry>? race = null) =>
        new(new WeekendInfo(1, 2, TrackId: 195),
            [new SessionEntry(0, "Practice", "unlimited", practice), new SessionEntry(1, "Open Qualify", "unlimited", quali), new SessionEntry(2, "Race", "unlimited", race)],
            [new DriverEntry(13, "Chris", UserId: 1, CarClassId: 4011, CarId: 156, CarClassName: "GT3 Class"),
                new DriverEntry(23, "A", UserId: 2, CarClassId: 4029, CarClassName: "GTP"), new DriverEntry(0, "B", UserId: 3, CarClassId: 4029, CarClassName: "GTP")],
            DriverCarIdx: 13);

    private static readonly ResultEntry[] Quali = [new(23, 1, 98.2961), new(0, 2, 98.4604), new(13, 3, 108.961)];

    [Fact]
    public void QualifyingsBestTwoPercentSlower()
    {
        FastestClassLap lap = FastestClassLap.From(Motegi([new(0, 1, 99.1)], Quali), FastestClassLap.DefaultRacePercent)!;

        Assert.Equal((98.2961, "GTP", "Open Qualify"), (lap.BestS, lap.ClassName, lap.Session));
        Assert.Equal(100.262, lap.LapS, 3);
    }

    /// <summary>The latest session with a time: practice's before qualifying, the race's once it has one.</summary>
    [Fact]
    public void TheLatestSessionsBest()
    {
        Assert.Equal((99.1, "Practice"), Of(Motegi([new(0, 1, 99.1), new(13, 2, 110.2)], [new(23, 1)])));
        Assert.Equal((98.2961, "Open Qualify"), Of(Motegi([new(0, 1, 99.1)], Quali, [new(23, 1), new(0, 2)])));
        Assert.Equal((99.7, "Race"), Of(Motegi([new(0, 1, 99.1)], Quali, [new(23, 1, 99.9), new(0, 2, 99.7)])));
    }

    /// <summary>No session with a time, but iRacing's qualifying list has them.</summary>
    [Fact]
    public void FromTheGridList()
    {
        SessionInfo info = Motegi(null, null) with { Qualified = [new QualifiedEntry(23, 1, 1, 98.2961), new QualifiedEntry(13, 2, 1, 108.961)] };

        Assert.Equal((98.2961, "Qualifying"), Of(info));
    }

    [Fact]
    public void NoneWithoutATimeOrWithOneClass()
    {
        Assert.Null(FastestClassLap.From(Motegi([new(0, 1)], [new(23, 1)]), 2));
        SessionInfo oneClass = Motegi(null, Quali) with
        {
            Drivers = [new DriverEntry(13, "Chris", UserId: 1, CarClassId: 4011), new DriverEntry(23, "C", UserId: 4, CarClassId: 4011)],
        };
        Assert.Null(FastestClassLap.From(oneClass, 2));
        Assert.Null(FastestClassLap.From(null, 2));
        Assert.Null(FastestClassLap.From(Motegi(null, Quali), double.NaN));
    }

    private static (double, string) Of(SessionInfo info) => FastestClassLap.From(info, 2) is { } l ? (l.BestS, l.Session) : (0, "");
}
