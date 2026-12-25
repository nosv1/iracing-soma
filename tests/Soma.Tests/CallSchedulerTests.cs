namespace Soma.Tests;

/// <summary>When calls are made (Chris, 12-08): lap facts wait for the track spot(s) ticked
/// for them; change facts go out at once if "on change" is ticked.</summary>
public class CallSchedulerTests
{
    private static readonly CaughtFact Caught = new(5, 0.4, new GapFact(5, 1.3));
    private static readonly GapFact Gap = new(4, 0.9);
    private static readonly FlagsChangedFact Yellow = new(SessionFlags.Yellow);

    private static Func<FactKind, IReadOnlyCollection<Moment>> Ticked(params Moment[] moments) => _ => moments;

    /// <summary>Frames at these lap distances; the facts arrive on the frame at index
    /// <paramref name="factsAt"/>. Returns (frame index, fact) for everything said.</summary>
    private static List<(int Frame, EventFact Fact)> Run(
        double[] lapDists, int factsAt, EventFact[] facts,
        Func<FactKind, IReadOnlyCollection<Moment>> moments, TrackSpots spots)
    {
        var scheduler = new CallScheduler();
        var said = new List<(int, EventFact)>();
        for (int i = 0; i < lapDists.Length; i++)
        {
            foreach (EventFact fact in scheduler.Due(i == factsAt ? facts : [], lapDists[i], moments, spots))
            {
                said.Add((i, fact));
            }
        }
        return said;
    }

    [Fact]
    public void SpotAtTheLineSaysLapFactsOnTheCrossingFrame()
    {
        // Facts are worked out on the crossing frame (0.98 -> 0.01): said there, as before.
        var said = Run([0.96, 0.98, 0.01, 0.03], factsAt: 2, [Caught], Ticked(Moment.Spot1), new TrackSpots());
        Assert.Equal([(2, (EventFact)Caught)], said);
    }

    private static readonly MilestoneFact FiveToGo = new(new LapsRemainingMilestone(5), DurationType.Laps, null, 5);

    private static readonly BehindFact Behind = new(8, 0.4, 1.8);

