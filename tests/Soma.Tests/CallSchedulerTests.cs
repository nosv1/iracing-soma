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

    /// <summary>Chris, 12-09: one call per spot. The milestone outranks the caught call, which is
    /// bumped to spot 2; the gap (third) is dropped for the lap.</summary>
    [Fact]
    public void HigherPriorityTakesSpot1AndBumpsTheNextToSpot2()
    {
        var said = Run([0.98, 0.01, 0.3, 0.6, 0.8], factsAt: 1, [Caught, Gap, FiveToGo], Ticked(Moment.Spot1), new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)FiveToGo), (3, Caught)], said);
    }

    /// <summary>The order is his: gap ahead first puts it in spot 1.</summary>
    [Fact]
    public void PriorityOrderIsTheSetting()
    {
        var scheduler = new CallScheduler();
        FactKind[] gapFirst = [FactKind.GapAhead, FactKind.RaceMilestone, FactKind.CaughtCall, FactKind.SlowestAhead];
        Assert.Empty(scheduler.Due([], 0.98, Ticked(Moment.Spot1), new TrackSpots(), gapFirst));
        Assert.Equal([Gap], scheduler.Due([Caught, Gap], 0.01, Ticked(Moment.Spot1), new TrackSpots(), gapFirst));
    }

    /// <summary>A fact ticked for spot 2 only still competes there by priority.</summary>
    [Fact]
    public void Spot2OnlyFactLosesToABumpedHigherOne()
    {
        Func<FactKind, IReadOnlyCollection<Moment>> moments = kind => kind == FactKind.GapAhead ? [Moment.Spot2] : [Moment.Spot1];
        var said = Run([0.98, 0.01, 0.6], factsAt: 1, [FiveToGo, Caught, Gap], moments, new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)FiveToGo), (2, Caught)], said);
    }

    [Fact]
    public void Spot2OnlyFactIsSaidWhenSpot2IsFree()
    {
        Func<FactKind, IReadOnlyCollection<Moment>> moments = kind => kind == FactKind.GapAhead ? [Moment.Spot2] : [Moment.Spot1];
        var said = Run([0.98, 0.01, 0.6], factsAt: 1, [Caught, Gap], moments, new TrackSpots(0.0, 0.5));
        Assert.Equal([(1, (EventFact)Caught), (2, Gap)], said);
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
}
