using System.Collections.Concurrent;
using NAudio.Wave;
using Soma.App;

namespace Soma.Tests;

/// <summary>Lines rendered before their moment (his, 12-23, Talladega: the repair countdown came about 1 s late).</summary>
public class RenderAheadTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);

    /// <summary>Every mark of every countdown to the second is a fixed clip: a new mark or wording without one fails here.</summary>
    [Fact]
    public void EveryCountdownMarkIsRenderedAhead()
    {
        IReadOnlyList<string> ready = CountdownPhrases.All();
        string[] said =
        [
            .. PitStopWatch.MarksS.Select(m => new PitFact(PitMoment.Countdown, m, 0).ToSpeech()),
            .. PitLeaveWatch.DefaultMarksS.SelectMany(m => new[] { new LeaveFact(m, First: false), new LeaveFact(m, First: m >= 10) }).Where(l => l.First || l.SecondsLeft <= 10).Select(l => l.ToSpeech()),
            .. PitBoxWatch.DefaultMarksS.Select(m => new PitBoxFact(m, First: false).ToSpeech()),
            .. Session.GriddingMarksS.Select(m => new TimeLeftFact(m, SessionType.Race, Gridding: true).ToSpeech()),
            .. QualiExitWatch.DefaultMarksS.Select(m => new QualiExitFact(m, First: true).ToSpeech()),
            "Repairs done", "Optional repairs done", "Go now", "Meatball", "Last lap", "33 laps to go", "Down to P8", "Turn 5",
        ];
        Assert.All(said, line => Assert.Contains(line, ready));
        Assert.Equal(ready.Count, ready.Distinct().Count());
        Assert.All(ready, line => Assert.Equal(-1, line.IndexOfAny(Path.GetInvalidFileNameChars()))); // each is a file's name
    }

    [Fact]
    public void APreparedSentenceIsReadyAndStaysForARepeat()
    {
        var rendered = new ConcurrentQueue<string>();
        using var ahead = new LinesAhead(text => { rendered.Enqueue(text); return [1]; }, () => { });
        ahead.Prepare("Box this lap");
        Assert.True(SpinWait.SpinUntil(() => !rendered.IsEmpty, Soon));
        Assert.Equal([1], ahead.Take("Box this lap"));
        Assert.Equal([1], ahead.Take("Box this lap"));
        ahead.Prepare("Box this lap");
        Assert.Single(rendered);
        ahead.Clear();
        Assert.Null(ahead.Take("Box this lap"));
    }

    /// <summary>One due now that's still behind others isn't waited for: the caller renders it.</summary>
    [Fact]
    public void ASentenceNotBegunIsLeftToTheCaller()
    {
        using var go = new ManualResetEventSlim();
        using var begun = new ManualResetEventSlim();
        using var ahead = new LinesAhead(_ => { begun.Set(); go.Wait(Soon); return [2]; }, () => { });
        ahead.Prepare("first");
        Assert.True(begun.Wait(Soon));
        ahead.Prepare("second");
        Assert.Null(ahead.Take("second"));
        go.Set();
        Assert.Equal([2], ahead.Take("first"));
    }

    /// <summary>01-01, his: "mission critical": a race went silent from 14:11 to the flag, the engineer's thread held by one
    /// render. A sentence rendering ahead that doesn't finish is waited for <see cref="LinesAhead.TakeLimitMs"/>, not for ever:
    /// then the caller renders it.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void ARenderThatDoesntFinishIsNotWaitedForForEver()
    {
        using var go = new ManualResetEventSlim();
        using var begun = new ManualResetEventSlim();
        using var ahead = new LinesAhead(_ => { begun.Set(); go.Wait(Soon); return [4]; }, () => { });
        ahead.Prepare("Box this lap");
        Assert.True(begun.Wait(Soon));
        var timer = System.Diagnostics.Stopwatch.StartNew();

        byte[]? took = ahead.Take("Box this lap");

        Assert.Null(took);
        Assert.InRange(timer.ElapsedMilliseconds, LinesAhead.TakeLimitMs - 100, LinesAhead.TakeLimitMs + 2000);
        go.Set();
    }

    /// <summary>A render with a deadline (01-01): one that never finishes is given up at the limit and left running; one that
    /// finishes gives its result; one that throws throws its own exception, as before the deadline.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void ARenderHasADeadline()
    {
        using var never = new ManualResetEventSlim();
        var timer = System.Diagnostics.Stopwatch.StartNew();

        bool stuck = !Deadline.Within(() => { never.Wait(Soon); return new byte[] { 1 }; }, 500, ThreadPriority.BelowNormal, out byte[]? none);

        Assert.True(stuck);
        Assert.Null(none);
        Assert.InRange(timer.ElapsedMilliseconds, 400, 3000);
        Assert.True(Deadline.Within(() => new byte[] { 7 }, 5000, ThreadPriority.BelowNormal, out byte[]? done));
        Assert.Equal([7], done);
        Assert.Throws<ArgumentException>(() =>
            Deadline.Within<byte[]>(() => throw new ArgumentException("bad text"), 5000, ThreadPriority.BelowNormal, out _));
        never.Set();
    }

    /// <summary>A stuck render is an InvalidOperationException, so every place that renders already catches it and goes on.</summary>
    [Fact]
    public void AStuckRenderIsCaughtWhereRendersAre() =>
        Assert.IsAssignableFrom<InvalidOperationException>(new RenderStuckException("Kokoro didn't finish rendering: Box this lap"));

    [Fact]
    public void AFailedRenderIsLeftToTheCaller()
    {
        using var ahead = new LinesAhead(_ => throw new InvalidOperationException("no voice"), () => { });
        ahead.Prepare("Box this lap");
        Assert.Null(ahead.Take("Box this lap"));
    }

    [Fact]
    public void KeptSentencesAreCapped()
    {
        using var ahead = new LinesAhead(_ => [3], () => { });
        for (int i = 0; i <= LinesAhead.MaxKept; i++)
        {
            ahead.Keep($"line {i}", [3]);
        }
        Assert.Null(ahead.Take("line 0"));
        Assert.NotNull(ahead.Take($"line {LinesAhead.MaxKept}"));
    }

    [Fact]
    public void ALineIsItsSentences() =>
        Assert.Equal(["Faster than P5 by 1.4 seconds", "Gap to P5 ahead is 0.8 seconds"], LinesAhead.Parts("Faster than P5 by 1.4 seconds\nGap to P5 ahead is 0.8 seconds"));

    [Fact]
    public void JoinedSentencesHaveTheGapBetween()
    {
        static byte[] Clip(int samples)
        {
            using var memory = new MemoryStream();
            using (var writer = new WaveFileWriter(memory, new WaveFormat(24000, 16, 1)))
            {
                writer.Write(new byte[samples * 2], 0, samples * 2);
            }
            return memory.ToArray();
        }
        using var joined = new WaveFileReader(new MemoryStream(VoiceBank.Join([Clip(2400), Clip(4800)], 250)));
        Assert.Equal(2400 + 6000 + 4800, joined.SampleCount);
    }

    /// <summary>A call held for spot 2 is there to render from the moment it's held.</summary>
    [Fact]
    public void AHeldCallIsPreparedBeforeItsSaid()
    {
        var scheduler = new CallScheduler();
        var gap = new GapFact(4, 1.2);
        scheduler.Due([gap], 0.01, _ => [Moment.Spot2], new TrackSpots(0, 0.5));
        Assert.Equal([gap], scheduler.Waiting);
        Assert.Equal([gap], scheduler.Due([], 0.51, _ => [Moment.Spot2], new TrackSpots(0, 0.5)));
        Assert.Empty(scheduler.Waiting);
    }

    /// <summary>talladega_leaves_caution, through the whole pipeline: each leave line said in the stall was asked for first.</summary>
    [Fact]
    public void TheLeaveCountIsPreparedInTheStall()
    {
        var prepared = new List<string>();
        var late = new List<string>();
        List<EventFact> said = Talladega(prepared.Add, fact =>
        {
            if (fact is LeaveFact { SpareOptionalS: null } leave && !prepared.Contains(leave.ToSpeech()))
            {
                late.Add(leave.ToSpeech());
            }
        });
        Assert.Contains(said, f => f is LeaveFact { SecondsLeft: 30 });
        Assert.Empty(late);
    }

    /// <summary>One count at a time (his, 12-23): live, "2 minutes" of repairs left came 1.2 s before the leave count's "10".</summary>
    [Fact]
    public void TheRepairCountIsQuietWhileTheLeaveCountRuns()
    {
        List<EventFact> said = Talladega(_ => { }, _ => { });
        int from = said.FindIndex(f => f is LeaveFact { SecondsLeft: 30 }), to = said.FindLastIndex(f => f is LeaveFact);
        Assert.InRange(from, 0, to - 1);
        Assert.DoesNotContain(said[from..to], f => f is PitFact { Moment: PitMoment.Countdown });
    }

    private static List<EventFact> Talladega(Action<string> prepare, Action<EventFact> onFact)
    {
        var said = new List<EventFact>();
        var pipeline = new Pipeline(new Player(new PlayerConstants([])), null, (_, _) => { }, (fact, _) => { said.Add(fact); onFact(fact); })
        {
            Prepare = prepare,
            Priors = new RacePriors((_, _, _) => null, (_, _, _) => null, (_, _) => null, _ => new PitPrior(0.861, 0.978, 53.2)), // as races.db had it that night
        };
        foreach (Frame frame in Recordings.Loader("talladega_leaves_caution").Frames())
        {
            pipeline.Handle(frame);
            Assert.True(SpinWait.SpinUntil(() => pipeline.PriorsFound, Soon)); // looked up off the frame thread
        }
        return said;
    }
}
