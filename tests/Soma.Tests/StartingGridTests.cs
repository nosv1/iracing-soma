using System.Text.Json;
using Soma.App;

namespace Soma.Tests;

/// <summary>The grid in the briefing (his, 12-25). Places, names and ratings below are read off the recordings' YAML by hand; the
/// iRating numbers are <see cref="IRatingTests"/>' (the broadcast project's math).</summary>
public class StartingGridTests
{
    private const int Practice = 0, Quali = 1, Race = 2;

    private static StartingGrid Of(SessionInfo info, int sessionNum, params FamiliarDriver[] familiar) =>
        StartingGrid.From(info, sessionNum, familiar)!;

    /// <summary>Spa, 12-08: he starts P23 of 30 (139.7505), rated 1907; 6 drivers set no time and line up last.</summary>
    [Fact]
    public void SpaAsItLinedUp()
    {
        StartingGrid grid = Of(Recordings.Frames("position_lag")[0].Info, Race);

        Assert.Equal(GridOrder.Set, grid.Order);
        Assert.Equal(Enumerable.Range(1, 30), grid.Rows.Select(r => r.Place!.Value));
        Assert.Equal(("Trent Bueckman", 1837, 137.38), (grid.Rows[0].Name, grid.Rows[0].IRating, grid.Rows[0].QualiS));
        Assert.Equal((23, 139.7505), (Assert.Single(grid.Rows, r => r.Me).Place, grid.Rows[22].QualiS));
        Assert.Equal(6, grid.Rows.Count(r => r.QualiS is null));
        Assert.All(grid.Rows.TakeLast(6), r => Assert.Null(r.QualiS));
        Assert.Equal((23, null, 1907, 1893, 15, 15),
            (grid.MyPlace, grid.OverallPlace, grid.MyIRating, grid.StrengthOfField, grid.Expected, grid.IRatingLine));
    }

    /// <summary>Spa, read off the YAML: Trent on pole is 21st by iRating, 20 places ahead; he starts P23, ranked 15th, 8 behind;
    /// Nicolas starts where he's ranked, P7; the top rated, Chris Frank, starts P25.</summary>
    [Fact]
    public void RankAndPlacesAgainstIt()
    {
        StartingGrid grid = Of(Recordings.Frames("position_lag")[0].Info, Race);
        (int?, int?, string?) At(int place) => (grid.Rows[place - 1].Rank, grid.Rows[place - 1].AheadOfRank, grid.Rows[place - 1].Licence);
        Assert.Equal((21, 20, "B 3.17"), At(1));
        Assert.Equal((7, 0, "C 3.41"), At(7));
        Assert.Equal((15, -8, "B 3.29"), At(23));
        Assert.Equal((1, -24, "C 3.50"), At(25));
        Assert.Equal(grid.Expected, Assert.Single(grid.Rows, r => r.Me).Rank);
    }

    /// <summary>The Glen 12-15: ranked in his class of 38, not over all: he starts P27, ranked 30th.</summary>
    [Fact]
    public void RankIsInHisClass()
    {
        GridRow me = Assert.Single(Of(Recordings.Frames("glen_wreck_ahead")[0].Info, Race).Rows, r => r.Me);
        Assert.Equal((30, 3, "A 1.45"), (me.Rank, me.AheadOfRank, me.Licence));
    }

    /// <summary>Equal ratings share the better place; no rating, no rank; no place yet, nothing to compare.</summary>
    [Fact]
    public void RanksWithTiesAndGaps()
    {
        SessionInfo info = Three([new(2, 1, 1, 60.1), new(0, 2, 2, 60.5)]);
        StartingGrid tied = Of(info with { Drivers = [.. info.Drivers.Select(d => d with { IRating = d.IRating == 2000 ? 1500 : d.IRating })] }, Race);
        Assert.Equal([(3, 2), (1, -1), (1, null)], tied.Rows.Select(r => (r.Rank, r.AheadOfRank)));
        StartingGrid unrated = Of(info with { Drivers = [.. info.Drivers.Select(d => d with { IRating = d.CarIdx == 2 ? 0 : d.IRating })] }, Race);
        Assert.Equal([null, 2, 1], unrated.Rows.Select(r => r.Rank));
        Assert.All(Of(Three([]), Race).Rows, r => Assert.Null(r.AheadOfRank));
    }

