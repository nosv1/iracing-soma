using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>His tyres lap by lap on the Debrief (his, 12-28: "just because I pit doesn't mean I took new tires... just assume it's
/// linear"): a new set told by the readings, the tread straight between them.</summary>
public class TyreAgeTests(ITestOutputHelper output)
{
    private static double?[] All(double pct) => [pct, pct, pct, pct];

    private static List<int> Laps(int from, int to) => [.. Enumerable.Range(from, to - from + 1)];

    /// <summary>A fuel-only stop at lap 10 (90 % in) keeps the set: lap 11 is its 11th lap, 89 % halfway to 88 at lap 12.</summary>
    [Fact]
    public void AFuelStopKeepsTheSet()
    {
        List<TyreAgeLap> laps = TyreAge.Of(Laps(1, 12), [new(0, All(100), 0), new(10, All(90), 0), new(12, All(88), 0)]);

        Assert.Equal(4, laps[0].NewTyres); // read new before his first lap
        Assert.Equal((5, 95.0), (laps[4].LapsOnSet, laps[4].TreadPct!.Value));
        Assert.Equal((11, 89.0, 0), (laps[10].LapsOnSet, laps[10].TreadPct!.Value, laps[10].NewTyres));
    }

    /// <summary>iRacing saw four tyres changed at lap 10: lap 11 is a new set, from 100 % down to the end's 96 at lap 14.</summary>
    [Fact]
    public void FourChangedIsANewSet()
    {
        List<TyreAgeLap> laps = TyreAge.Of(Laps(1, 14), [new(10, All(80), 4), new(14, All(96), 0)]);

        Assert.Equal((10, 80.0), (laps[9].LapsOnSet, laps[9].TreadPct!.Value));
        Assert.True(laps[9].Assumed); // no reading before lap 1: taken as new
        Assert.Equal((1, 4, 99.0, false), (laps[10].LapsOnSet, laps[10].NewTyres, laps[10].TreadPct!.Value, laps[10].Assumed));
        Assert.Equal((4, 96.0), (laps[13].LapsOnSet, laps[13].TreadPct!.Value));
    }

    /// <summary>A rise with nothing changed (a reset in the garage) is a new set at the stop of the lower reading; the held end reading
    /// after a change (the same numbers over laps) isn't a reading, so the laps after the last real one have no tread.</summary>
    [Fact]
    public void ARiseIsANewSetAndAHeldReadingIsNone()
    {
        List<TyreAgeLap> rise = TyreAge.Of(Laps(1, 8), [new(0, All(100), 0), new(4, All(96), 0), new(8, All(98), 0)]);
        List<TyreAgeLap> held = TyreAge.Of(Laps(1, 8), [new(4, All(96), 4), new(8, All(96), 0)]);

        Assert.Equal((1, 4, 99.5), (rise[4].LapsOnSet, rise[4].NewTyres, rise[4].TreadPct!.Value));
        Assert.Equal((4, 98.0), (rise[7].LapsOnSet, rise[7].TreadPct!.Value));
        Assert.Equal((1, 4), (held[4].LapsOnSet, held[4].NewTyres));
        Assert.Null(held[7].TreadPct);
    }

    /// <summary>Two tyres changed at lap 6 (the lefts rose): the set is as old as its oldest tyre, the tread its most worn.</summary>
    [Fact]
    public void TwoChangedKeepTheOldestTyre()
    {
        List<TyreAgeLap> laps = TyreAge.Of(Laps(1, 10),
            [new(0, All(100), 0), new(6, [94, 97, 94, 97], 2), new(10, [98, 95, 98, 95], 0)]);

        Assert.Equal((7, 2), (laps[6].LapsOnSet, laps[6].NewTyres));
        Assert.Equal(96.5, laps[6].TreadPct!.Value, 6); // the rights: 97 to 95 over 4 laps
        Assert.Equal(99.5, laps[6].Tyres[0]!.Value, 6); // a left: new, 100 to 98
    }

    /// <summary>A sit in the stall before the start is read after no laps; a stop after his first crossing on its own lap.</summary>
    [Fact]
    public void AStopBeforeTheFirstLapIsReadAtNone()
    {
        Assert.Equal(0, TyreAge.ReadAfter(1, inAtS: 613, firstLineS: 852));
        Assert.Equal(31, TyreAge.ReadAfter(31, inAtS: 4365, firstLineS: 852));
        Assert.Equal(0, TyreAge.ReadAfter(1, inAtS: 10, firstLineS: null));
        Assert.Equal(5, TyreAge.ReadAfter(5, inAtS: null, firstLineS: 852));
    }

    /// <summary>His Motegi test drive 12-28 (20261228-170539, this PC's races.db), worked apart by a script on races.db: a fuel-only stop at
    /// lap 25 (tyres changed 0, the set kept), a reset in the garage at lap 31 (tyres changed 0, yet 70 % in and 94 % at the end: a new
    /// set). The most worn tyre is the left rear until the left front at the end.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void MotegiFuelStopThenAResetSet()
    {
        if (Recordings.RaceDb() is not { } path)
        {
            output.WriteLine("races.db not on this machine, not checked");
            return;
        }
        DebriefReport report = new DebriefSource(path).Report("20261228-170539", 0, 0, 0.01)!;
        Dictionary<int, TyreAgeLap> by = report.Tyres.ToDictionary(t => t.Lap);

        int[] shown = [.. Enumerable.Range(20, 19)];

        Assert.Equal(report.Laps.Count, report.Tyres.Count);
        Assert.Equal(4, by[1].NewTyres); // read new in the stall before lap 1
        Assert.Equal([20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 1, 2, 3, 4, 5, 6, 7], shown.Select(l => by[l].LapsOnSet));
        Assert.Equal([81.2, 80.3, 79.3, 78.4, 77.4, 76.5, 75.4, 74.2, 73.1, 72.0, 70.9, 69.7, 99.1, 98.2, 97.4, 96.5, 95.6, 94.7, 93.8],
            shown.Select(l => Math.Round(by[l].TreadPct!.Value, 1)));
        Assert.Equal([32], shown.Where(l => by[l].NewTyres == 4)); // not 26, after the fuel stop
        Assert.All(report.Tyres, t => Assert.False(t.Assumed));
    }
}
