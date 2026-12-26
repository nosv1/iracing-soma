using System.Text.Json;
using Soma.App;

namespace Soma.Tests;

/// <summary>The briefing follows the session iRacing has loaded (his ask, 12-11: "we have to make this automatic").</summary>
public class BriefingLiveTests
{
    /// <summary>Tsukuba, a 20-minute race (SessionTime 1200 s ÷ 60 = 20 min), his Super Formula Lights (CarID 178), a
    /// 46 L tank (46.000 × the default 100 %), a road course; no qualifying session in this YAML.</summary>
    [Fact]
    public void ReadFromTheSessionYaml()
    {
        const string yaml = """
            WeekendInfo:
             TrackDisplayName: Tsukuba Circuit
             TrackConfigName: 2000 Full
             TrackID: 324
             TrackLength: 2.04 km
             Category: Road
             SessionID: 1
             SubSessionID: 2
            SessionInfo:
             Sessions:
             - SessionNum: 0
               SessionLaps: unlimited
               SessionTime: 1200.0000 sec
               SessionType: Race
            DriverInfo:
             DriverCarIdx: 0
             DriverCarFuelMaxLtr: 46.000
             Drivers:
             - CarIdx: 0
               UserName: Chris
               UserID: 1
               CarID: 178
               CarScreenName: Super Formula Lights 324
            """;

        SessionInfo info = SessionInfoYaml.Parse(yaml);
        LiveCombo live = LiveCombo.From(info)!;

        Assert.Equal(new LiveCombo(324, "Tsukuba Circuit - 2000 Full", 178, "Super Formula Lights 324", 46.0, "road",
            new RaceLength(null, 20.0), new RaceLength(null, null)) { FullTankL = 46.0, Info = info }, live); // no BoP cap: the same tank
    }

    /// <summary>Langley, 640 m, an oval under 1700 m: a short oval. Race 35 laps, qualifying 2 laps.</summary>
    [Fact]
    public void LapRaceOnAShortOval()
    {
        var info = new SessionInfo(new WeekendInfo(1, 2, TrackId: 201, TrackName: "Langley Speedway", TrackLengthM: 640, IsOval: true),
            [new SessionEntry(0, "Practice", "unlimited", TimeS: 3600), new SessionEntry(1, "Lone Qualify", "2"), new SessionEntry(2, "Race", "35")],
            [new DriverEntry(0, "Chris", UserId: 1, CarId: 191, CarName: "Mini Stock")], DriverCarIdx: 0, FuelMaxL: 37.836);

        LiveCombo live = LiveCombo.From(info)!;

        Assert.Equal("short oval", live.Kind);
        Assert.Equal(new RaceLength(35, null), live.Race);
        Assert.Equal(new RaceLength(2, null), live.Quali);
        Assert.True(live.Is(201, 191));
        Assert.False(live.Is(201, 1));
    }

    [Fact]
    public void NothingWithoutATrackOrHisCar()
    {
        Assert.Null(LiveCombo.From(null));
        var noCar = new SessionInfo(new WeekendInfo(1, 2, TrackId: 201), [], [new DriverEntry(0, "Chris", UserId: 1)], DriverCarIdx: 0);
        Assert.Null(LiveCombo.From(noCar));
    }

    /// <summary>Talladega 12-25, official, 25 laps, 4 turns, his B 1.38 wanting 3.00: the chart's B just under 3.00 is
    /// 23 + 0.99 × (44 − 23) = 43.79 corners an incident. 25 × 4 ÷ 43.79 = 2.28, so 2; one every 43.79 ÷ 4 = 10.9 laps. 50 laps
    /// as he types it: 4.57, so 4. A timed race: the plan's laps once its stops are off the clock.</summary>
    [Fact]
    public void WhatHisSafetyRatingAllows()
    {
        SessionInfo info = Recordings.Frames("quali_disqualified")[0].Info;
        BriefingRow row = BriefingRows.SafetyRow(info, new RaceLength(25, null), null, 3.0)!;
        Assert.Equal(("Safety rating", "Thin", "B 1.38, you want 3.00: 2x allowed in 25 laps · 1x every 10.9 laps"), (row.What, row.Status, row.Value));
        Assert.Equal("25 laps × 4 turns ÷ 44 corners an incident", row.Source);
        Assert.Contains("4x allowed in 50 laps", BriefingRows.SafetyRow(info, new RaceLength(50, null), null, 3.0)!.Value, StringComparison.Ordinal);
        var timed = new RacePlan(28, null, false, 28, 90, 1, 60, 25);
        Assert.Equal((2, 3.0), (BriefingRows.Allows(info, 25, 3.0)!.Allowed, BriefingRows.Allows(info, 25, 3.0)!.Wanted)); // the tile's
        Assert.Null(BriefingRows.Allows(info, null, 3.0)!.Allowed);
        Assert.Contains("2x allowed in 25 laps", BriefingRows.SafetyRow(info, new RaceLength(null, 30), timed, 3.0)!.Value, StringComparison.Ordinal);
    }

    /// <summary>The same number as the grid's call for the same laps.</summary>
    [Fact]
    public void TheAllowanceIsTheCalls()
    {
        SessionInfo info = Recordings.Frames("quali_disqualified")[0].Info;
        Assert.Contains($" {IncidentWatch.For(info, 200, 3.5)}x allowed", BriefingRows.SafetyRow(info, new RaceLength(200, null), null, 3.5)!.Value, StringComparison.Ordinal);
    }

    /// <summary>A timed race with no lap of his yet: the rate, without the race's count.</summary>
    [Fact]
    public void WithoutTheRacesLapsItIsTheRate()
    {
        BriefingRow row = BriefingRows.SafetyRow(Recordings.Frames("quali_disqualified")[0].Info, new RaceLength(null, 20), null, 3.0)!;
        Assert.Equal("B 1.38, you want 3.00: 1x every 10.9 laps", row.Value);
    }

    /// <summary>Hosted (the Glen's AI race), no corners, or nothing loaded: no row.</summary>
    [Fact]
    public void OnlyAnOfficialSessionHasOne()
    {
        var length = new RaceLength(25, null);
        SessionInfo official = Recordings.Frames("quali_disqualified")[0].Info;
        Assert.Null(BriefingRows.SafetyRow(null, length, null, 3.0));
        Assert.Null(BriefingRows.SafetyRow(Recordings.Frames("glen_stale_estimate")[0].Info, length, null, 3.0));
        Assert.Null(BriefingRows.SafetyRow(official with { Weekend = official.Weekend with { Turns = 0 } }, length, null, 3.0));
    }

    /// <summary>A track and car races.db has never seen: listed first, and briefed with the session's lengths (30 laps,
    /// qualifying 2) though nothing else is known. On his races.db (this PC only).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void FirstVisitIsListedAndBriefed()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            return;
        }
        var live = new LiveCombo(999_999, "Nowhere Speedway", 999_998, "Test Truck", 50, "oval", new RaceLength(30, null), new RaceLength(2, null));
        var source = new BriefingSource(path, () => live);

        string options = JsonSerializer.Serialize(source.Options());
        BriefingReport report = source.Report(new BriefingAsk(999_999, 999_998, null, null), new SomaSettings());

        Assert.StartsWith("""[{"trackId":999999,"track":"Nowhere Speedway","carId":999998,"car":"Test Truck","sessions":0}""", options, StringComparison.Ordinal);
        Assert.Equal(30, report.Laps);
        Assert.Equal(2, report.QualiLaps);
        Assert.Equal("Missing", Assert.Single(report.Rows, r => r.What == "Fuel").Status);
    }
}
