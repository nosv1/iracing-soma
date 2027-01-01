namespace Soma.Tests;

/// <summary>His Motegi race of 12-29 (`20261229-190919`, this PC only: 90 minutes, his Merc GT3 among prototypes, two cautions back
/// to back) and what the debrief asked to check in it (docs/debriefs/motegi-2026-12-29.md, A5 to A7). Session times.</summary>
public class MotegiChecksTests
{
    private const string Name = "20261229-190919";

    /// <summary>The prototype that sat stopped off track (A5) and Woodmansee, who went off twice ahead of him (A6).</summary>
    private const int StoppedPrototype = 19, Woodmansee = 35;

    /// <summary>What was said in the race, and each car's last stop Soma knew of at <see cref="StopsAtS"/> (lap 42 of 43).</summary>
    private sealed record Race(List<(double T, EventFact Fact)> Heard, Dictionary<int, CarLastStop> Stops);

    private const double StopsAtS = 5500;

    private static readonly Lazy<Race?> Replayed = new(Replay);

    private static List<(double T, EventFact Fact)>? Heard => Replayed.Value?.Heard;

    private static Race? Replay()
    {
        if (!Recordings.Full().TryGetValue(Name, out string? dir))
        {
            return null; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        var heard = new List<(double, EventFact)>();
        Dictionary<int, CarLastStop>? stops = null;
        foreach (Frame frame in new RecordingLoader(dir).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            if (session.IsRace)
            {
                heard.AddRange(packet.EventFacts.Select(f => (session.SessionTime, f)));
                stops ??= session.SessionTime >= StopsAtS
                    ? Enumerable.Range(0, IrsdkVars.CarSlots).Where(i => player.CarPits.LastStopOf(i) is not null).ToDictionary(i => i, i => player.CarPits.LastStopOf(i)!)
                    : null;
            }
        }
        return new Race(heard, stops ?? []);
    }

    /// <summary>The caution (from 2805.5 s) stopped his class's start until its leader went again (a slower class, 12-13), and the
    /// cars' stops were wiped as if the race hadn't begun: Soma kept 6 of the race's stops, races.db has 39 for 34 cars (34 kept
    /// now). Woodmansee (car 35) stopped twice, the second with 30 laps done: that one is his last.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void ACautionKeepsTheStopsMadeBeforeIt()
    {
        if (Replayed.Value is not { } race)
        {
            return;
        }
        Assert.True(race.Stops.Count >= 34, $"{race.Stops.Count} cars with a stop: {string.Join(", ", race.Stops.Keys)}");
        Assert.Equal(30, race.Stops.GetValueOrDefault(Woodmansee)?.Laps);
    }

    /// <summary>A5 (his: "that prototype was on the side of the road after an incident"): prototype 19 sat off track at 0 m/s from
    /// 1959 s; he drove past it at 1966 s, and at 1965.9 s, 0.1 s ahead of it, "Prototype approaching, 1 second" (20:36:18). It
    /// had been seen beyond the window a lap before, so the count took it as coming the moment it was behind him. A car under 15 m/s
    /// (the yellow's stopped or crawling) isn't coming: back on the road at 1968 s (3 m/s), it's counted from 1970.1 s, at 15 m/s
    /// and 3.2 s behind ("Prototype approaching, 3 seconds"), and closed from 4.7 s once up to speed.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void AStoppedCarHeDrivesPastIsNotApproaching()
    {
        if (Heard is not { } heard)
        {
            return;
        }
        Assert.DoesNotContain(heard, h => h.T is > 1955 and < 1970 && h.Fact is ApproachFact { CarIdx: StoppedPrototype });
    }

    /// <summary>A6 (his: "the guy really spun out, so we need to be aware about the facts being called"): Woodmansee, P20, went off
    /// 184 to 235 m ahead of him at 2580 s (7 m/s), inside the yellow's 600 m, and lost 4.5 s: 6.45 s ahead at the line, 1.7 s at
    /// the next. That next line, 2673.7 s, said "Faster than Woodmansee by 0.4 seconds, gap 1.7, you'll catch them next lap"
    /// (20:48:12): his last lap 110.21 s against Woodmansee's typical 110.63 (the off lap, 114.99, trimmed), the catch from the gap
    /// the off took. A car within 10 s that went off and crawled (under 15 m/s) in the last lap isn't a catch, in sight or not. (It
    /// was heard as Woodmansee spun again, 15 to 37 m ahead at 2680 s; he passed Woodmansee at 2682 s.)</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void ACarThatWentOffInSightIsNotACatchForALap()
    {
        if (Heard is not { } heard)
        {
            return;
        }
        Assert.DoesNotContain(heard, h => h.T is > 2580 and < 2690 && h.Fact is CaughtFact { Gap.CarIdx: Woodmansee });
    }

    /// <summary>The rule above takes the catch, not the lap: at 2673.7 s he was still catching (0.4 s a lap on Woodmansee), so the
    /// cars ahead go on as before. Counted as a lap of managing instead, the quiet after 3 such laps came a lap early and took
    /// "Slowest ahead is P13, 0.7 quicker" (Holland, 0.4 s ahead, on the road throughout) at 4562.4 s, lap 33.</summary>
    [Fact]
    [Trait("Category", "Golden")]
    public void ACatchLeftOutForAnOffIsStillACatchingLap()
    {
        if (Heard is not { } heard)
        {
            return;
        }
        Assert.Contains(heard, h => h.T is > 4562 and < 4563 && h.Fact is SlowestAheadFact { Position: 13 });
        Assert.DoesNotContain(heard, h => h.T is > 2673 and < 2674 && h.Fact is SlowestAheadFact or GapFact);
    }
}
