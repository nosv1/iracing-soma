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

    /// <summary>Pocono's, from its map (tests/oval-places.json, 277): three turns and the front stretch.</summary>
    private static readonly OvalPlace[] Pocono =
    [
        new(0.1725, OvalSpot.Turn1), new(0.5375, OvalSpot.Turn2), new(0.7525, OvalSpot.Turn3), new(0.9075, OvalSpot.FrontStretch),
    ];

    /// <summary>pocono_strung_out: 12-09 Pocono, 3345-3520 s, every 5th frame. The caution at 3360.3 s; the pace car rolls at 3375.1, just
    /// short of turn 1. At 3369.1 he's 108 m behind a car slowing for it, the pace car 3,354 m on: the car ahead alone said "in the pack"
    /// and nothing more was said (12-28, his: "as soon as it's all one clump"). Now turn 2 at 3419.6; turn 3 (3445.1) comes on pit road (he's
    /// in from 3444.6 to 3492.1). Out of the pits the line reaches the pace car, every gap within 150 m, from 3492.1: in the pack at 3494.1,
    /// 203 m behind it, 3 cars between; turn 1 at 3495.6 isn't said.</summary>
    [Fact]
    public void InThePackOnceTheLineReachesThePaceCar()
    {
        var watch = new PaceCarWatch();
        double? inPack = null;
        var said = Said("pocono_strung_out", s =>
        {
            EventFact? fact = watch.Update(s, Pocono);
            inPack ??= watch.InPack ? s.SessionTime : null;
            return fact;
        });
        var heard = Assert.Single(said);
        Assert.Equal("Pace car in turn 2", heard.Line);
        Assert.Equal(3419.6, heard.T, 0.1);
        Assert.Equal(3494.1, inPack ?? 0, 0.1);
    }

    /// <summary>A frame of pocono_strung_out under the caution, him on track: the cars below are set on it.</summary>
    private static readonly Frame Caution = Recordings.Frames("pocono_strung_out").First(f => f.SessionTime > 3400);

    /// <summary>The pace car's speed in the lines below, m/s (121 km/h, Pocono's).</summary>
    private const double PaceMs = 33.6;

    /// <summary>A car so far ahead of him, metres; what it's on; whether it's on pit road.</summary>
    private sealed record Spot(double M, TrackSurface Surface = TrackSurface.OnTrack, bool InPits = false);

    /// <summary>The cars ahead of him, the pace car so far ahead, his speed as a share of the pace car's, and whether he's on pit road.</summary>
    private sealed record Line(Spot[] Cars, double PaceM, double Ratio = 1, bool HeInPits = false);

    /// <summary>Where everyone is on a frame, fractions of the lap (each car with what it's on), and his speed, m/s.</summary>
    private sealed record Grid(double Me, (double Pct, Spot Car)[] Cars, double Pace, double SpeedMs, bool HeInPits = false);

    private static double TrackM => Caution.Info.Weekend.TrackLengthM;

    private static double Wrap(double pct) => ((pct % 1) + 1) % 1;

    /// <summary>Frame <paramref name="i"/> of a line: everyone at the pace car's speed, him at the line's share of it.</summary>
    private static Grid Moving(int i, Line line)
    {
        double heAt = 0.3 + (PaceMs * 0.5 * i / TrackM);
        double At(double m) => Wrap(heAt + (m / TrackM));
        return new Grid(At(0), [.. line.Cars.Select(c => (At(c.M), c))], At(line.PaceM), PaceMs * line.Ratio, line.HeInPits);
    }

    /// <summary>Frame <paramref name="i"/>, half a second apart on a clock from 3400.0 (its steps exact), everyone where the grid puts them.</summary>
    private static Frame Make(int i, Grid grid)
    {
        int me = Caution.PlayerCarIdx, pace = Caution.Info.PaceCarIdx ?? 64, slots = Caution.CarIdxLapDistPct.Count;
        var pct = Enumerable.Repeat(-1.0, slots).ToArray();
        var surface = Enumerable.Repeat((int)TrackSurface.NotInWorld, slots).ToArray();
        var pits = new bool[slots];
        (pct[me], surface[me], pits[me]) = (grid.Me, (int)TrackSurface.OnTrack, grid.HeInPits);
        (pct[pace], surface[pace]) = (grid.Pace, (int)TrackSurface.OnTrack);
        int[] others = [.. Enumerable.Range(0, slots).Where(c => c != me && c != pace).Take(grid.Cars.Length)];
        foreach ((int idx, (double at, Spot car)) in others.Zip(grid.Cars))
        {
            (pct[idx], surface[idx], pits[idx]) = (at, (int)car.Surface, car.InPits);
        }
        return Caution with
        {
            SessionTick = Caution.SessionTick + (30 * i),
            SessionTime = 3400 + (0.5 * i),
            CarIdxLapDistPct = pct,
            CarIdxTrackSurface = surface,
            CarIdxOnPitRoad = pits,
            SpeedMs = grid.SpeedMs,
        };
    }

    /// <summary>Seconds from the first frame to the first in the pack, frame by frame; null if never.</summary>
    private static double? FirstInPack(int frames, Func<int, Grid> at, Func<Frame, Frame>? change = null)
    {
        var watch = new PaceCarWatch();
        Session? session = null;
        for (int i = 0; i < frames; i++)
        {
            Frame frame = Make(i, at(i));
            session = Handler.OnFrame(session, change is null ? frame : change(frame), null).Session;
            _ = watch.Update(session, Pocono);
            if (watch.InPack)
            {
                return 0.5 * i;
            }
        }
        return null;
    }

    private static double? InPackAfter(int frames, Func<int, Line> at, Func<Frame, Frame>? change = null) =>
        FirstInPack(frames, i => Moving(i, at(i)), change);

    /// <summary>What's said over the frames, with these places.</summary>
    private static List<(double T, string Line)> SaidOver(int frames, Func<int, Grid> at, OvalPlace[] places)
    {
        var watch = new PaceCarWatch();
        Session? session = null;
        var said = new List<(double, string)>();
        for (int i = 0; i < frames; i++)
        {
            session = Handler.OnFrame(session, Make(i, at(i)), null).Session;
            if (watch.Update(session, places) is { } fact)
            {
                said.Add((session.SessionTime, fact.ToSpeech()));
            }
        }
        return said;
    }

    /// <summary>Whether he's still in the pack at the end: in line for 6 s (in from 3.5), then the line at <paramref name="then"/> for 4.</summary>
    private static bool StillInPack(Line then)
    {
        var watch = new PaceCarWatch();
        Session? session = null;
        for (int i = 0; i < 20; i++)
        {
            session = Handler.OnFrame(session, Make(i, Moving(i, i < 12 ? Close : then)), null).Session;
            _ = watch.Update(session, Pocono);
            Assert.True(i != 11 || watch.InPack);
        }
        return watch.InPack;
    }

    /// <summary>The first frame starts the watch, the second starts timing the pace car, the fourth (1 s on) has its speed and he's in line;
    /// 2 s in line after that: 3.5 s.</summary>
    [Fact]
    public void InLineForTwoSeconds() => Assert.Equal(3.5, InPackAfter(12, _ => Close));

    /// <summary>One gap over 150 m anywhere in the line, his own to the first car, between two, or the last to the pace car: not the pack.</summary>
    [Theory]
    [InlineData(149, 169, 189, true)]
    [InlineData(151, 171, 191, false)]
    [InlineData(20, 171, 191, false)]
    [InlineData(20, 40, 191, false)]
    [InlineData(20, 40, 189, true)]
    public void EveryGapUpToThePaceCar(double first, double second, double paceM, bool inPack) =>
        Assert.Equal(inPack, InPackAfter(12, _ => new Line([new(first), new(second)], paceM)) is not null);

    /// <summary>No cars between: the pace car itself within 150 m.</summary>
    [Theory]
    [InlineData(149, true)]
    [InlineData(151, false)]
    public void RightBehindThePaceCar(double paceM, bool inPack) =>
        Assert.Equal(inPack, InPackAfter(12, _ => new Line([], paceM)) is not null);

    /// <summary>12-09 Pocono 3369 s: close behind a car, the pace car far up the road. And 12-25 Talladega 2429 s: the pace car just behind
    /// him (it hadn't picked up the leader).</summary>
    [Theory]
    [InlineData(3354)]
    [InlineData(-48)]
    public void CloseBehindACarIsNotThePack(double paceM) =>
        Assert.Null(InPackAfter(12, _ => new Line([new(20), new(40)], paceM)));

    /// <summary>Only cars on the track make the line: not one on pit road beside it, not one off it.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void OnlyCarsOnTheTrack(bool offTrack, bool inPits, bool inPack) =>
        Assert.Equal(inPack, InPackAfter(12, _ =>
            new Line([new(100, offTrack ? TrackSurface.OffTrack : TrackSurface.OnTrack, inPits)], 200)) is not null);

    /// <summary>Down to about the pace car's speed: 1.3 times it (the line stretches and closes up).</summary>
    [Theory]
    [InlineData(1.29, true)]
    [InlineData(1.31, false)]
    public void AtAboutThePaceCarsSpeed(double ratio, bool inPack) =>
        Assert.Equal(inPack, InPackAfter(12, _ => new Line([new(20), new(40)], 60, ratio)) is not null);

    /// <summary>A break in the line starts the 2 s again: in line, the car at 100 m gone at 2.5 s (160 m from the car at 20 to the pace
    /// car), back from 3: in at 5.</summary>
    [Fact]
    public void ABreakStartsItAgain() =>
        Assert.Equal(5.0, InPackAfter(14, i => new Line(i == 5 ? [new(20)] : [new(20), new(100)], 180)));

    [Fact]
    public void NotOnPitRoad() => Assert.Null(InPackAfter(12, _ => new Line([new(20), new(40)], 60, HeInPits: true)));

    /// <summary>Once in, it holds until a gap passes twice the 150 m or he's over 1.2 times the 1.3: the line stretches and closes up.</summary>
    [Theory]
    [InlineData(299, 1, true)]
    [InlineData(301, 1, false)]
    [InlineData(20, 1.55, true)]
    [InlineData(20, 1.57, false)]
    public void OnceInItHolds(double gapM, double ratio, bool still) =>
        Assert.Equal(still, StillInPack(new Line([new(20), new(20 + gapM)], 40 + gapM, ratio)));

    /// <summary>On pit road, out of the pack at once.</summary>
    [Fact]
    public void PitRoadEndsIt() => Assert.False(StillInPack(new Line([new(20), new(40)], 60, HeInPits: true)));

    private static readonly Line Close = new([new(20), new(40)], 60);

    /// <summary>Only in a race: the line in the pack at 3.5 s in a race isn't in practice.</summary>
    [Fact]
    public void NotInPractice() => Assert.Null(InPackAfter(12, _ => Close, f => f with { SessionNum = 0 }));

    /// <summary>Only on an oval: not on a road course.</summary>
    [Fact]
    public void NotOnARoadCourse() =>
        Assert.Null(InPackAfter(12, _ => Close, f => f with { Info = f.Info with { Weekend = f.Info.Weekend with { IsOval = false } } }));

    /// <summary>Only while the race runs: not after the flag.</summary>
    [Fact]
    public void NotAfterTheFlag() => Assert.Null(InPackAfter(12, _ => Close, f => f with { SessionState = SessionState.Checkered }));

    /// <summary>A pace car standing still has no speed to match (it's read from the pace car moving): no pack, even stopped behind it.</summary>
    [Fact]
    public void AStoppedPaceCarIsNoPack() => Assert.Null(FirstInPack(12, _ => new Grid(0.3, [], Wrap(0.3 + (50 / TrackM)), 0)));

    /// <summary>A car exactly on the line (0 of the lap) is in the line too: him 100 m short of it, the pace car 100 m past, creeping on.</summary>
    [Fact]
    public void ACarOnTheLineCounts()
    {
        double me = 1 - (100 / TrackM);
        Assert.Equal(3.5, FirstInPack(12, i => new Grid(me, [(0.0, new Spot(0))], (100 + (0.2 * i)) / TrackM, 0.3)));
    }

    /// <summary>The pace car a hundredth of a lap a frame, him half a lap back (never the pack), no one else. Its place is where it is on
    /// frame 12, exactly 6.0 s after it rolled: said then, as it reaches it.</summary>
    [Fact]
    public void APlaceReachedExactlySixSecondsOn()
    {
        static double At(int i) => 0.1 + (0.01 * i);
        var heard = Assert.Single(SaidOver(14, i => new Grid(Wrap(At(i) - 0.5), [], At(i), PaceMs), [new(At(12), OvalSpot.Turn2)]));
        Assert.Equal(("Pace car in turn 2", 3406.0), (heard.Line, heard.T));
    }

    /// <summary>Over half a lap in one frame isn't the pace car driving (it doesn't go backwards: a jump); exactly half still is. It stands at
    /// 0.25 for 7 s, then 0.75 or 0.76 past turn 2 at 0.5; him at 0.7.</summary>
    [Theory]
    [InlineData(0.75, 1)]
    [InlineData(0.76, 0)]
    public void AJumpOverHalfALapIsNotSaid(double to, int said) =>
        Assert.Equal(said, SaidOver(16, i => new Grid(0.7, [], i < 15 ? 0.25 : to, PaceMs), [new(0.5, OvalSpot.Turn2)]).Count);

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