    /// <summary>Chris, 12-09: one call per spot. The car-ahead slot outranks fastest behind, which is
    /// bumped to spot 2; the gap shares the car-ahead slot and isn't said.</summary>
    [Fact]
    public void HigherPriorityTakesSpot1AndBumpsTheNextToSpot2()
    {
        var said = Run([0.98, 0.01, 0.3, 0.6, 0.8], factsAt: 1, [Behind, Gap, Caught], Ticked(Moment.Spot1), new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)Caught), (3, Behind)], said);
    }

    /// <summary>The order is his: fastest behind first puts it in spot 1.</summary>
    [Fact]
    public void PriorityOrderIsTheSetting()
    {
        var scheduler = new CallScheduler();
        FactKind[] behindFirst = [FactKind.FastestBehind, FactKind.CaughtCall];
        Assert.Empty(scheduler.Due([], 0.98, Ticked(Moment.Spot1), new TrackSpots(), behindFirst));
        Assert.Equal([Behind], scheduler.Due([Caught, Behind], 0.01, Ticked(Moment.Spot1), new TrackSpots(), behindFirst));
    }

    /// <summary>Chris, 12-09: milestones are always said at the line, wherever the spots are.</summary>
    [Fact]
    public void MilestoneIsSaidAtTheLineWhereverTheSpotsAre()
    {
        Func<FactKind, IReadOnlyCollection<Moment>> moments = kind => kind == FactKind.RaceMilestone ? [Moment.OnChange] : [Moment.Spot1];
        var said = Run([0.98, 0.01, 0.35, 0.7], factsAt: 1, [Caught, FiveToGo], moments, new TrackSpots(0.3, 0.6));
        Assert.Equal([(1, (EventFact)FiveToGo), (2, Caught)], said);
    }

    private static readonly SlowestAheadFact Slowest = new(3, 0.2);

    /// <summary>Chris, 12-09 (b): caught, slowest ahead and gap ahead are one call a lap, the first
    /// that applies; the gap is never said alongside the caught call.</summary>
    [Fact]
    public void OneCarAheadCallALap()
    {
        var said = Run([0.98, 0.01, 0.6], factsAt: 1, [Caught, Gap], Ticked(Moment.Spot1, Moment.Spot2), new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)Caught)], said);
    }

    /// <summary>(b): with slowest ahead switched off, the gap ahead is the fallback.</summary>
    [Fact]
    public void GapAheadIsTheFallback()
    {
        Func<FactKind, IReadOnlyCollection<Moment>> moments = kind => kind == FactKind.SlowestAhead ? [] : [Moment.Spot1];
        var said = Run([0.98, 0.01, 0.6], factsAt: 1, [Slowest, Gap], moments, new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)Gap)], said);
        Assert.Equal([(1, (EventFact)Slowest)], Run([0.98, 0.01, 0.6], 1, [Slowest, Gap], Ticked(Moment.Spot1), new TrackSpots(0.0, 0.5)));
    }

    /// <summary>A car-ahead call ticked for spot 2 only still competes there by priority.</summary>
    [Fact]
    public void Spot2OnlyCallIsSaidWhenSpot2IsFree()
    {
        Func<FactKind, IReadOnlyCollection<Moment>> moments = kind => kind == FactKind.CaughtCall ? [Moment.Spot2] : [Moment.Spot1];
        var said = Run([0.98, 0.01, 0.6], factsAt: 1, [Behind, Caught], moments, new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)Behind), (2, Caught)], said);
    }

    [Fact]
    public void LapFactsWaitForALaterSpot()
    {
        var said = Run([0.98, 0.01, 0.2, 0.45, 0.55, 0.7], factsAt: 1, [Caught], Ticked(Moment.Spot1), new TrackSpots(Spot1: 0.5));
        Assert.Equal([(4, (EventFact)Caught)], said);
    }

    [Fact]
    public void BothSpotsTickedSaysItOnce()
    {
        // Chris, 12-09: one call per spot, a fact once a lap; both ticked = either spot.
        var said = Run([0.98, 0.01, 0.3, 0.6, 0.8], factsAt: 1, [Caught], Ticked(Moment.Spot1, Moment.Spot2), new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)Caught)], said);
    }

    [Fact]
    public void SpotJustBeforeTheLineSaysTheOldLapThenWaitsForTheNew()
    {
        // Spot at 99.5%: last lap's facts go out on the frame that passes it (the wrap); the new
        // lap's facts, arriving on that same frame, wait for 99.5% of this lap.
        var scheduler = new CallScheduler();
        TrackSpots spots = new(Spot1: 0.995);
        var older = new GapFact(3, 2.0);
        Assert.Empty(scheduler.Due([], 0.98, Ticked(Moment.Spot1), spots));
        Assert.Empty(scheduler.Due([older], 0.01, Ticked(Moment.Spot1), spots));
        Assert.Empty(scheduler.Due([], 0.99, Ticked(Moment.Spot1), spots));
        Assert.Equal([older], scheduler.Due([Gap], 0.01, Ticked(Moment.Spot1), spots));
        Assert.Empty(scheduler.Due([], 0.5, Ticked(Moment.Spot1), spots));
        Assert.Equal([Gap], scheduler.Due([], 0.996, Ticked(Moment.Spot1), spots));
    }

    [Fact]
    public void NewLapDropsFactsNeverSaid()
    {
        // A reset (tow) skips the spot: the next crossing's facts replace the stale ones.
        var scheduler = new CallScheduler();
        TrackSpots spots = new(Spot1: 0.5);
        var older = new GapFact(3, 2.0);
        Assert.Empty(scheduler.Due([], 0.98, Ticked(Moment.Spot1), spots));
        Assert.Empty(scheduler.Due([older], 0.01, Ticked(Moment.Spot1), spots));
        Assert.Empty(scheduler.Due([], -1, Ticked(Moment.Spot1), spots)); // towed: no distance
        Assert.Empty(scheduler.Due([Gap], 0.0, Ticked(Moment.Spot1), spots));
        Assert.Equal([Gap], scheduler.Due([], 0.6, Ticked(Moment.Spot1), spots));
    }

    [Fact]
    public void ChangeFactsOnlyWhenOnChangeTicked()
    {
        Assert.Equal([(0, (EventFact)Yellow)], Run([0.4], 0, [Yellow], Ticked(Moment.OnChange), new TrackSpots()));
        Assert.Empty(Run([0.4], 0, [Yellow], Ticked(), new TrackSpots()));
    }

    [Fact]
    public void NothingTickedNeverSays()
    {
        Assert.Empty(Run([0.98, 0.01, 0.5, 0.99, 0.02], 1, [Caught, Gap], Ticked(), new TrackSpots()));
    }

    [Theory]
    [InlineData(0.4, 0.6, 0.5, true)]
    [InlineData(0.4, 0.6, 0.7, false)]
    [InlineData(0.98, 0.01, 0.0, true)]   // the line
    [InlineData(0.98, 0.01, 0.99, true)]  // just before the line, passed while wrapping
    [InlineData(0.98, 0.01, 0.5, false)]
    [InlineData(0.5, 0.5, 0.5, false)]    // standing still on the spot
    [InlineData(0.31, 0.3, 0.1, false)]   // a step back is not the line
    public void PassedSpot(double prev, double now, double spot, bool passed) =>
        Assert.Equal(passed, CallScheduler.Passed(prev, now, spot));

    /// <summary>Chris, 12-09: a lap call cut off by the spotter moves to the next spot, replacing
    /// that spot's call.</summary>
    [Fact]
    public void CutOffAtSpot1MovesToSpot2AndReplacesItsCall()
    {
        var scheduler = new CallScheduler();
        var spots = new TrackSpots(0.0, 0.5);
        Assert.Empty(scheduler.Due([], 0.98, Ticked(Moment.Spot1), spots));
        Assert.Equal([Caught], scheduler.Due([Caught, Behind], 0.01, Ticked(Moment.Spot1), spots)); // Behind bumped to spot 2
        scheduler.CutOff(Caught, 0.05, spots);
        Assert.Empty(scheduler.Due([], 0.3, Ticked(Moment.Spot1), spots));
        Assert.Equal([Caught with { Moved = true }], scheduler.Due([], 0.55, Ticked(Moment.Spot1), spots));
    }

    /// <summary>Moved once, then dropped (12-25, Michigan: one call was cut off and moved lap after lap).</summary>
    [Fact]
    public void CutOffTwiceIsDropped()
    {
        var scheduler = new CallScheduler();
        var spots = new TrackSpots(0.2, 0.5);
        Assert.Empty(scheduler.Due([], 0.1, Ticked(Moment.Spot1), spots));
        scheduler.CutOff(Caught with { Moved = true }, 0.3, spots);
        Assert.Empty(scheduler.Due([], 0.55, Ticked(Moment.Spot1), spots));
    }

    /// <summary>Cut off with no spot left before the line: dropped; the next lap's calls replace it.</summary>
    [Fact]
    public void CutOffAfterTheLastSpotIsDropped()
    {
        var scheduler = new CallScheduler();
        var spots = new TrackSpots(0.0, 0.5);
        Assert.Empty(scheduler.Due([], 0.98, Ticked(Moment.Spot1), spots));
        Assert.Equal([Caught], scheduler.Due([Caught, Behind], 0.01, Ticked(Moment.Spot1), spots));
        Assert.Equal([Behind], scheduler.Due([], 0.55, Ticked(Moment.Spot1), spots));
        scheduler.CutOff(Behind, 0.6, spots);
        Assert.Empty(scheduler.Due([], 0.9, Ticked(Moment.Spot1), spots));
        Assert.Empty(scheduler.Due([], 0.02, Ticked(Moment.Spot1), spots));
    }

    [Fact]
    public void CutOffIgnoresCallsThatArentLapCalls()
    {
        var scheduler = new CallScheduler();
        scheduler.CutOff(Yellow, 0.1, new TrackSpots(0.0, 0.5));
        Assert.Empty(scheduler.Due([], 0.6, Ticked(Moment.Spot1), new TrackSpots(0.0, 0.5)));
    }
}
