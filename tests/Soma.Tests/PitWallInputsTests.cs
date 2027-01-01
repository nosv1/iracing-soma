using System.Text.Json;
using Soma.App;

namespace Soma.Tests;

/// <summary>The pit wall's inputs (12-30, his: "lets get some gas/brake/wheel inputs on the pit wall screen too ... and gear
/// indicator"), a tenth of a second apart; and a car that left the server, which has no place on the wall.</summary>
public class PitWallInputsTests
{
    private static Frame At(double t, double throttle = 0.5, double brake = 0, double steerRad = double.NaN, int? gear = 3, bool? abs = null,
        params (int Idx, int Pos, TrackSurface Surface)[] cars)
    {
        T[] Each<T>(T none, Func<(int Idx, int Pos, TrackSurface Surface), T> of) =>
            [.. Enumerable.Range(0, 4).Select(i => cars.Any(c => c.Idx == i) ? of(cars.First(c => c.Idx == i)) : none)];
        return new Frame
        {
            SessionTick = (int)(t * 60) + 1,
            SessionTime = t,
            SessionNum = 2,
            SessionUniqueId = 1,
            SessionFlags = 0,
            PlayerCarIdx = 0,
            SessionTimeTotal = 3600,
            SessionTimeRemain = 3600 - t,
            SessionLapsRemainEx = 32767,
            CarIdxPosition = Each(0, c => c.Pos),
            CarIdxLapCompleted = Each(-1, c => 3),
            CarIdxLapDistPct = Each(-1.0, c => 0.1 * (c.Idx + 1)),
            CarIdxTrackSurface = Each((int)TrackSurface.NotInWorld, c => (int)c.Surface),
            CarLeftRight = 0,
            IsOnTrack = true,
            SessionState = SessionState.Racing,
            Throttle = throttle,
            Brake = brake,
            SpeedMs = 50,
            SteeringRad = steerRad,
            SteeringMaxRad = 7.59,
            Gear = gear,
            AbsActive = abs,
            Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 5000), [new SessionEntry(2, "Race", "unlimited")],
                [.. Enumerable.Range(0, 4).Select(i => new DriverEntry(i, $"Driver {i}", UserId: i + 1, CarClassId: 1, CarClassName: "GT3"))], 0, EstLapTimeS: 100),
        };
    }

    [Fact]
    public void ATenthApartFromTheFirstFrameAGapRepeatingTheFrameAfterIt()
    {
        var inputs = new PitWallInputs();
        inputs.Add(At(1747.20000000321, throttle: 0.731, steerRad: 0.3204, abs: false)); // float dust: still 1747.2
        inputs.Add(At(1747.3, brake: 0.9, throttle: 0, steerRad: -0.5, gear: 2, abs: true));
        inputs.Add(At(1747.6, throttle: 1, steerRad: double.NaN, gear: null)); // 1747.4 and .5 missing
        Assert.Equal(1747.2, inputs.T0S);
        Assert.Equal(5, inputs.Count);
        Assert.Equal([73, 0, 100, 100, 100], inputs.Throttle);
        Assert.Equal([0, 90, 0, 0, 0], inputs.Brake);
        Assert.Equal([18, -29, null, null, null], inputs.SteerDeg); // + = left
        Assert.Equal([3, 2, null, null, null], inputs.Gear);
        Assert.Equal([0, 1, null, null, null], inputs.Abs);
        Assert.All(inputs.Kph, k => Assert.Equal(180, k));
        Assert.Equal(435, inputs.LockDeg);
    }

    [Fact]
    public void AFrameBeforeTheNextTenthAddsNothing()
    {
        var inputs = new PitWallInputs();
        inputs.Add(At(10.05));
        inputs.Add(At(10.08));
        inputs.Add(At(10.1));
        Assert.Equal(10.1, inputs.T0S);
        Assert.Equal(1, inputs.Count);
    }

    [Theory]
    [InlineData(-0.2, 0)]
    [InlineData(1.4, 100)]
    [InlineData(0.444, 44)]
    [InlineData(double.NaN, null)]
    public void APedalIsAPercentWithinItsTravel(double share, int? percent) => Assert.Equal(percent, PitWallInputs.Percent(share));

    /// <summary>12-30, his screen: Carroll still P5 with an OUT mark, beside McGrath's P5. A car missing from the frame keeps its
    /// place in the session; on the wall it has none.</summary>
    [Fact]
    public void ACarThatLeftTheServerHasNoPlace()
    {
        Session? session = null;
        session = Handler.OnFrame(session, At(100, cars: [(0, 2, TrackSurface.OnTrack), (1, 1, TrackSurface.OnTrack), (2, 3, TrackSurface.OnTrack)]), null).Session;
        session = Handler.OnFrame(session, At(101, cars: [(0, 2, TrackSurface.OnTrack), (1, 1, TrackSurface.OnTrack)]), null).Session;
        PitWallSnapshot snap = PitWall.Snapshot(session!, new Player(Program.Constants), null, new Dictionary<int, int>());
        PitWallCar gone = snap.Cars.Single(c => c.Idx == 2);
        Assert.Equal(PitWallCarState.NotInWorld, gone.State);
        Assert.Equal(0, gone.Pos);
        Assert.Equal(0, gone.ClassPos);
        Assert.All(snap.Cars.Where(c => c.Idx != 2), c => Assert.True(c.ClassPos > 0));
    }

    [Fact]
    public void AFixtureRaceCarriesItsInputsAndTrack()
    {
        string dir = Path.Combine(Recordings.Root, "bugatti_let_by");
        PitWallDoc doc = PitWallTimeline.Build(new PitWallAsk("bugatti_let_by", dir, 2), new PitWallRun(null, NameDrivers: false, null));
        PitWallInputsJson inputs = Assert.IsType<PitWallInputsJson>(doc.Inputs);
        Assert.InRange(inputs.T0 - doc.StartS, 0, 0.1);
        Assert.InRange(inputs.Throttle.Count, (int)((doc.EndS - inputs.T0) * 10), (int)((doc.EndS - inputs.T0) * 10) + 1);
        foreach (IReadOnlyList<int?> column in new[] { inputs.Brake, inputs.SteerDeg, inputs.Gear, inputs.Kph, inputs.Abs })
        {
            Assert.Equal(inputs.Throttle.Count, column.Count);
        }
        Assert.All(inputs.Throttle, v => Assert.InRange(v!.Value, 0, 100));
        Assert.Contains(inputs.Throttle, v => v > 90);
        Assert.Contains(inputs.Brake, v => v > 50);
        Assert.All(inputs.SteerDeg, Assert.Null); // the fixture was trimmed before the wheel was read
        Assert.True(doc.TrackId > 0);
        using JsonDocument json = JsonDocument.Parse(PitWallSource.Unzipped(PitWallTimeline.Gzip(doc)));
        JsonElement root = json.RootElement;
        Assert.True(root.GetProperty("trackId").GetInt32() > 0);
        foreach (string key in new[] { "t0", "stepS", "lockDeg", "throttle", "brake", "steerDeg", "gear", "kph", "abs" })
        {
            Assert.True(root.GetProperty("inputs").TryGetProperty(key, out _), $"no inputs.{key}");
        }
        Assert.True(root.GetProperty("frames").EnumerateArray().Select(f => f.GetProperty("me")).First(m => m.ValueKind == JsonValueKind.Object)
            .TryGetProperty("carFlag", out _));
    }
}
