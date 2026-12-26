namespace Soma.Tests;

/// <summary>A car leaving the pits as he gets there (his, 12-24), worked out by hand. A 3600 m lap he runs in 60 s (60 m/s);
/// pit exit at 5 % (180 m past the line), the first turn at 15 %, 360 m on: 6 s for him. The other car's box is at the line;
/// it sets off at 1 s, does 20 m/s (the limit) and is at pit exit at 10 s, then pulls 3.8 m/s² and takes 9.5 s to the turn: he
/// gains 3.5 s on it by then.</summary>
public class PitExitTests
{
    private const double LengthM = 3600, Exit = 0.05, Turn = 0.15, OutAtS = 10;

    /// <summary>Where the leaving car is, in metres from the line.</summary>
    private static double Leaving(double t) => t switch
    {
        <= 1 => 0,
        <= OutAtS => 20 * (t - 1),
        _ => 180 + (20 * (t - OutAtS)) + (1.9 * (t - OutAtS) * (t - OutAtS)),
    };

    private sealed record Scene(double HeIsThereAtS)
    {
        public int Leaving { get; init; } = 1;
        public bool Boxed { get; init; } = true;
        public bool Caution { get; init; }
        public bool HisOutLap { get; init; }
        public bool Oval { get; init; }

        /// <summary>iRacing hasn't placed the cars leaving: no timed lap.</summary>
        public bool Unplaced { get; init; }
        public double[] Turns { get; init; } = [Turn, 0.4];

        /// <summary>Not sent by iRacing between these times.</summary>
        public (double From, double To) Unseen { get; init; } = (-1, -1);
    }

    private static Car Moved(Car? before, int idx, double t, double dist, bool pitRoad, TrackSurface surface)
    {
        var now = new Car(idx, idx + 1, 0, t, surface, dist, 5) { OnPitRoad = pitRoad };
        if (before is null)
        {
            return now;
        }
        before.HandleFrame(now);
        return before;
    }

