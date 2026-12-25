using Soma.App;

namespace Soma.Tests;

/// <summary>The Setups tab (12-24, his: "need a way to compare iracing setups"), from the evening's two Road America
/// races: the 40 min one on high_downforce_sprint, the 20 min one on iRacing's fixed setup.</summary>
public class CarSetupTests
{
    private static SetupDrive Drive(string fixture)
    {
        string dir = Path.Combine(Recordings.Root, fixture);
        using var yaml = new YamlFiles(dir);
        long sub = SessionFrames.SubSessionOf(yaml.All().First().Text);
        Assert.True(sub > 0);
        return SetupReader.Read(dir, sub, 2) ?? throw new InvalidOperationException($"no drive in {fixture}");
    }

    private static string? Value(SetupDrive drive, string part, string name) =>
        drive.Setup.Values.FirstOrDefault(v => v.Part == part && v.Name == name)?.Value;

    [Fact]
    public void TheSetupIsNamedAndRead()
    {
        SetupDrive high = Drive("setup_high_downforce"), locked = Drive("setup_fixed");
        Assert.Equal("high_downforce_sprint.sto", high.Setup.Name);
        Assert.False(high.Setup.Fixed);
        Assert.Equal("fixed.sto", locked.Setup.Name);
        Assert.True(locked.Setup.Fixed);
        Assert.Equal("9°", Value(high, "Chassis.Rear", "WingAngle"));
        Assert.Equal("53.0 L", Value(locked, "Chassis.Rear", "FuelLevel"));
    }

    /// <summary>What the garage reports back (last hot pressures, temperatures, tread) isn't part of a setup.</summary>
    [Fact]
    public void ReadoutsAreLeftOut()
    {
        SetupDrive high = Drive("setup_high_downforce");
        Assert.DoesNotContain(high.Setup.Values, v => v.Name.StartsWith("Last", StringComparison.Ordinal) || v.Name is "TreadRemaining" or "UpdateCount");
        Assert.Contains(high.Setup.Values, v => v.Name == "StartingPressure");
    }

    /// <summary>He drove on 51 %, ABS 9, TC 8; the session info said 53 %, 10, 10 until he got out. The sheet is the one in
    /// effect while he drove, the in-car settings are the car's own.</summary>
    [Fact]
    public void InCarSettingsAreWhatHeDroveOnNotTheSheets()
    {
        SetupDrive high = Drive("setup_high_downforce");
        Assert.Equal("53.00%", Value(high, "Chassis.InCarAdjustments", "BrakePressureBias"));
        Assert.Equal(["Brake bias 51 %", "ABS 9", "Traction control 8"], high.InCar.Select(v => $"{v.Name} {v.Value}"));
        Assert.Equal(["Brake bias 53 %", "ABS 9", "Traction control 9"], Drive("setup_fixed").InCar.Select(v => $"{v.Name} {v.Value}"));
    }

    [Fact]
    public void TheWeatherIsWhatHeDroveIn()
    {
        SetupDrive locked = Drive("setup_fixed");
        Assert.Equal(["Track", "Air", "Wind"], locked.Weather.Select(v => v.Name));
        Assert.Equal("26 °C", locked.Weather[0].Value);
        Assert.Equal("18 °C", locked.Weather[1].Value);
        Assert.Equal("14 to 22 km/h", locked.Weather[2].Value);
    }

    [Fact]
    public void OnlyWhatDiffersIsMarked()
    {
        List<SetupRow> rows = SetupCompare.Rows(Drive("setup_high_downforce").Setup.Values, Drive("setup_fixed").Setup.Values);
        Assert.Equal(
            [
                "Front brakes lights / Front splitter height: 50.3 mm, 50.7 mm",
                "Front, both sides / Ride height: 50.4 mm, 50.7 mm",
                "In car adjustments / Abs setting: 10 (ABS), 9 (ABS)",
                "In car adjustments / Tc setting: 10 (TC), 9 (TC)",
            ],
            rows.Where(r => !r.Same).Select(r => $"{r.Part} / {r.Name}: {r.A}, {r.B}"));
        Assert.Contains(rows, r => r is { Same: true, Part: "Rear", Name: "Wing angle", A: "9°" });
    }

    [Fact]
    public void ASessionHeDidntDriveHasNoSetup()
    {
        string dir = Path.Combine(Recordings.Root, "setup_fixed");
        Assert.Null(SetupReader.Read(dir, 1, 2));
    }

    /// <summary>An oval's left and right differ, so each side keeps its row; a value only one car has shows on its side.</summary>
    [Fact]
    public void SidesThatDifferKeepTheirOwnRows()
    {
        List<SetupRow> rows = SetupCompare.Rows(
            [new("Chassis.LeftFront", "Camber", "+3.0°"), new("Chassis.RightFront", "Camber", "-3.0°"), new("Chassis.Front", "BallastForward", "10 in")],
            [new("Chassis.LeftFront", "Camber", "+2.0°"), new("Chassis.RightFront", "Camber", "-3.0°"), new("Chassis.Rear", "WingAngle", "6°")]);
        Assert.Equal(
            ["Left front / Camber: +3.0°, +2.0°", "Right front / Camber: -3.0°, -3.0°", "Front / Ballast forward: 10 in, ", "Rear / Wing angle: , 6°"],
            rows.Select(r => $"{r.Part} / {r.Name}: {r.A}, {r.B}"));
    }

    /// <summary>His, 12-24: "up down arrows and colors". An arrow only where one is truly higher.</summary>
    [Theory]
    [InlineData("50.3 mm", "50.7 mm", "up 0.4 mm")]
    [InlineData("10 (ABS)", "9 (ABS)", "down 1")]
    [InlineData("D4", "D5", "up 1")]
    [InlineData("-3.0°", "-3.3°", "down 0.3°")]
    [InlineData("+1.5 mm", "-0.5 mm", "down 2 mm")]
    [InlineData("53.00%", "51.00%", "down 2%")]
    [InlineData("1 1/4\"", "2 1/4\"", "up")]
    [InlineData("26 to 32 °C", "25 to 26 °C", "down")]
    [InlineData("20 to 21 °C", "18 °C", "down")]
    [InlineData("0 to 9 km/h", "12 to 23 km/h", "up")]
    [InlineData("20 to 30 °C", "22 to 28 °C", "")]
    [InlineData("53.0 L", "53.0 L", "")]
    [InlineData("5 clicks", "6 mm", "")]
    [InlineData("Not Fitted", "Fitted", "")]
    [InlineData("9°", null, "")]
    public void ADifferenceSaysWhichWay(string? a, string? b, string expected)
    {
        SetupChange? change = SetupChange.Of(a, b);
        Assert.Equal(expected, change is null ? "" : $"{(change.Up ? "up" : "down")} {change.By}".TrimEnd());
    }

    [Theory]
    [InlineData("20261224-200218|12345|2", true)]
    [InlineData("20261224-200218|0|0", true)]
    [InlineData("..\\secrets|1|2", false)]
    [InlineData("20261224-200218|1", false)]
    [InlineData("20261224-200218|-1|2", false)]
    [InlineData("", false)]
    public void ASessionKeyIsCheckedBeforeItReachesTheDisk(string text, bool good)
    {
        if (good)
        {
            Assert.Equal(text, SessionKey.Parse(text).ToString());
        }
        else
        {
            Assert.Throws<ArgumentException>(() => SessionKey.Parse(text));
        }
    }
}
