namespace Soma.Tests;

/// <summary>A car he's racing pits around him (his, 12-24), worked out by hand. A 5000 m lap in 100 s (50 m/s); pit entry at 95 %,
/// the boxes on the line, pit exit at 5 %: 500 m at the limit, 20 m/s, is 25 s. 40 laps, 2 L a lap, a 60 L tank (30 laps).
/// His stop: he halts at 17.5 s, fuel starts 2 s later at 2.5 L/s for 8 s, he goes 2 s after it, so 4 s and 0.8 s a lap; he's out at
/// 54.5 s less 12.5 s, and back at pit exit at 142 s and 242 s. The other car goes in on its 13th lap: 17 laps left in the tank,
/// 27 to the flag, so 10 laps of fuel: 12 s stopped, out 37 s after it went in.</summary>
public class CarPitsTests
{
    private const double LengthM = 5000, In = 0.95, Exit = 0.05, LaneS = 25, FuelOnlyS = 12, PassesExitAtS = 242;

    private sealed record Scene(double AheadS, double StopS)
    {
        /// <summary>How long he stops himself, and whether it was for tyres.</summary>
        public double MyStopS { get; init; } = 12;
        public bool MyTyres { get; init; }
        public int LapsDown { get; init; }
        public bool Caution { get; init; }
        public bool Oval { get; init; }
        public int ClassId { get; init; } = 1;
        public string Tag { get; init; } = "";
        public double OverdueS { get; init; } = CarPitsWatch.DefaultOverdueS;

        /// <summary>He sits in his box this long after his stop is done.</summary>
        public double WaitS { get; init; }

        /// <summary>The other car's pit-road flag goes off for a second, half a second after it goes in and before it's out.</summary>
        public bool Flickers { get; init; }

        /// <summary>The other car's own flag, on until <see cref="FlagForS"/> after it goes in.</summary>
        public SessionFlags Flag { get; init; }
        public double FlagForS { get; init; }
    }

    /// <summary>Laps driven at <paramref name="t"/> by a car that goes in at <paramref name="inAt"/>, at 95 % of lap <paramref name="lap"/>.</summary>
    private static double Laps(double t, double inAt, double stopS, int lap)
    {
        double since = t - inAt;
        double metres = since <= 0 ? since * 50
            : since <= LaneS / 2 ? since * 20
            : since <= (LaneS / 2) + stopS ? 250
            : since <= LaneS + stopS ? (since - stopS) * 20
            : 500 + ((since - stopS - LaneS) * 50);
        return lap + In + (metres / LengthM);
    }

    private static Car Moved(Car? before, int idx, double t, double laps, int classId)
    {
        double dist = laps % 1;
        bool pit = dist is >= In or <= Exit && PitNow(laps, idx);
        var now = new Car(idx, idx + 7, 0, t, pit ? TrackSurface.ApproachingPits : TrackSurface.OnTrack, dist, (int)laps) { OnPitRoad = pit, EstTimeS = dist * 100, ClassId = classId };
        if (before is null)
        {
            return now;
        }
        before.HandleFrame(now);
        return before;
    }

    /// <summary>Only the visits of this scene are on pit road: his at the end of lap 10, the other's at the end of its lap there.</summary>
    private static bool PitNow(double laps, int idx) => idx == 0 ? laps is >= 10.95 and <= 11.05 : (laps % 1 >= In || laps % 1 <= Exit) && s_otherInPits;

    [ThreadStatic]
    private static bool s_otherInPits;

