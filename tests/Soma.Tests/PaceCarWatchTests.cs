using System.Globalization;
using System.Text.Json;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>Where the pace car is on an oval while he catches the pack, and "Get ready" before the green (his, 12-25). Fixtures from
/// his Michigan truck race, 12-12; times below are read off the recording.</summary>
public class PaceCarWatchTests(ITestOutputHelper output)
{
    /// <summary>Michigan's, from its map: turns 1 and 2, the back straight, turns 3 and 4, the front stretch.</summary>
    private static readonly OvalPlace[] Michigan =
    [
        new(0.14, OvalSpot.Turn1), new(0.258, OvalSpot.Turn2), new(0.37, OvalSpot.BackStraight),
        new(0.608, OvalSpot.Turn3), new(0.728, OvalSpot.Turn4), new(0.85, OvalSpot.FrontStretch),
    ];

    private static List<(double T, string Line)> Said(string fixture, Func<Session, EventFact?> update)
    {
        Session? session = null;
        var said = new List<(double, string)>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
            if (update(session) is { } fact)
            {
                said.Add((frame.SessionTime, fact.ToSpeech()));
            }
        }
        return said;
    }

    /// <summary>michigan_catches_pack: the pace car is on track at 234.2 s (0.111 of the lap), a hundredth of a lap a second. Turn 1 is 3 s
    /// later, too soon after "Pace car is rolling". He's at 217 to 279 km/h until about 284 s, in line at 115 from about 290: turn 4 (297 s)
    /// isn't said.</summary>
    [Fact]
    public void EachPlaceUntilHeHasCaughtThePack()
    {
        var watch = new PaceCarWatch();
        var said = Said("michigan_catches_pack", s => watch.Update(s, Michigan));
        Assert.Equal(["Pace car in turn 2", "Pace car on the back straight", "Pace car entering turn 3"], said.Select(s => s.Line));
        Assert.Equal(249, said[0].T, 1.0);
        Assert.Equal(260.3, said[1].T, 1.0);
        Assert.Equal(284.6, said[2].T, 1.0);
        Assert.True(watch.InPack);
    }

    [Fact]
    public void NoMapNothing()
    {
        var watch = new PaceCarWatch();
        Assert.Empty(Said("michigan_catches_pack", s => watch.Update(s, [])));
    }

    /// <summary>20 s apart: turn 2 is 15 s after the pace car rolled, so the back straight is the first.</summary>
    [Fact]
    public void AtLeastTheSettingApart()
    {
        var watch = new PaceCarWatch { ApartS = 20 };
        Assert.Equal(["Pace car on the back straight", "Pace car entering turn 3"],
            Said("michigan_catches_pack", s => watch.Update(s, Michigan)).Select(s => s.Line));
    }

    /// <summary>michigan_restart: the green held at 510.0 s, the pace car in at 517.8, the green at 523.2. Once.</summary>
    [Fact]
    public void GetReadyOnceAsTheGreenIsHeld()
    {
        var ready = new GetReadyWatch();
        var said = Assert.Single(Said("michigan_restart", ready.Update));
        Assert.Equal("Get ready", said.Line);
        Assert.Equal(510.0, said.T, 0.3);
    }

    /// <summary>In line for the restart: no places.</summary>
    [Fact]
    public void InThePackNoPlaces()
    {
        var watch = new PaceCarWatch();
        Assert.DoesNotContain(Said("michigan_restart", s => watch.Update(s, Michigan)), s => s.T > 512);
    }

    /// <summary>A stadium, 200 m straights and half circles of radius 100, the line in the middle of the front one (1028.3 m, 400
    /// points): turn 1 at 100 m, turn 2 a quarter circle on at 257.1, the back straight at 414.2, turn 3 at 614.2, turn 4 at 771.2 and the
    /// front stretch at 928.3. The averaging starts a bend up to 1.5 % early and ends it as late.</summary>
    [Fact]
    public void TwoBendsAreFourTurns()
    {
        const double r = 100, straight = 200, arc = Math.PI * r, lap = (2 * straight) + (2 * arc);
        double[] At(double s) =>
            s < straight ? [s, 0]
            : s < straight + arc ? [straight + (r * Math.Sin((s - straight) / r)), r - (r * Math.Cos((s - straight) / r))]
            : s < (2 * straight) + arc ? [straight - (s - straight - arc), 2 * r]
            : [-(r * Math.Sin((s - (2 * straight) - arc) / r)), r + (r * Math.Cos((s - (2 * straight) - arc) / r))];
        List<OvalPlace> places = OvalPlaces.Find([.. Enumerable.Range(0, 400).Select(i => At(((lap * i / 400) + (straight / 2)) % lap))]);
        Assert.Equal(Enum.GetValues<OvalSpot>(), places.Select(p => p.Spot));
        double[] byHand = [100 / lap, 257.1 / lap, 414.2 / lap, 614.2 / lap, 771.2 / lap, 928.3 / lap];
        Assert.All(places.Zip(byHand), p => Assert.Equal(p.Second, p.First.Pct, 0.02));
    }

    /// <summary>His traced ovals on this PC, kept in tests/oval-places.json for the replays (SOMA_GOLDEN=update writes it): every one has
    /// its turns in order, three at Pocono.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void HisOvalsHaveTheirTurns()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "soma", "trackmaps");
        int[] ovals = [.. Recordings.OvalPlacesById().Keys];
        if (!Directory.Exists(dir))
        {
            output.WriteLine("no track maps on this machine");
            return;
        }
        var found = new SortedDictionary<int, List<OvalPlace>>();
        foreach (int id in ovals.Where(id => File.Exists(Path.Combine(dir, $"{id}.json"))))
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, $"{id}.json")));
            found[id] = OvalPlaces.Find([.. doc.RootElement.GetProperty("Points").EnumerateArray().Select(p => new[] { p[0].GetDouble(), p[1].GetDouble() })]);
            output.WriteLine($"{doc.RootElement.GetProperty("Name").GetString()}: {string.Join(", ", found[id].Select(p => $"{p.Spot} {p.Pct.ToString("0.000", CultureInfo.InvariantCulture)}"))}");
        }
        if (Environment.GetEnvironmentVariable("SOMA_GOLDEN") == "update")
        {
            File.WriteAllText(Recordings.OvalPlacesFile, "{\n" + string.Join(",\n", found.Select(t =>
                $"  \"{t.Key}\": {{{string.Join(", ", t.Value.Select(p => $"\"{p.Spot}\": {p.Pct.ToString("0.0###", CultureInfo.InvariantCulture)}"))}}}")) + "\n}\n");
        }
        Assert.All(found, t => Assert.Equal(t.Key == 277 ? 4 : 6, t.Value.Count));
        Assert.All(found.Where(t => t.Value.Count == 6), t => Assert.Equal(Enum.GetValues<OvalSpot>(), t.Value.OrderBy(p => p.Spot).Select(p => p.Spot)));
    }
}
