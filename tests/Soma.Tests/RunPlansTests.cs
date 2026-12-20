namespace Soma.Tests;

/// <summary>The run plans (his, 12-19) on the Debrief's runs: the fuel plan (heavy, light, heavy) and the tyre plan (a long
/// run).</summary>
public class RunPlansTests
{
    private static readonly RunPlanRules Rules = new();

    /// <summary>A run as races.db holds it: an out lap on pit road, then laps at the given times, the tank at each line.</summary>
    private static IEnumerable<DebriefLap> Stint(int from, double[] times, double fuelL, double burnL)
    {
        yield return new DebriefLap(from, 140, PitRoad: true, Caution: false, StintLap: 1, fuelL, 0);
        for (int i = 0; i < times.Length; i++)
        {
            yield return new DebriefLap(from + 1 + i, times[i], PitRoad: false, Caution: false, StintLap: i + 2, fuelL - ((i + 1) * burnL), 0);
        }
    }

    private static List<IReadOnlyList<DebriefRun>> Sessions(double fuelCost, params DebriefLap[][] sessions) =>
        [.. sessions.Select(s => (IReadOnlyList<DebriefRun>)Debrief.Runs(s, fuelCost))];

    /// <summary>Ricard's plan: 95 L, 22 L, 95 L; a true 0.03 s a kg, and he gets 0.1 s quicker each run. The heavy runs
    /// either side cancel the drift. A warm-up lap 2 % slower than the run's median is left out, as the Debrief does.</summary>
    [Fact]
    public void HeavyLightHeavyCancelsDrift()
    {
        double kg = 73 * 0.75 * 0.03; // 1.64 s between the loads
        DebriefLap[] laps =
        [
            .. Stint(0, [127, 123.1, 123.1, 123.1], 95, burnL: 0),
            .. Stint(10, [127, 123.0 - kg, 123.0 - kg, 123.0 - kg], 22, burnL: 0),
            .. Stint(20, [127, 122.9, 122.9, 122.9], 95, burnL: 0),
        ];
        Assert.Equal(0.03, Assert.Single(RunPlans.FuelCosts(Sessions(0, laps), Rules)), 4);
    }

    /// <summary>Loads closer than the gap, or runs in different sessions, measure nothing.</summary>
    [Fact]
    public void TooCloseOrApartMeasuresNothing()
    {
        DebriefLap[] close = [.. Stint(0, [123, 123, 123], 60, 0), .. Stint(10, [123, 123, 123], 40, 0), .. Stint(20, [123, 123, 123], 60, 0)];
        Assert.Empty(RunPlans.FuelCosts(Sessions(0, close), Rules));
        DebriefLap[] a = [.. Stint(0, [123, 123, 123], 95, 0)];
        DebriefLap[] b = [.. Stint(10, [122, 122, 122], 22, 0), .. Stint(20, [123, 123, 123], 95, 0)];
        Assert.Empty(RunPlans.FuelCosts(Sessions(0, a, b), Rules));
    }

    /// <summary>An incident lap counts, as in the Debrief (his, 12-18: a track-limits lap is about as quick).</summary>
    [Fact]
    public void IncidentLapsCount()
    {
        DebriefLap[] laps = [.. Stint(0, [123, 123.4], 50, 0)];
        laps[^1] = laps[^1] with { Incidents = 1 };
        Assert.Equal(2, Assert.Single(Sessions(0, laps)[0]).UsedLaps);
    }

    /// <summary>A 12-lap run losing 0.05 s a lap to the tyres while 3.6 L a lap burns off at 0.03 s a kg: the tyre plan is
    /// the Debrief's tyre cost, 0.05, once the run is long enough.</summary>
    [Fact]
    public void TyreFalloffIsTheDebriefsTyreCost()
    {
        const double perLap = 3.6, cost = 0.03, wear = 0.05;
        double[] times = [.. Enumerable.Range(0, 12).Select(i => 123 + (i * wear) - (i * perLap * 0.75 * cost))];
        var sessions = Sessions(cost, [.. Stint(0, times, 90, perLap)]);
        Assert.Equal(wear, Assert.Single(RunPlans.TyreFalloffs(sessions, Rules)), 3);
        Assert.Empty(RunPlans.TyreFalloffs(sessions, Rules with { MinTyreLaps = 20 }));
    }
}
