namespace Soma.Tests;

/// <summary>A car's typical lap (Chris, 12-10): the middle of its last green laps, both counts settings; at the
/// line his last lap against a car ahead's typical, typical against typical for what comes next.</summary>
public class PaceWindowTests
{
    internal static Car WithLaps(int idx, params double[] times)
    {
        var car = new Car(idx, 1, 2, 0, TrackSurface.OnTrack, 0, times.Length);
        var laps = new Dictionary<int, Lap>();
        for (int i = 0; i < times.Length; i++)
        {
            laps[i + 1] = new Lap(idx, 2, i + 1, times[i] > 0 ? times[i] : null, i * 60, i * 60) { Green = times[i] > 0 };
        }
        car.Laps[2] = laps;
        return car;
    }

    /// <summary>His, 12-14: the race starts knowing nobody's pace; their laps in this event's qualifying (session 1)
    /// stand until they have race laps (session 2).</summary>
    [Fact]
    public void QualifyingPaceStandsUntilRaceLaps()
    {
        Car leader = WithLaps(1, 93.0, 92.8, 93.2);
        leader.Laps[1] = leader.Laps[2];
        leader.Laps.Remove(2);
        var window = new PaceWindow();
        Assert.Equal(93.0, window.TypicalS(leader, 2)!.Value, 9); // the race, no laps yet: qualifying's
        leader.Laps[2] = WithLaps(1, 95.0, 95.0, 95.0).Laps[2];
        Assert.Equal(95.0, window.TypicalS(leader, 2)!.Value, 9); // race laps take over
    }

    /// <summary>Like with like: his race laps against their qualifying would be a second a lap of nothing. Compared in
    /// the latest session both have.</summary>
    [Fact]
    public void ComparedInASessionBothHave()
    {
        Car me = WithLaps(0, 103.0, 103.0, 103.0), them = WithLaps(1, 102.0, 102.0, 102.0);
        me.Laps[1] = me.Laps[2];
        them.Laps[1] = them.Laps[2];
        me.Laps[2] = WithLaps(0, 104.0, 104.0, 104.0).Laps[2]; // he has race laps, they don't yet
        them.Laps.Remove(2);
        Assert.Equal(1.0, new PaceWindow().TypicalVersus(me, them, 2)!.Value, 9); // qualifying against qualifying
    }

    /// <summary>His example (12-10): 59.8, 60.1, 59.6, 61.4 (traffic), 59.9: the middle 3 are 59.8, 59.9, 60.1.</summary>
    [Fact]
    public void TheMiddleThreeOfTheLastFive()
    {
        Car me = WithLaps(0, 62.0, 59.8, 60.1, 59.6, 61.4, 59.9); // the 62.0 is six laps back: out of the window
        Assert.Equal((59.8 + 59.9 + 60.1) / 3, new PaceWindow().TypicalS(me, 2)!.Value, 9);
    }

    [Fact]
    public void FewerLapsKeepTheMiddleAndTooFewAreNone()
    {
        var window = new PaceWindow();
        Assert.Equal(60.0, window.TypicalS(WithLaps(0, 59.0, 60.0, 61.0), 2)!.Value, 9);       // 3: the median
        Assert.Equal(60.25, window.TypicalS(WithLaps(0, 59.0, 60.0, 60.5, 62.0), 2)!.Value, 9); // 4: the middle 2
        Assert.Null(window.TypicalS(WithLaps(0, 59.0, 60.0), 2));
        Assert.Null(window.TypicalS(WithLaps(0, 59.0, -1, 60.0, -1), 2)); // pit / caution laps don't count
    }

    [Fact]
    public void BothCountsAreSettings()
    {
        Car me = WithLaps(0, 58.0, 59.0, 60.0, 61.0, 62.0, 63.0, 64.0);
        Assert.Equal(61.0, new PaceWindow { Laps = 7, Trim = 2 }.TypicalS(me, 2)!.Value, 9); // 60, 61, 62
        Assert.Equal(63.0, new PaceWindow { Laps = 3, Trim = 0 }.TypicalS(me, 2)!.Value, 9); // 62, 63, 64
    }

    [Fact]
    public void AtTheLineHisLastLapForWhatComesNextHisTypical()
    {
        Car me = WithLaps(0, 59.8, 60.1, 59.6, 61.4, 59.9);   // typical 59.93, last 59.9
        Car p5 = WithLaps(1, 60.3, 60.2, 60.5, 60.4, 60.1);   // typical 60.30
        (double line, double rate) = new PaceWindow().Versus(me, p5, 2)!.Value;
        Assert.Equal(59.9 - 60.3, line, 9);
        Assert.Equal(((59.8 + 59.9 + 60.1) / 3) - 60.3, rate, 9);
        Assert.Equal(rate, new PaceWindow().TypicalVersus(me, p5, 2)!.Value, 9);
    }
}
