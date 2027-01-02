using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Soma.App;
using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>The pit wall's timeline (his design, 12-30: the stream beside what Soma thought). A race runs from its start (the
/// formation lap in it, 12-31) to his checkered, a snapshot a second; the calls are the ones Soma said, at the times it said them; the numbers are the ones its calls
/// are made from.</summary>
public partial class PitWallTests(ITestOutputHelper output)
{
    /// <summary>As the golden transcripts run: Soma's defaults, by position, the tests' turns and ovals.</summary>
    private static PitWallRun AsTheGoldens(RacePriors? priors) =>
        new(null, NameDrivers: false, priors) { PitExitTurns = Recordings.Turns(), OvalPlaces = Recordings.Ovals() };

    private static PitWallDoc Build(string dir, int session, RacePriors? priors = null) =>
        PitWallTimeline.Build(new PitWallAsk(Path.GetFileName(dir), dir, session), AsTheGoldens(priors));

    [Fact]
    public void AFixtureRaceRunsFromItsStartASnapshotASecond()
    {
        // bugatti_let_by: the 12-09 race at Bugatti, session 2, the green at 129.8 s, the fixture ending at 749.7 s (no flag).
        // The wall starts with the session, the formation lap in it (12-31, his, Motegi: "it's saying theres no data during
        // pre-race formation lap").
        PitWallDoc doc = Build(Path.Combine(Recordings.Root, "bugatti_let_by"), 2);
        Assert.Equal("Race", doc.Type);
        Assert.InRange(doc.GreenS ?? 0, 129.7, 129.9);
        Assert.True(doc.StartS < doc.GreenS - 1, $"the wall starts at {doc.StartS}, the green is at {doc.GreenS}");
        Assert.Null(doc.CheckeredS);
        Assert.InRange(doc.EndS, 749.6, 749.7);
        AssertASecondApart(doc);
        Assert.NotEqual("green", doc.Frames[0].Flag);
        Assert.Equal("green", doc.Frames.First(f => f.T >= doc.GreenS).Flag);
        Assert.All(doc.Frames, f => Assert.All(f.Cars, c => Assert.Equal(12, c.Length)));
        PitWallFrameJson last = doc.Frames[^1];
        Assert.NotNull(last.Me);
        double?[] mine = last.Cars.Single(c => c[0] == doc.Me);
        Assert.Equal(0, mine[5]); // his own gaps, on the road and in the race
        Assert.Equal(0, mine[11]);
        Assert.All(last.Cars.Where(c => c[5] is not null), c => Assert.InRange(c[5]!.Value, -60, 60)); // the road gap: within half a lap
        Assert.NotEmpty(doc.Cars);
        Assert.Contains(doc.Classes, c => c.Color == "#ffffff");
    }

    [Fact]
    public void AFixtureRacesCallsAreTheTranscriptsFromItsStart()
    {
        string dir = Path.Combine(Recordings.Root, "bugatti_let_by");
        PitWallDoc doc = Build(dir, 2);
        List<string> transcript = Transcript.Of(dir, Program.Constants, Recordings.Turns(), Recordings.Ovals());
        AssertCallsAre(doc, transcript);
        Assert.NotEmpty(doc.Calls);
    }

    [Fact]
    public void TheTimelineIsGzippedJsonInTheContractsShape()
    {
        PitWallDoc doc = Build(Path.Combine(Recordings.Root, "bugatti_let_by"), 2);
        using JsonDocument json = JsonDocument.Parse(PitWallSource.Unzipped(PitWallTimeline.Gzip(doc)));
        JsonElement root = json.RootElement;
        foreach (string key in new[] { "key", "session", "type", "track", "startS", "endS", "greenS", "checkeredS", "stepS", "me", "classes", "cars", "frames", "calls", "stops", "trackId", "inputs" })
        {
            Assert.True(root.TryGetProperty(key, out _), $"no {key}");
        }
        JsonElement frame = root.GetProperty("frames")[0];
        foreach (string key in new[] { "t", "flag", "lapsLeft", "timeLeftS", "weather", "me", "cars", "predicted" })
        {
            Assert.True(frame.TryGetProperty(key, out _), $"no frames[0].{key}");
        }
        // Before his car is in the session (the wall starts with it, 12-31) there's no "me": the first frame with his row.
        JsonElement me = root.GetProperty("frames").EnumerateArray().Select(f => f.GetProperty("me")).First(m => m.ValueKind == JsonValueKind.Object);
        foreach (string key in new[] { "pos", "classPos", "lap", "incidents", "fuelL", "burnL", "lapsOfFuel", "fuelTimeS", "spareLaps", "stint", "plan", "window", "pitNowPos", "irDelta", "carFlag" })
        {
            Assert.True(me.TryGetProperty(key, out _), $"no me.{key}");
        }
        Assert.Equal(1, root.GetProperty("stepS").GetInt32());
    }