    private static List<(double T, CarPitsFact Fact)> Run(Scene scene)
    {
        var watch = new CarPitsWatch { OverdueS = scene.OverdueS };
        var cars = new Dictionary<int, Car>();
        var said = new List<(double, CarPitsFact)>();
        double otherIn = PassesExitAtS + scene.MyStopS + scene.WaitS - 12 - LaneS - FuelOnlyS - scene.AheadS;
        for (int i = 0; i <= 3200; i++)
        {
            double t = i / 10.0;
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: SessionType.Race);
            (session.SessionTime, session.State, session.TrackLengthM, session.PlayerInCar) = (t, SessionState.Racing, LengthM, true);
            (session.PriorPitExitPct, session.PriorPitExitEstS, session.UnderCaution) = (Exit, 5, scene.Caution);
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: LengthM, PitSpeedLimitKph: 72, IsOval: scene.Oval, AltAssetTag: scene.Tag), [], [], EstLapTimeS: 100, FuelMaxL: 60);
            double mine = Laps(t, 5, scene.MyStopS + scene.WaitS, 10);
            (session.DurationType, session.SessionLapsRemain) = (DurationType.Laps, 40 - (int)mine);
            session.InPitStall = t >= 17.5 && t < 17.5 + scene.MyStopS + scene.WaitS;
            session.SpeedMs = session.InPitStall ? 0 : 20;
            session.FuelLevelL = 30 + (Math.Clamp(t - 19.5, 0, 8) * 2.5);
            session.TireSetsUsed = scene.MyTyres && t >= 28 ? 2 : 1;
            double outAt = otherIn + LaneS + scene.StopS;
            s_otherInPits = t >= otherIn && t <= outAt && !(scene.Flickers && (InSecond(t - otherIn - 0.5) || InSecond(outAt - 0.5 - t)));
            session.Cars[0] = cars[0] = Moved(cars.GetValueOrDefault(0), 0, t, mine, 1);
            session.Cars[1] = cars[1] = Moved(cars.GetValueOrDefault(1), 1, t, Laps(t, otherIn, scene.StopS, 12 - scene.LapsDown), scene.ClassId);
            cars[1].Flags = t < otherIn + scene.FlagForS ? scene.Flag : SessionFlags.None;
            if (watch.Update(session, litresPerLap: 2) is { } fact)
            {
                said.Add((t, fact));
            }
        }
        return said;
    }

    private static bool InSecond(double s) => s is >= 0 and < 1;

    private static List<string> Said(Scene scene) => [.. Run(scene).Select(s => s.Fact.ToSpeech())];

    [Theory]
    [InlineData(2, "P8 has entered pits. He will exit 2 seconds ahead of you if he doesn't take tires", "P8 is leaving his box. He will exit 2 seconds ahead of you, no new tires")]
    [InlineData(-1, "P8 has entered pits. He will exit 1 second behind you if he doesn't take tires", "P8 is leaving his box. He will exit 1 second behind you, no new tires")]
    [InlineData(0, "P8 has entered pits. He will exit right with you if he doesn't take tires", "P8 is leaving his box. He will exit right with you, no new tires")]
    public void ACarComingOutAroundHimOnFuelIsSaidGoingInAndLeaving(double aheadS, string goingIn, string leaving) =>
        Assert.Equal([goingIn, leaving], Said(new Scene(aheadS, FuelOnlyS)));

    [Theory]
    [InlineData(4)]
    [InlineData(-4)]
    public void FurtherThanThreeSecondsEitherWayIsNot(double aheadS) => Assert.Empty(Said(new Scene(aheadS, FuelOnlyS)));

    [Fact]
    public void ACarHeWasWarnedOfThatTakesTyresIsSaidOnceItsFuelIsIn()
    {
        List<(double T, CarPitsFact Fact)> said = Run(new Scene(2, FuelOnlyS + 20));
        Assert.Equal(["P8 has entered pits. He will exit 2 seconds ahead of you if he doesn't take tires", "P8 is taking tires, we'll keep an eye on him"],
            said.Select(s => s.Fact.ToSpeech()));
        Assert.InRange(said[1].T - said[0].T, 12.5 + 12 + 4 - 0.3, 12.5 + 12 + 4 + 0.3);
    }

    [Fact]
    public void OnTyresHimselfTheSameStopIsNoThreat() =>
        Assert.Equal(CarPitsMoment.Entered, Assert.Single(Run(new Scene(2, FuelOnlyS + 20) { MyTyres = true })).Fact.Moment);

    /// <summary>Fuel only would have it 22 s ahead of him: said once it's on tyres, and as it leaves.</summary>
    [Fact]
    public void ACarThatTyresBringOutNearHimIsSaid() =>
        Assert.Equal(["P8 is taking tires. He will exit 1 second ahead of you", "P8 is leaving his box. He will exit 1 second ahead of you, on fresh tires"],
            Said(new Scene(22, FuelOnlyS + BoxAheadWatch.DefaultTyresS)));

    /// <summary>Monza, 12-18: car 12 stopped 10 s longer than its fuel, was placed as if on four, and came out 12 s from there.</summary>
    [Fact]
    public void AStopHalfwayToFourTyresIsNotPlacedAsFour() => Assert.Empty(Said(new Scene(22, FuelOnlyS + 10)));

    [Fact]
    public void LessFuelThanToTheFlagStopsAgain() =>
        Assert.Equal("P8 is leaving his box. He will exit 1 second ahead of you, and he stops again", Run(new Scene(-1, 10) { OverdueS = 1 })[^1].Fact.ToSpeech());

    [Fact]
    public void ACarALapDownIsNot() => Assert.Empty(Said(new Scene(1, FuelOnlyS) { LapsDown = 1 }));

    [Fact]
    public void AnotherClassIsNot() => Assert.Empty(Said(new Scene(1, FuelOnlyS) { ClassId = 2 }));

    [Fact]
    public void NorUnderACaution() => Assert.Empty(Said(new Scene(1, FuelOnlyS) { Caution = true }));

    [Fact]
    public void NorOnAnOval() => Assert.Empty(Said(new Scene(1, FuelOnlyS) { Oval = true }));

    /// <summary>A stop-and-go isn't his stop: he still has one to make.</summary>
    [Fact]
    public void NorBeforeHisOwnStop() => Assert.Empty(Said(new Scene(1, FuelOnlyS) { MyStopS = 9 }));

    /// <summary>Monza, 12-18: car 10's pit-road flag went on and off as it went in and as it came out, and it was said three times.</summary>
    [Fact]
    public void AFlickeringPitRoadFlagIsOneVisit() =>
        Assert.Equal([CarPitsMoment.Entered, CarPitsMoment.Leaving], Run(new Scene(2, FuelOnlyS) { Flickers = true }).Select(s => s.Fact.Moment));

    /// <summary>Glen, 12-20: he sat 210 s past his fuel, and every car after it was worked out as if it would too. His 2 s after
    /// the fuel becomes the usual 1, so the car is out a second sooner than it is: 3 ahead for 2.</summary>
    [Fact]
    public void AWaitInHisBoxIsNotWhatAStopTakes() =>
        Assert.Equal("P8 has entered pits. He will exit 3 seconds ahead of you if he doesn't take tires", Said(new Scene(2, FuelOnlyS) { WaitS = 30 })[0]);

    /// <summary>Road America, 12-24: Ahsan had a black flag, stood still for it, and "is taking tires. He will exit right with you" was 115 s
    /// out. Four tyres would bring this one out near him too; it's held for a flag, so how long it stops isn't known until it goes.</summary>
    [Theory]
    [InlineData(SessionFlags.Black, 200)]
    [InlineData(SessionFlags.Black, 20)] // served, then its service
    [InlineData(SessionFlags.Meatball, 200)]
    public void ACarHeldForAFlagIsNotTakingTyres(object flag, double flagForS) =>
        Assert.Equal(["P8 is leaving his box. He will exit 1 second ahead of you"],
            Said(new Scene(22, FuelOnlyS + BoxAheadWatch.DefaultTyresS) { Flag = (SessionFlags)flag, FlagForS = flagForS }));

    [Fact]
    public void NorSaidGoingInOnFuelOnly() =>
        Assert.Equal(["P8 is leaving his box. He will exit 2 seconds ahead of you"], Said(new Scene(2, FuelOnlyS) { Flag = SessionFlags.Black, FlagForS = 200 }));

    private static readonly StraightWindow[] s_straight = [new(0.5, 0.7)];

    /// <summary>His car at <paramref name="dist"/>, a straight from 50 % of the lap; car 1 on pit road or off it.</summary>
    private static Session On(double t, double dist, bool inPits)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: SessionType.Race);
        session.SessionTime = t;
        session.Cars[0] = new Car(0, 7, 0, t, TrackSurface.OnTrack, dist, 5);
        session.Cars[1] = new Car(1, 8, 0, t, TrackSurface.ApproachingPits, 0, 5) { OnPitRoad = inPits };
        return session;
    }

    private static CarPitsFact Held(CarPitsMoment moment) => new(moment, 1, 8, 2, StopKind.Unknown, new CarExit(40, 6, 0));

    [Fact]
    public void WaitingForAStraightOnlyTheNewestOfACarIsSaid()
    {
        var queue = new WindowQueue();
        queue.Hold(Held(CarPitsMoment.Entered), 0);
        queue.Hold(Held(CarPitsMoment.TakingTyres), 5);

        Assert.Null(queue.Due(On(6, 0.1, inPits: true), s_straight, alongside: false));
        Assert.Equal(CarPitsMoment.TakingTyres, Assert.IsType<CarPitsFact>(Assert.Single(queue.Waiting)).Moment);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, false)]
    public void WaitingForAStraightAFlickerKeepsItAndACarThatHasLeftDoesNot(double offAtS, bool kept)
    {
        var queue = new WindowQueue();
        queue.Hold(Held(CarPitsMoment.Entered), 0);

        Assert.Null(queue.Due(On(offAtS, 0.1, inPits: false), s_straight, alongside: false));
        Assert.Equal(kept, queue.Waiting.Any());
    }

    /// <summary>IMSA: four tyres in 12 s go on with 12 s of fuel, so the length of the stop hides them.</summary>
    [Fact]
    public void WhereTyresGoOnWithTheFuelNothingIsSaidOfThem() =>
        Assert.Equal(["P8 has entered pits. He will exit 2 seconds ahead of you", "P8 is leaving his box. He will exit 2 seconds ahead of you"],
            Said(new Scene(2, FuelOnlyS) { Tag = "IMSA" }));

    /// <summary>pocono_caution, an oval (his, 12-28: "yes ovals too"): under the caution the field pits on its lap 8 with him
    /// (car 21, out at 762 s), car 13 first, in at 722.6 s before any car has shown where pit exit is; car 10 comes in again on
    /// its lap 9, at 846.6 s. Car 3 goes in with him and stands 114 s: out a lap after him, its stop is still his lap 8 (7 done).
    /// Every car keeps its last stop: its laps done leaving, and his going in. Car 12 never stops, car 27 is still in at the end:
    /// none. Most stood 5 to 6 s, a splash: kept, under a service's 10 s.</summary>
    [Fact]
    public void EveryCarKeepsItsLastStopOnAnOval()
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        foreach (Frame frame in Recordings.Loader("pocono_caution").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
        }
        (int, int)? Of(int idx) => player.CarPits.LastStopOf(idx) is { } stop ? (stop.Laps, stop.HisLaps) : null;
        Assert.Equal((8, 7), Of(21));
        Assert.Equal((8, 7), Of(13));
        Assert.Equal((9, 8), Of(10));
        Assert.Equal((8, 7), Of(3));
        Assert.Null(Of(12));
        Assert.Null(Of(27));
        string? StopSaid(int idx) => CarSaid.LastStop(new AskNow(session!, player, session!.Cars[idx], "", 0));
        Assert.Equal("pit 1 lap after you", StopSaid(10)); // no kind: his own 6 s splash doesn't time a fill
        Assert.Equal("pit the same lap as you", StopSaid(3));
        Assert.Equal("no stop yet", StopSaid(12));
        Assert.Equal("1 lap since its stop", CarSaid.LapsSince(player.CarPits.LastStopOf(10)!, session!.Cars[10].EventLapsCompleted));
    }
}
