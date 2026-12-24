using Xunit.Abstractions;

namespace Soma.Tests;

/// <summary>Corners picked from a track outline (12-18, his: auto-picked, he edits by clicking).</summary>
public class CornersTests(ITestOutputHelper output)
{
    /// <summary>A stadium: 300 m straights, two half circles of <paramref name="r"/>, 400 points evenly by distance,
    /// starting at the start of the bottom straight.</summary>
    private static List<double[]> Stadium(double r, out double length)
    {
        double straight = 300, arc = Math.PI * r;
        length = (2 * straight) + (2 * arc);
        var points = new List<double[]>();
        for (int i = 0; i < 400; i++)
        {
            double s = length * i / 400;
            points.Add(s < straight ? [s, 0]
                : s < straight + arc ? [straight + (r * Math.Sin((s - straight) / r)), r - (r * Math.Cos((s - straight) / r))]
                : s < (2 * straight) + arc ? [straight - (s - straight - arc), 2 * r]
                : [-(r * Math.Sin((s - (2 * straight) - arc) / r)), r + (r * Math.Cos((s - (2 * straight) - arc) / r))]);
        }
        return points;
    }

    /// <summary>Worked by hand: r 100, lap 600 + 200π = 1228.3 m; each bend's middle is 157.1 m into it, at
    /// 457.1 m (0.372) and 1071.2 m (0.872).</summary>
    [Fact]
    public void EachHalfCircleIsOneCornerAtItsMiddle()
    {
        List<double[]> points = Stadium(100, out double length);

        List<double> corners = Corners.Find(points, length);

        Assert.Equal(2, corners.Count);
        Assert.Equal(0.372, corners[0], 0.006);
        Assert.Equal(0.872, corners[1], 0.006);
    }

    [Fact]
    public void BendsWiderThanTheRadiusAreNotCorners()
    {
        List<double[]> points = Stadium(400, out double length);

        Assert.Empty(Corners.Find(points, length));
    }

    /// <summary>His traced maps on this PC (not checked in): prints each track's count, for reading against the real
    /// turn numbers.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void HisTracksPrinted()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "soma", "trackmaps");
        if (!Directory.Exists(dir))
        {
            output.WriteLine("no track maps on this machine");
            return;
        }
        var turns = new SortedDictionary<int, double[]>();
        foreach (string file in Directory.GetFiles(dir, "*.json"))
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            System.Text.Json.JsonElement root = doc.RootElement;
            List<double[]> points = [.. root.GetProperty("Points").EnumerateArray().Select(p => new[] { p[0].GetDouble(), p[1].GetDouble() })];
            List<double> corners = Corners.Find(points, root.GetProperty("LengthM").GetDouble());
            turns[root.GetProperty("TrackId").GetInt32()] = [.. corners.Select(c => Math.Round(c, 4))];
            output.WriteLine($"{root.GetProperty("Name").GetString()}: {corners.Count} corners at {string.Join(", ", corners.Select(c => c.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)))}");
        }
        if (Environment.GetEnvironmentVariable("SOMA_GOLDEN") == "update")
        {
            string rows = string.Join(",\n", turns.Select(t => $"  \"{t.Key}\": {System.Text.Json.JsonSerializer.Serialize(t.Value)}"));
            File.WriteAllText(Recordings.TurnsFile, $"{{\n{rows}\n}}\n");
        }
    }
}