    [Theory]
    [InlineData("0xffda59", "#ffda59")]
    [InlineData("0xffffff", "#ffffff")]
    [InlineData("0x0", "#000000")]
    [InlineData("", null)]
    [InlineData("0xnothex", null)]
    public void ClassColoursAreCss(string iracing, string? css) => Assert.Equal(css, PitWallTimeline.Color(iracing));

    [Theory]
    [InlineData("20261229-190919", true)]
    [InlineData("../../settings", false)]
    [InlineData("20261229_190919", false)]
    [InlineData(null, false)]
    public void OnlyARecordingsNameIsAKey(string? key, bool ok) => Assert.Equal(ok, PitWallSource.IsKey(key));

    [Fact]
    public void AnUnknownRecordingOrSessionIs404()
    {
        var source = new PitWallSource(() => [], () => [], () => AsTheGoldens(null), Path.Combine(Path.GetTempPath(), "soma-pitwall-test"));
        Assert.Equal(404, source.Get("../x", "2").Code);
        Assert.Equal(404, source.Get("20261229-190919", "two").Code);
        Assert.Equal(404, source.Get("20261229-190919", "2").Code);
        Assert.Equal(200, source.Sessions().Code);
    }

    /// <summary>A 30 min race with a golden transcript (12-18, GT3 at series 228): every call from the green to his checkered is
    /// the golden's, at its time; the fuel and the window are the numbers its fuel calls said.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void ARaceIsItsGoldenTranscriptFromItsStartToHisFlag()
    {
        const string Name = "20261218-201254";
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            output.WriteLine($"{Name} not on this machine, not checked");
            return;
        }
        var timer = System.Diagnostics.Stopwatch.StartNew();
        PitWallDoc doc = Build(dir, 2, PriorsFile.For(Name));
        output.WriteLine($"built in {timer.Elapsed.TotalSeconds:F1} s: {doc.Frames.Count} frames, {doc.Calls.Count} calls, {doc.Stops.Count} stops");
        Assert.True(doc.StartS < doc.GreenS, "the formation lap is on the wall");
        Assert.NotNull(doc.CheckeredS);
        Assert.Equal(doc.CheckeredS, doc.EndS);
        AssertASecondApart(doc);
        AssertCallsAre(doc, [.. File.ReadAllLines(Path.Combine(Recordings.RepoRoot, "tests", "transcripts", Name + ".txt"))]);
        Assert.True(AssertFuelAsSaid(doc) > 0, "no fuel call checked");
        Assert.NotEmpty(doc.Stops);
    }

    /// <summary>The Motegi 90 min race (12-29), the pit wall's first: from its start to his checkered, how long it takes and how big.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void TheMotegiRaceRunsFromItsStartToHisFlag()
    {
        const string Name = "20261229-190919";
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            output.WriteLine($"{Name} not on this machine, not checked");
            return;
        }
        var timer = System.Diagnostics.Stopwatch.StartNew();
        PitWallDoc doc = Build(dir, 2, PriorsFile.For(Name));
        double builtS = timer.Elapsed.TotalSeconds;
        byte[] gzip = PitWallTimeline.Gzip(doc);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"built in {builtS:F1} s: {doc.Frames.Count} frames, {doc.Calls.Count} calls, {doc.Stops.Count} stops; JSON {PitWallSource.Unzipped(gzip).Length} bytes, gzip {gzip.Length}"));
        Assert.Equal("Race", doc.Type);
        Assert.True(doc.StartS < doc.GreenS, "the formation lap is on the wall");
        Assert.NotNull(doc.CheckeredS);
        Assert.Equal(doc.CheckeredS, doc.EndS);
        AssertASecondApart(doc);
        Assert.Equal("checkered", doc.Frames[^1].Flag);
        output.WriteLine($"fuel calls checked: {AssertFuelAsSaid(doc)}; {doc.Cars.Count} cars, stops by car: "
            + string.Join(", ", doc.Stops.GroupBy(s => s.Idx).Select(g => $"{g.Key} x{g.Count()}")));
        Assert.NotEmpty(doc.Stops);
    }

    /// <summary>Motegi 01-01 (`20270101-200252`, 160 min), his second stop (his, 01-01: "when i was entering pit for 3rd stint the fill
    /// number of pit wall was switching from 85 to 82"; "pit wall and soma need to use same numbers"): Soma set "4 tyres, add 82 litres"
    /// at the lines of laps 58 to 60 (22:03:16, 22:05:06, 22:06:55), and 82 went in. The wall worked its own out each second: 82 / 83
    /// on lap 57, 85 from 1:55:18, 85 / 82 / 85 onto pit road. Now it shows Soma's, 82, from the lap 58 line to the stall.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void TheFillIsTheOneSomaSet()
    {
        const string Name = "20270101-200252";
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            output.WriteLine($"{Name} not on this machine, not checked");
            return;
        }
        PitWallDoc doc = Build(dir, 2, PriorsFile.For(Name));

        List<double?> fills = [.. doc.Frames.Where(f => f.T >= 6669 && f.T < 7002).Select(f => f.Me?.Plan?.FillL)];

        Assert.NotEmpty(fills);
        Assert.All(fills, f => Assert.Equal(82, f is { } l ? Math.Round(l) : -1));
    }

    /// <summary>Frame i is at the start rounded up, + i, to the end.</summary>
    private static void AssertASecondApart(PitWallDoc doc)
    {
        double first = Math.Ceiling(doc.StartS);
        Assert.Equal((int)Math.Floor(doc.EndS) - (int)first + 1, doc.Frames.Count);
        Assert.All(doc.Frames.Select((f, i) => (f, i)), x => Assert.Equal(first + x.i, x.f.T));
    }

    [GeneratedRegex(@"^S(\d+) +(-?[\d.]+)  (\S+) {2,}(.*)$")]
    private static partial Regex TranscriptLine();

    /// <summary>The calls are the transcript's lines of that session from the start to the end, in order, at their times.</summary>
    private static void AssertCallsAre(PitWallDoc doc, List<string> transcript)
    {
        List<string> expected = [.. transcript.Select(l => TranscriptLine().Match(l)).Where(m => m.Success)
            .Where(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) == doc.Session)
            .Select(m => (T: double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), Who: m.Groups[3].Value, Text: m.Groups[4].Value))
            .Where(c => c.T >= doc.StartS - 0.005 && c.T <= doc.EndS + 0.005)
            .Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.T:F2} {c.Who} {c.Text.Replace(" / ", " ", StringComparison.Ordinal)}"))];
        List<string> got = [.. doc.Calls.Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.T:F2} {c.Who} {c.Text}"))];
        Assert.Equal(expected, got);
    }

    [GeneratedRegex(@"^Short (\d+) laps? on fuel")]
    private static partial Regex ShortOnFuel();

    [GeneratedRegex(@"^Fuel window open, box by lap (\d+)")]
    private static partial Regex WindowOpen();

    /// <summary>The second after each "Short 9 laps on fuel": his laps left less his laps of fuel, rounded up, are 9; after "Fuel window
    /// open, box by lap 13", the window closes at 13 and is open on the lap he's on. The count checked.</summary>
    private static int AssertFuelAsSaid(PitWallDoc doc)
    {
        int checkedCalls = 0;
        foreach (PitWallCallJson call in doc.Calls.Where(c => c.Who == "engineer"))
        {
            if (doc.Frames.FirstOrDefault(f => f.T >= call.T)?.Me is not { } me)
            {
                continue;
            }
            int lapsLeft = doc.Frames.First(f => f.T >= call.T).LapsLeft ?? -1;
            if (ShortOnFuel().Match(call.Text) is { Success: true } shortBy)
            {
                Assert.NotNull(me.LapsOfFuel);
                Assert.Equal(int.Parse(shortBy.Groups[1].Value, CultureInfo.InvariantCulture), (int)Math.Ceiling(lapsLeft - me.LapsOfFuel!.Value));
                checkedCalls++;
            }
            else if (WindowOpen().Match(call.Text) is { Success: true } window)
            {
                Assert.NotNull(me.Window);
                Assert.Equal(int.Parse(window.Groups[1].Value, CultureInfo.InvariantCulture), me.Window.CloseLap);
                Assert.True(me.Window.OpenLap <= me.Lap + 1, $"window not open at {call.T}: opens on lap {me.Window.OpenLap}, he's done {me.Lap}");
                checkedCalls++;
            }
        }
        return checkedCalls;
    }
}