    /// <summary>Every call over 20 s, ten frames a second, with when it was said.</summary>
    private static List<(double T, string Said)> Said(Scene scene)
    {
        var watch = new PitExitWatch { Turns = scene.Turns };
        var cars = new Dictionary<int, Car>();
        var said = new List<(double, string)>();
        for (int i = 0; i <= 200; i++)
        {
            double t = i / 10.0;
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: SessionType.Practice);
            session.SessionTime = t;
            session.TrackLengthM = LengthM;
            session.PlayerInCar = true;
            session.PriorPitExitPct = Exit;
            session.UnderCaution = scene.Caution;
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: LengthM, PitSpeedLimitKph: 72, IsOval: scene.Oval), [], [], 0, EstLapTimeS: 60);
            double his = (((Exit + ((t - scene.HeIsThereAtS) / 60)) % 1) + 1) % 1;
            // His out lap: on pit road for the first frame.
            session.Cars[0] = cars[0] = Moved(cars.GetValueOrDefault(0), 0, t, his, scene.HisOutLap && i == 1, TrackSurface.OnTrack);
            for (int c = 1; c <= scene.Leaving && !(t >= scene.Unseen.From && t <= scene.Unseen.To); c++)
            {
                double at = Leaving(t - ((c - 1) * 0.5)) / LengthM; // half a second apart
                bool pitRoad = at < Exit;
                TrackSurface surface = !pitRoad ? TrackSurface.OnTrack : at <= 0 && scene.Boxed ? TrackSurface.InPitStall : TrackSurface.ApproachingPits;
                cars[c] = Moved(cars.GetValueOrDefault(c), c, t, at, pitRoad, surface);
            }
            foreach ((int idx, Car car) in cars)
            {
                (scene.Unplaced && idx > 0 ? session.Unplaced : session.Cars)[idx] = car;
            }
            if (watch.Update(session) is { } fact)
            {
                said.Add((t, fact.ToSpeech()));
            }
        }
        return said;
    }

    [Theory]
    [InlineData(14.5, "Car exiting pits, ahead of you", 9.5)] // 4.5 s in front at the exit, 1 s at the turn
    [InlineData(12, "Car exiting pits, you're closing fast", 7)] // 2 s in front, 1.5 s behind him by the turn
    [InlineData(10.2, "Car exiting pits, beside you", 5.2)]
    [InlineData(9.8, "Car exiting pits, beside you", 4.8)]
    public void ACarHeWouldMeetIsSaidFiveSecondsOut(double heIsThereAtS, string words, double at)
    {
        (double t, string said) = Assert.Single(Said(new Scene(heIsThereAtS)));
        Assert.Equal(words, said);
        Assert.InRange(t, at - 0.15, at + 0.15);
    }

    [Theory]
    [InlineData(9)] // he's a second past pit exit when it comes out
    [InlineData(16)] // it's still 2.5 s in front at the turn
    public void ACarHeWontMeetIsnt(double heIsThereAtS) => Assert.Empty(Said(new Scene(heIsThereAtS)));

    [Fact]
    public void ACarOnItsWayToItsBoxIsntLeaving()
    {
        // Never in its box as far as anyone knows: said only once it's out, at 10 s.
        (double t, string said) = Assert.Single(Said(new Scene(12) { Boxed = false }));
        Assert.Equal("Car exiting pits, you're closing fast", said);
        Assert.InRange(t, 9.9, 10.2);
    }

    /// <summary>12-25: in practice and qualifying, a car leaving for its first laps.</summary>
    [Fact]
    public void ACarWithNoTimedLapYetIsStillThere() =>
        Assert.Equal("Car exiting pits, you're closing fast", Assert.Single(Said(new Scene(12) { Unplaced = true })).Said);

    [Fact]
    public void SeveralAtOnceAreOneCall() =>
        Assert.Equal("2 cars exiting pits, you're closing fast", Assert.Single(Said(new Scene(12) { Leaving = 2 })).Said);

    [Fact]
    public void ACarUnseenForAMomentIsStillLeaving()
    {
        (double t, string said) = Assert.Single(Said(new Scene(12) { Unseen = (6, 9.5) }));
        Assert.Equal("Car exiting pits, you're closing fast", said);
        Assert.InRange(t, 9.5, 9.8);
    }

    [Fact]
    public void NotOnOvalsUnderCautionNorOnHisOwnOutLap()
    {
        Assert.Empty(Said(new Scene(12) { Oval = true }));
        Assert.Empty(Said(new Scene(12) { Caution = true }));
        Assert.Empty(Said(new Scene(12) { HisOutLap = true }));
    }

    [Fact]
    public void WithoutTheTurnsItGoesByTheExitLine()
    {
        Assert.Equal("Car exiting pits, ahead of you", Assert.Single(Said(new Scene(11.9) { Turns = [] })).Said);
        Assert.Empty(Said(new Scene(13) { Turns = [] }));
    }

    [Fact]
    public void ACarPullingOutTakesLongerThanAtTheLimit()
    {
        Assert.Equal(9, PitExitWatch.DriveS(180, 20, 20), 6);
        // From a stop: 3.64 s and 36.4 m up to 20 m/s, then the rest at it.
        Assert.Equal(3.636 + ((180 - 36.36) / 20), PitExitWatch.DriveS(180, 0, 20), 2);
        Assert.Equal(1, PitExitWatch.DriveS(2.75, 0, 20), 6);
    }

    [Fact]
    public void HisTimeAheadFollowsTheSpeedHeDroveIt()
    {
        // Half the lap at 40 s a lap, half at 80: 20 s and 40 s; a place he hasn't driven goes by the lap given.
        var clock = new LapClock();
        Assert.Equal(30, clock.Between(0.25, 0.75, 60), 6);
        double t = 0;
        for (double dist = 0.0; dist < 2; dist += 0.001)
        {
            t += dist % 1 < 0.5 ? 0.04 : 0.08;
            clock.Update(t, dist % 1, true);
        }
        Assert.Equal(10 + 20, clock.Between(0.25, 0.75, 60), 1);
        Assert.Equal(8 + 4, clock.Between(0.9, 0.1, 60), 1); // across the line
    }

    [Fact]
    public void EveryPhraseHasAClip()
    {
        List<string> all = [.. PitExitPhrases.All()];
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Contains(new PitExitFact(40, PitExitPlace.Ahead).ToSpeech(), all);
    }
}
