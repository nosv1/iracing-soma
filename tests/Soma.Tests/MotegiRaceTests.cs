using Soma.App;

namespace Soma.Tests;

/// <summary>His Motegi 90 min race of 12-29 (`20261229-190919`, this PC only; docs/debriefs/motegi-2026-12-29.md) and the bugs
/// he flagged in it (A1 to A3).</summary>
public sealed class MotegiRaceTests : IDisposable
{
    private const string Name = "20261229-190919";
    private const int Track = 195, Car = 156;

    private static readonly DateTime Saved = new(2026, 12, 28, 22, 50, 36, DateTimeKind.Utc);
    private static readonly DateTime Picked = new(2026, 12, 30, 1, 6, 45, DateTimeKind.Utc);

    /// <summary>His settings.json that night: the 90 min plan saved 12-28 (Full, then even with spare, one stop at 25, fuel only;
    /// the briefing of that day) and nothing picked since.</summary>
    private static SomaSettings Before() => new()
    {
        RacePlans =
        [
            new SavedRacePlan(Track, Car, Saved)
            {
                Minutes = 90, QualiMinutes = 20, TankL = 84.8, Strategy = Strategy.FullThenEvenSpare, StopLaps = [25], StopTyres = [false],
            },
        ],
    };

    /// <summary>The 12-29 briefing's rows he could race (debrief, "The briefing"): Save a stop, 25 and 26 laps, a fuel-only stop of 81.4 L,
    /// its costed twin the same; Full, then even with spare, 25, 19, 7.</summary>
    private static readonly StrategyLine[] Lines =
    [
        new(Strategy.OneStopFewer, 109.24, [25, 26], [84.8, 81.4], [new StopCost(81.4, false, 54)], 5625.2) { Costed = true },
        new(Strategy.FullThenEvenSpare, 108.77, [25, 19, 7], [84.8, 63, 25], [new StopCost(63, false, 47), new StopCost(25, false, 33)], 5627.1),
    ];

    private static readonly BriefingAsk Ask = new(Track, Car, null, 90);

    /// <summary>Race this on Save a stop (costed), confirmed, as at 19:06 (log: "OneStopFewer (costed), confirmed").</summary>
    private static SomaSettings RaceThisSaveAStop() =>
        WebUi.Picked(Before(), Ask, new WebUi.StrategyChoice(Strategy.OneStopFewer, Confirmed: true, Costed: true), Lines, Picked);

    /// <summary>A1 (his clip 20:05: "It said Full, then even with spare, one stop. That is a two-stop strategy"): Race this changed
    /// the strategy but not the plan saved for 90 minutes, and the grid races the saved plan. Now the pick is the plan's, stops and all.</summary>
    [Fact]
    public void RaceThisIsThePlanTheGridSays()
    {
        SomaSettings after = RaceThisSaveAStop();
        SavedRacePlan? plan = SavedRacePlan.For(after.RacePlans, Track, Car, new RaceLength(null, 90));
        Assert.Equal("Plan: Save a stop, one stop, lap 25, fuel only", plan?.GridCall()?.ToSpeech());
        Assert.True(plan?.Costed);
        Assert.Equal(Picked, plan?.PickedUtc);
    }

