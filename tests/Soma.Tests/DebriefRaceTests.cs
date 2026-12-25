using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>What a race adds to the Debrief (his, 12-25: place by lap, iRating and the line, incidents against the field, qualifying, who
/// was out). The recorded numbers were worked out apart from this code, by a script on races.db.</summary>
public class DebriefRaceTests(ITestOutputHelper output)
{
    private static List<ClassLap> Laps(int car, double startS, params double[] times)
    {
        double at = startS;
        return [.. times.Select((t, i) => new ClassLap(car, i + 1, at += t, t))];
    }

    /// <summary>Car 1 passes car 2 on lap 3; car 3 stopped after lap 2, ahead until then.</summary>
    [Fact]
    public void PlaceIsTheCarsThatDidTheLapFirst()
    {
        List<ClassLap> all = [.. Laps(1, 2, 10, 10, 10, 10), .. Laps(2, 0, 10, 10, 13, 10), .. Laps(3, 1, 10, 10)];
        Assert.Equal([3, 3, 1, 1], PlaceByLap.Of(all, 1).Select(p => p.Place));
        Assert.Equal([1, 1, 2, 2], PlaceByLap.Of(all, 2).Select(p => p.Place));
        Assert.Empty(PlaceByLap.Of(all, 9));
    }

    /// <summary>A crossing the recording missed doesn't drop the car from the count once it's seen a lap further on.</summary>
    [Fact]
    public void ALapDownTheLeaderStillCounts()
    {
        List<ClassLap> all = [.. Laps(1, 0, 20, 20), .. Laps(2, 0, 8, 8, 8, 8).Where(l => l.Lap != 2)];
        Assert.Equal([2, 2], PlaceByLap.Of(all, 1).Select(p => p.Place));
    }

    /// <summary>Towed on lap 3 (iRacing calls it a 2 s lap): no place then, not P1.</summary>
    [Fact]
    public void ATowIsNotALap()
    {
        List<ClassLap> all = [.. Laps(1, 1, 10, 10, 2, 30, 10), .. Laps(2, 0, 10, 10, 10, 10, 10)];
        Assert.Equal([2, 2, null, 2, 2], PlaceByLap.Of(all, 1).Select(p => p.Place));
        Assert.Equal([1, 1, 2, 1, 1], PlaceByLap.Of([.. all, .. Laps(3, 0.5, 10, 10, 9, 11, 10)], 2).Select(p => p.Place)); // 3 is by him on lap 3
    }

    private DebriefRace? Race(string recording, long subsession, int session = 2)
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return null;
        }
        return new DebriefSource(path).Report(recording, subsession, session, 0.035)!.Race;
    }

    /// <summary>Michigan 12-25: P9 on the grid, hit on lap 7, P13. Keys did 6 of 25 laps and iRacing still says running.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void Michigan()
    {
        if (Race("20261225-154637", 91012737) is not { } race)
        {
            return;
        }
        Assert.Equal([12, 11, 12, 10, 9, 9, 18, 18, 17, 18, 18, 17], race.Places.Take(12).Select(p => p.Place!.Value));
        Assert.Equal((25, 13), (race.Places[^1].Lap, race.Places[^1].Place));
        Assert.Equal((1649, 1721, 10), (race.Rating!.Mine, race.Rating.StrengthOfField, race.Rating.Line));
        // The others: 0 0 0 2 2 4 4 4 5 5 5 6 6 6 6 8 8 8 8, his 8.
        Assert.Equal(new DebriefFieldIncidents(5, 15, 4, 19), race.FieldIncidents);
        Assert.Equal((38.223, 16, false), (race.Qualifying!.BestS, race.Qualifying.Of, race.Qualifying.Wet));
        Assert.Equal([new DebriefOut("Andrew Keys2", 20, 6, DebriefOutWhy.Stopped)], race.Out);
    }

    /// <summary>The Glen 12-15, two classes: his place among the GT3s, not iRacing's 49th over all; and a league race keeps the field's
    /// incident counts to itself, so there's nothing to hold his 16 against.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void Glen()
    {
        if (Race("20261215-193922", 90773313) is not { } race)
        {
            return;
        }
        Assert.Equal([34, 34, 31, 31, 28, 27, 25, 24, 23, 23, 23, 22], race.Places.Take(12).Select(p => p.Place!.Value));
        Assert.Equal([21, 21, 21], race.Places.TakeLast(3).Select(p => p.Place!.Value));
        Assert.Null(race.FieldIncidents);
        Assert.Equal((2465, 24), (race.Rating!.StrengthOfField, race.Rating.Line));
        Assert.All(race.Out, o => Assert.True(o.Laps < 45, $"{o}"));
    }

    /// <summary>Towed on lap 5 at 12-12: iRacing's 3.8 s lap had him P1 between P15 and P16.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void TowedOnLapFive()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        DebriefSession session = new DebriefSource(path).Sessions().Single(s => s.Recording == "20261212-194410" && s.Type == "Race");
        DebriefReport report = new DebriefSource(path).Report(session.Recording, session.SubsessionId, session.SessionNum, 0.035)!;
        Assert.Null(report.Laps.Single(l => l.Lap == 5).TimeS); // nor his best lap
        Assert.Null(new DebriefSource(path).Against(session.Recording, session.SubsessionId, session.SessionNum, report.Rivals[0].CarIdx)!.Mine.Single(l => l.Lap == 5).TimeS);
        Assert.Equal([14, 14, 15, 15, null, 16], Race(session.Recording, session.SubsessionId, session.SessionNum)!.Places.Take(6).Select(p => p.Place));
    }

    /// <summary>Langley 12-25: two disqualified, one disconnected, one never out; its qualifying has none of this.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void WhoWasOutAtLangley()
    {
        if (Race("20261225-151753", 91012258) is not { } race)
        {
            return;
        }
        Assert.Equal([(11, 22, DebriefOutWhy.Disqualified), (12, 15, DebriefOutWhy.Disconnected), (13, 14, DebriefOutWhy.Disqualified), (14, 0, DebriefOutWhy.NeverStarted)],
            race.Out.Select(o => (o.Place!.Value, o.Laps, o.Why)));
        Assert.Null(Race("20261225-151753", 91012258, 1));
    }

    /// <summary>Talladega 12-25: P14 and P15 both parked after lap 22 of 24, either side of the winner's lap 22. Both were out; P10 and P11,
    /// a lap down on the last one, weren't.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void ParkedBeforeTheLastLap()
    {
        if (Race("20261225-111653", 91008105) is not { } race)
        {
            return;
        }
        Assert.Equal([14, 15, 17, 20, 21, 22], race.Out.Select(o => o.Place!.Value));
        Assert.All(race.Out, o => Assert.Equal(DebriefOutWhy.Stopped, o.Why));
        Assert.Equal(12, race.Places[^1].Place); // four passed him after his last crossing: he finished P16
    }

    /// <summary>12-15's league race: he left before the slower cars came round, 27 of 46 without a last crossing. They weren't out.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void NotOutWhenTheRecordingEndedFirst()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        DebriefSession session = new DebriefSource(path).Sessions().Single(s => s.Recording == "20261215-164751" && s.Type == "Race");
        List<DebriefOut> outs = Race(session.Recording, session.SubsessionId, session.SessionNum)!.Out;
        outs.ForEach(o => output.WriteLine($"{o}"));
        Assert.DoesNotContain(outs, o => o.Laps >= 12);
        Assert.Contains(outs, o => o is { Place: 28, Laps: 1 }); // 40th over all
    }
}