    /// <summary>AI drivers have "R 0.00" and he has "R 0.01" there (the Glen AI race): nobody has a licence to show.</summary>
    [Fact]
    public void NoLicencesInAnAiRace()
    {
        StartingGrid grid = Of(Recordings.Frames("glen_stale_estimate")[0].Info, Race);
        Assert.NotEmpty(grid.Rows);
        Assert.All(grid.Rows, r => Assert.Null(r.Licence));
    }

    [Theory]
    [InlineData("A 2.85", "A 2.85")]
    [InlineData("P 4.99", "P 4.99")]
    [InlineData("R 0.00", null)]
    [InlineData("R 0.01", null)]
    [InlineData("X 2.00", null)]
    [InlineData("", null)]
    public void LicenceAsShown(string licString, string? shown) => Assert.Equal(shown, SafetyRating.Shown(licString));

    /// <summary>His change by finishing place: a win 95.2, last -96.2 (<see cref="IRatingTests"/>), plus down to the line's P15.</summary>
    [Fact]
    public void WhatEachFinishIsWorth()
    {
        IReadOnlyList<GridRow> rows = Of(Recordings.Frames("position_lag")[0].Info, Race).Rows;
        Assert.Equal(95.2098, rows[0].ChangeHere!.Value, 4);
        Assert.Equal(-96.1902, rows[29].ChangeHere!.Value, 4);
        Assert.Equal(15, rows.Count(r => r.ChangeHere > 0));
    }

    /// <summary>The Glen, 12-15, two classes: his has 38, P1 of it 18th over all; he starts P27 in class, 44th over all.</summary>
    [Fact]
    public void MulticlassIsHisClass()
    {
        StartingGrid grid = Of(Recordings.Frames("glen_wreck_ahead")[0].Info, Race);
        Assert.Equal(38, grid.Rows.Count);
        Assert.Equal(("Connor Burns", 1), (grid.Rows[0].Name, grid.Rows[0].Place));
        Assert.Equal((27, 44, 1788, 30), (grid.MyPlace, grid.OverallPlace, grid.MyIRating, grid.Expected));
    }

    /// <summary>Talladega, 12-25: qualifying open, 22 listed, nobody with a time yet: by iRating, no places.</summary>
    [Fact]
    public void NoOrderBeforeTheFirstTime()
    {
        SessionInfo info = Recordings.Frames("quali_disqualified")[0].Info;
        StartingGrid grid = Of(info, Quali);
        Assert.Equal(22, info.Qualified.Count);
        Assert.Equal(GridOrder.ByIRating, grid.Order);
        Assert.All(grid.Rows, r => Assert.Null(r.Place));
        Assert.Equal(grid.Rows.Select(r => r.IRating).OrderDescending(), grid.Rows.Select(r => r.IRating));
        Assert.Equal((null, 1596, 7, 11), (grid.MyPlace, grid.StrengthOfField, grid.Expected, grid.IRatingLine)); // as Soma said on joining
    }

    /// <summary>Him (1500) and two others; <paramref name="qualified"/> as iRacing lists them.</summary>
    private static SessionInfo Three(QualifiedEntry[] qualified, bool hasRace = true) => new(new WeekendInfo(1, 2),
        [
            new SessionEntry(Practice, "Practice", "unlimited"), new SessionEntry(Quali, "Open Qualify", "unlimited"),
            .. hasRace ? new[] { new SessionEntry(Race, "Race", "20") } : [],
        ],
        [
            new DriverEntry(0, "Chris", UserId: 1, IRating: 1500), new DriverEntry(1, "Ann Lee4", UserId: 2, IRating: 2000),
            new DriverEntry(2, "Bo Ray", UserId: 3, IRating: 1000), new DriverEntry(3, "Pace Car", IsPaceCar: true),
        ], DriverCarIdx: 0) { Qualified = qualified };