    /// <summary>A pick not confirmed, or a strategy the briefing doesn't show, leaves the saved plan as it was; so does a pick for
    /// another race length.</summary>
    [Fact]
    public void OnlyAConfirmedPickOfThisLengthChangesThePlan()
    {
        SomaSettings before = Before();
        Assert.Equal(before.RacePlans, WebUi.Picked(before, Ask, new WebUi.StrategyChoice(Strategy.OneStopFewer, Confirmed: false, Costed: true), Lines, Picked).RacePlans);
        Assert.Equal(before.RacePlans, WebUi.Picked(before, Ask, new WebUi.StrategyChoice(Strategy.AggressiveTwo, Confirmed: true), Lines, Picked).RacePlans);
        Assert.Equal(before.RacePlans, WebUi.Picked(before, Ask with { Minutes = 60 }, new WebUi.StrategyChoice(Strategy.OneStopFewer, Confirmed: true, Costed: true), Lines, Picked).RacePlans);
    }

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "soma-motegi-" + Guid.NewGuid().ToString("N"));

    public MotegiRaceTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>The race replayed through the pipeline with his settings after Race this: on the grid it says Save a stop's plan.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void TheGridSaysTheStrategyHePicked()
    {
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            return; // full recordings are local only
        }
        var store = new SettingsStore(Path.Combine(_dir, "settings.json"));
        store.Update(RaceThisSaveAStop());
        RacePlanFact? said = null;
        var pipeline = new Pipeline(new Player(Program.Constants), store, (_, _) => { }, (fact, _) => said ??= fact as RacePlanFact)
        {
            NameDrivers = false,
        };
        foreach (Frame frame in new RecordingLoader(dir).Frames().TakeWhile(_ => said is null))
        {
            pipeline.Handle(frame);
        }
        Assert.StartsWith("Plan: Save a stop, one stop, lap 25, fuel only", said?.ToSpeech(), StringComparison.Ordinal);
    }

    /// <summary>A2 (his clip 20:47: "I don't need an update on the car ahead if the car ahead didn't switch during the overtake ...
    /// like somebody ahead disconnected, I gain a position"): P23 to P22 at 2582 s and P22 to P21 at 2640 s with Woodmansee (car 35)
    /// ahead all along, and "P21 Woodmansee ahead" (2587 s), "P20 Woodmansee ahead" (2650 s) were said. His pass on car 20 at 2451 s
    /// still is: "Gap to P22 ahead is 6.0 seconds" (2456 s), and so is his pass on Woodmansee at 2682 s ("Gap to P19 ahead", 2687 s).</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void AGainWithTheSameCarAheadIsntAPass()
    {
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            return; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        var passes = new List<(double T, int Ahead)>();
        foreach (Frame frame in new RecordingLoader(dir).Frames().Where(f => f.SessionNum == 2).TakeWhile(f => f.SessionTime < 2700))
        {
            session = Handler.OnFrame(session, frame, player).Session;
            if (player.NewPass is { } pass && session.PlayerCar is { } me)
            {
                passes.Add((frame.SessionTime, session.Positions.GetValueOrDefault(me.Position - 1, -1)));
            }
        }
        Assert.Contains(passes, p => p.T is > 2450 and < 2460 && p.Ahead == 35);
        Assert.DoesNotContain(passes, p => p.T is > 2575 and < 2680);
        Assert.Contains(passes, p => p.T is > 2680 and < 2700 && p.Ahead == 32);
    }

    /// <summary>A3, 20:22 (his clip 20:23: "Missed that last call"): "6 prototypes approaching, 3 seconds" had no clip, took 1.9 s to render,
    /// and the spotter cut it as the first car came by; said again, "2 seconds" took 1.8 s and was cut again. Every count of a car coming
    /// in the race (a faster class; a hot lap in practice) is a clip made at start-up now, as said and after another call.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void EveryCarComingLineIsRenderedAhead()
    {
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            return; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        var said = new HashSet<string>(StringComparer.Ordinal);
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            foreach (EventFact fact in packet.EventFacts.Where(CallScheduler.IsCarComing))
            {
                said.Add(fact.ToSpeech());
                said.Add((fact is ApproachFact { First: false } count ? count with { Interrupted = true } : fact).ToSpeech());
            }
        }
        HashSet<string> clips = [.. CountdownPhrases.All()];
        Assert.Contains("6 prototypes approaching, 3 seconds", said);
        List<string> rendered = [.. said.Where(line => !clips.Contains(line)).Order(StringComparer.Ordinal)];
        Assert.True(rendered.Count == 0, string.Join(" | ", rendered));
    }

    /// <summary>A3, 20:49:49 to 20:50:11: "2 prototypes approaching, 4 seconds" and "3 seconds" waited behind four engineer lines (too late to
    /// box ahead of the leader, the leader laps you, the fuel window, slowest ahead), 6.5 and 7.8 s late. A car coming cuts off an engineer
    /// line now and goes before any waiting; the spotter still cuts off anything, and nothing cuts the spotter or another count.</summary>
    [Theory]
    [InlineData(Speaker.Engineer, Speaker.CarComing, true)]
    [InlineData(Speaker.Engineer, Speaker.Spotter, true)]
    [InlineData(Speaker.CarComing, Speaker.Spotter, true)]
    [InlineData(Speaker.Spotter, Speaker.Spotter, true)]
    [InlineData(Speaker.Spotter, Speaker.CarComing, false)]
    [InlineData(Speaker.CarComing, Speaker.CarComing, false)]
    [InlineData(Speaker.CarComing, Speaker.Engineer, false)]
    [InlineData(Speaker.Spotter, Speaker.Engineer, false)]
    [InlineData(Speaker.Engineer, Speaker.Engineer, false)]
    internal void ACarComingCutsOnlyTheEngineer(Speaker playing, Speaker next, bool cuts) => Assert.Equal(cuts, AudioOut.Cuts(playing, next));

    /// <summary>The calls that go first: a car coming up behind him, counted; not the engineer lines it waited behind at 20:50.</summary>
    [Fact]
    public void OnlyACarComingGoesFirst()
    {
        Assert.True(CallScheduler.IsCarComing(new ApproachFact(4, First: true, 7, 2, Session.Prototype)));
        Assert.True(CallScheduler.IsCarComing(new BlueFact(1, 3, First: true)));
        Assert.True(CallScheduler.IsCarComing(new HotLapFact(5, First: true)));
        Assert.False(CallScheduler.IsCarComing(new LappedAheadFact(1, 3, [])));
        Assert.False(CallScheduler.IsCarComing(new SlowestAheadFact(13, 0)));
        Assert.False(CallScheduler.IsCarComing(new FlagsChangedFact(SessionFlags.Debris)));
    }
}
