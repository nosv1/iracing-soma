namespace Soma.Tests;

/// <summary>Chris, 12-08: record who he races with; tell him on joining when he's raced them before.
/// Real YAML: position_lag (12-08 Spa race, mid-race, results so far).</summary>
public class RaceHistoryTests
{
    private static SessionInfo Spa => Recordings.Frames("position_lag")[0].Info;

    [Fact]
    public void TheRaceIsRecordedWithEveryoneButHim()
    {
        SessionInfo info = Spa;
        RaceRecord? race = RaceHistory.FromSessionInfo(info, "2026-12-08T19:03:49Z");
        Assert.NotNull(race);
        Assert.Equal(info.Weekend.SubSessionId, race.SubSessionId);
        Assert.Equal(info.Drivers.Count(d => d.IsRacer) - 1, race.Opponents.Count);
        Assert.DoesNotContain(race.Opponents, o => o.UserId == info.Me!.UserId);
        Assert.All(race.Opponents, o => Assert.True(o.UserId > 0));
        Assert.NotNull(race.MyPosition);
    }

    [Fact]
    public void FamiliarDriversAreTheOnesFromOtherRaces()
    {
        SessionInfo now = Spa;
        DriverEntry[] others = [.. now.Drivers.Where(d => d.IsRacer && d.CarIdx != now.DriverCarIdx).Take(2)];
        RaceOpponent Opp(DriverEntry d, int pos) => new(d.UserId, d.UserName, d.IRating, pos);
        RaceRecord[] history =
        [
            new(1, "2026-10-01T10:00:00Z", 1, "Oulton Park", 1, 5, [Opp(others[0], 3), Opp(others[1], 7), new(999999999, "Stranger", 1, 1)]),
            new(2, "2026-11-01T10:00:00Z", 2, "Lime Rock", 1, 2, [Opp(others[0], 4)]),
            new(now.Weekend.SubSessionId, "2026-12-08T19:00:00Z", 3, "Spa", 1, 9, [Opp(others[1], 1)]), // this event: not "before"
        ];
        List<FamiliarDriver> familiar = RaceHistory.Familiar(history, now);
        Assert.Equal(2, familiar.Count);
        Assert.Equal((others[0].UserId, 2, "Lime Rock", (int?)4, (int?)2),
            (familiar[0].UserId, familiar[0].Times, familiar[0].LastTrack, familiar[0].TheirLastPosition, familiar[0].MyLastPosition));
        Assert.Equal((others[1].UserId, 1), (familiar[1].UserId, familiar[1].Times));
    }

    [Fact]
    public void SpokenWithoutIRacingsNameDigits()
    {
        Assert.Equal("Ricardo Perez", RaceHistory.SpokenName("Ricardo Perez6"));
        FamiliarDriver D(string name, int times) => new(1, name, times, "Spa", 1, 2);
        Assert.Equal("You've raced Ricardo Perez before, twice", new FamiliarDriversFact([D("Ricardo Perez6", 2)]).ToSpeech());
        Assert.Equal("You've raced 4 of these drivers before: A 3 times, B twice, C once",
            new FamiliarDriversFact([D("A", 3), D("B", 2), D("C", 1), D("D", 1)]).ToSpeech());
    }
}
