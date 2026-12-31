namespace Soma.Tests;

/// <summary>His Motegi race of 12-29 (`20261229-190919`, this PC only: 90 minutes, his Merc GT3 among prototypes, two cautions back
/// to back) and what the debrief asked to check in it (docs/debriefs/motegi-2026-12-29.md, A5 to A7). Session times.</summary>
public class MotegiRaceTests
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
}