    /// <summary>Provisional while qualifying runs, the grid once the race session opens; the same list.</summary>
    [Fact]
    public void ProvisionalUntilTheRaceSession()
    {
        SessionInfo info = Three([new(2, 1, 1, 60.1), new(0, 2, 2, 60.5), new(1, 3, 3)]);
        Assert.Equal(GridOrder.Provisional, Of(info, Quali).Order);
        Assert.Equal(GridOrder.Set, Of(info, Race).Order);
        Assert.Equal(["Bo Ray", "Chris", "Ann Lee"], Of(info, Race).Rows.Select(r => r.Name));
    }

    /// <summary>Joined after qualifying: not on iRacing's list, so last, with no place.</summary>
    [Fact]
    public void ALateJoinerHasNoPlace()
    {
        StartingGrid grid = Of(Three([new(2, 1, 1, 60.1), new(0, 2, 2, 60.5)]), Race);
        Assert.Equal(("Ann Lee", null), (grid.Rows[2].Name, grid.Rows[2].Place));
    }

    /// <summary>Every driver without a time in the race session: iRacing's list is still how they line up.</summary>
    [Fact]
    public void NobodySetATime()
    {
        StartingGrid grid = Of(Three([new(1, 1, 1), new(2, 2, 2), new(0, 3, 3)]), Race);
        Assert.Equal((GridOrder.Set, 3), (grid.Order, grid.MyPlace));
    }

    /// <summary>A race with no qualifying in the event: iRacing never gives a list.</summary>
    [Fact]
    public void NoQualifyingIsByIRating()
    {
        StartingGrid grid = Of(Three([]), Race, new FamiliarDriver(2, "Ann Lee4", 3, "Spa", 1, 2));
        Assert.Equal(GridOrder.ByIRating, grid.Order);
        Assert.Equal(["Ann Lee", "Chris", "Bo Ray"], grid.Rows.Select(r => r.Name));
        Assert.Equal([3, 0, 0], grid.Rows.Select(r => r.RacedBefore));
    }

    /// <summary>A practice server, no race: no grid. Nor when he isn't driving.</summary>
    [Fact]
    public void NothingWithoutARaceOrHim()
    {
        Assert.Null(StartingGrid.From(Three([], hasRace: false), Practice, []));
        Assert.Null(StartingGrid.From(Three([]) with { DriverCarIdx = 3 }, Race, []));
    }

    /// <summary>Drivers with no iRating (some AI fields): the order stays, the rated numbers are left out.</summary>
    [Fact]
    public void WithoutRatingsTheOrderStays()
    {
        SessionInfo info = Three([new(1, 1, 1, 60), new(0, 2, 2, 61), new(2, 3, 3, 62)]);
        StartingGrid grid = Of(info with { Drivers = [.. info.Drivers.Select(d => d with { IRating = 0 })] }, Race);
        Assert.Equal((2, null, null, null), (grid.MyPlace, grid.StrengthOfField, grid.Expected, grid.IRatingLine));
        Assert.All(grid.Rows, r => Assert.Null(r.ChangeHere));
    }

    /// <summary>The page asks every 2 s: worked out once per session info and session.</summary>
    [Fact]
    public void WorkedOutOnlyOnAChange()
    {
        var now = new GridNow(null);
        SessionInfo info = Three([new(0, 1, 1, 60)]);
        StartingGrid? first = now.Of(info, Quali);
        Assert.Same(first, now.Of(info, Quali));
        Assert.Equal(GridOrder.Set, now.Of(info, Race)!.Order);
        Assert.Null(now.Of(null, Race));
    }

    /// <summary>The names the page reads (briefing.js).</summary>
    [Fact]
    public void AsThePageReadsIt()
    {
        string json = JsonSerializer.Serialize(Of(Three([new(0, 1, 1, 60.5)]), Race), SettingsStore.Json);
        foreach (string key in new[] { "\"order\": \"set\"", "\"rows\"", "\"place\": 1", "\"iRating\": 1500", "\"qualiS\": 60.5", "\"me\": true",
            "\"racedBefore\"", "\"changeHere\"", "\"myPlace\": 1", "\"overallPlace\"", "\"myIRating\"", "\"strengthOfField\"", "\"expected\"", "\"iRatingLine\"",
            "\"rank\"", "\"aheadOfRank\"", "\"licence\"" })
        {
            Assert.Contains(key, json, StringComparison.Ordinal);
        }
    }
}
