namespace Soma.Tests;

/// <summary>The run plans (his, 12-19): the fuel plan (heavy, light, heavy) and the tyre plan (a long run).</summary>
public class RunPlansTests
{
    private static readonly RunPlanRules Rules = new();

    /// <summary>A run: an out lap on pit road, then laps with the given times and fuel.</summary>
    private static IEnumerable<RunLap> Stint(string session, int from, double[] times, double fuelL, double burnL = 3.6, bool newTyres = false)
    {
        yield return new RunLap(session, from, 140, fuelL + burnL, Clean: false, PitRoad: true, NewTyres: newTyres);
        for (int i = 0; i < times.Length; i++)
        {
            yield return new RunLap(session, from + 1 + i, times[i], fuelL - (i * burnL), Clean: true, PitRoad: false, NewTyres: false);
        }
    }

    /// <summary>Ricard's plan: 95 L, 22 L, 95 L; a true 0.03 s a kg, and he gets 0.1 s quicker each run. The heavy runs
    /// either side cancel the drift: (123.1 + 122.9) / 2 - 121.36 over 54.75 kg.</summary>
    [Fact]
    public void HeavyLightHeavyCancelsDrift()
    {
        double kg = 73 * 0.75 * 0.03; // 1.64 s between the loads
        RunLap[] laps =
        [
            .. Stint("a", 0, [125, 123.1, 123.1, 123.1], 95, burnL: 0),
            .. Stint("a", 10, [125, 123.0 - kg, 123.0 - kg, 123.0 - kg], 22, burnL: 0),
            .. Stint("a", 20, [125, 122.9, 122.9, 122.9], 95, burnL: 0),
        ];
        List<Run> runs = RunPlans.Runs(laps, Rules);
        Assert.Equal(3, runs.Count);
        Assert.Equal(0.03, Assert.Single(RunPlans.FuelCosts(runs, Rules)), 4);
    }

    /// <summary>Loads closer than the gap, or the runs in different sessions, measure nothing.</summary>
    [Fact]
    public void TooCloseOrApartMeasuresNothing()
    {
        RunLap[] close = [.. Stint("a", 0, [125, 123, 123], 60), .. Stint("a", 10, [125, 123, 123], 40), .. Stint("a", 20, [125, 123, 123], 60)];
        Assert.Empty(RunPlans.FuelCosts(RunPlans.Runs(close, Rules), Rules));
        RunLap[] apart = [.. Stint("a", 0, [125, 123, 123], 95), .. Stint("b", 10, [125, 122, 122], 22), .. Stint("b", 20, [125, 123, 123], 95)];
        Assert.Empty(RunPlans.FuelCosts(RunPlans.Runs(apart, Rules), Rules));
    }

    /// <summary>A run needs its settle lap and 2 clean laps; an incident lap doesn't count.</summary>
    [Fact]
    public void SettleLapAndDirtyLapsAreLeftOut()
    {
        RunLap[] laps = [.. Stint("a", 0, [130, 123, 123.4], 50)];
        Run run = Assert.Single(RunPlans.Runs(laps, Rules));
        Assert.Equal(123.2, run.LapS, 6);
        laps[^1] = laps[^1] with { Clean = false };
        Assert.Empty(RunPlans.Runs(laps, Rules));
    }

    /// <summary>A 12-lap run losing 0.05 s a lap to the tyres while 3.6 L a lap burns off at 0.03 s a kg (0.081 s a lap
    /// quicker): the raw times barely move, the falloff is 0.05.</summary>
    [Fact]
    public void TyreFalloffTakesTheFuelOut()
    {
        const double perLap = 3.6, cost = 0.03, wear = 0.05;
        double[] times = [.. Enumerable.Range(0, 13).Select(i => 123 + (i * wear) - (i * perLap * 0.75 * cost))];
        List<Run> runs = RunPlans.Runs([.. Stint("a", 0, times, 90, perLap, newTyres: true)], Rules);
        Assert.Equal(wear, Assert.Single(RunPlans.TyreFalloffs(runs, Rules, cost)), 4);
        Assert.Empty(RunPlans.TyreFalloffs(runs, Rules with { MinTyreLaps = 20 }, cost));
    }
}
