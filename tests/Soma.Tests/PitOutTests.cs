namespace Soma.Tests;

/// <summary>Cars at the first turn as he comes out of the pits, and who he's come out with (his, 12-24), worked out by hand.
/// A 3600 m lap run in 60 s (60 m/s); his box at the line, pit exit at 5 % (180 m), the first turn at 15 %. He pulls away at
/// 1 s and does 20 m/s, the limit: at pit exit at 10 s, 3 s before it at 7 s. From there, 360 m at 3.8 m/s² takes
/// (√(20² + 2·3.8·360) − 20) / 3.8 = 9.48 s: he's at the turn at 19.48 s.</summary>
public class PitOutTests
{
    private const double LengthM = 3600, Exit = 0.05, Turn = 0.15, OutAtS = 10, AtTurnS = 19.48;

    private static double His(double t) => t switch
    {
        <= 1 => 0,
        <= OutAtS => 20 * (t - 1),
        _ => 180 + (20 * (t - OutAtS)) + (1.9 * (t - OutAtS) * (t - OutAtS)),
    };

    private sealed record Scene(params double[] AfterHimS)
    {
        public SessionType Type { get; init; } = SessionType.Practice;
        public SessionState State { get; init; } = SessionState.Racing;
        public bool Caution { get; init; }
        public bool Oval { get; init; }
        public double[] Turns { get; init; } = [Turn, 0.4];

        /// <summary>The other cars are on pit road on the first frame, so on their out lap.</summary>
        public bool TheirOutLap { get; init; }

        /// <summary>iRacing hasn't placed them: no timed lap.</summary>
        public bool Unplaced { get; init; }
    }

    private static Car Moved(Car? before, int idx, double t, double dist, bool pitRoad, TrackSurface surface)
    {
        var now = new Car(idx, idx + 1, 0, t, surface, dist, 5) { OnPitRoad = pitRoad, EstTimeS = dist * 60 };
        if (before is null)
        {
            return now;
        }
        before.HandleFrame(now);
        return before;
    }

    /// <summary>Every call over 25 s, ten frames a second, and the frames he was through the turn on.</summary>
    private static (List<(double T, string Said)> Said, List<double> Out) Run(Scene scene)
    {
        var exits = new PitExitWatch { Turns = scene.Turns };
        var watch = new PitOutWatch();
        var cars = new Dictionary<int, Car>();
        var said = new List<(double, string)>();
        var through = new List<double>();
        for (int i = 0; i <= 250; i++)
        {
            double t = i / 10.0;
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: scene.Type);
            session.SessionTime = t;
            session.State = scene.State;
            session.TrackLengthM = LengthM;
            session.PlayerInCar = true;
            session.PriorPitExitPct = Exit;
            session.UnderCaution = scene.Caution;
            session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: LengthM, PitSpeedLimitKph: 72, IsOval: scene.Oval), [], [], 0,
                EstLapTimeS: 60, PitStallPct: 0);
            double his = His(t) / LengthM;
            TrackSurface surface = his <= 0 ? TrackSurface.InPitStall : his < Exit ? TrackSurface.ApproachingPits : TrackSurface.OnTrack;
            session.Cars[0] = cars[0] = Moved(cars.GetValueOrDefault(0), 0, t, his, his < Exit, surface);
            for (int c = 1; c <= scene.AfterHimS.Length; c++)
            {
                double at = (((Turn + ((t - AtTurnS - scene.AfterHimS[c - 1]) / 60)) % 1) + 1) % 1;
                cars[c] = Moved(cars.GetValueOrDefault(c), c, t, at, scene.TheirOutLap && i == 1, TrackSurface.OnTrack);
                if (scene.Unplaced)
                {
                    session.Unplaced[c] = cars[c];
                }
                else
                {
                    session.Cars[c] = cars[c];
                }
            }
            if (watch.Update(session, UpdateExit(exits, session)) is { } fact)
            {
                said.Add((t, fact.ToSpeech()));
            }
            if (watch.JustOut)
            {
                through.Add(t);
            }
        }
        return (said, through);
    }

    private static PitExitSpot? UpdateExit(PitExitWatch exits, Session session)
    {
        exits.Update(session);
        return exits.Here;
    }

    [Theory]
    [InlineData(0.2, "Car coming, at turn 1 with you")]
    [InlineData(1.5, "Car coming, just behind you at turn 1")]
    [InlineData(-0.8, "Car coming, just ahead of you at turn 1")]
    public void ACarThereWithHimIsSaidThreeSecondsBeforePitExit(double afterHimS, string words)
    {
        (double t, string said) = Assert.Single(Run(new Scene(afterHimS)).Said);
        Assert.Equal(words, said);
        Assert.InRange(t, 6.8, 7.2);
    }

    [Theory]
    [InlineData(-1.5)] // close: decided 3 s out
    [InlineData(2.8)]
    [InlineData(30)]
    public void NobodyAtTheTurnIsClear(double afterHimS) => Assert.Equal("Pit exit clear", Assert.Single(Run(new Scene(afterHimS)).Said).Said);

    [Fact]
    public void SeveralAreOneCall() =>
        Assert.Equal("2 cars coming, at turn 1 with you", Assert.Single(Run(new Scene(0.2, 1.5, 4)).Said).Said);

    [Fact]
    public void AnotherTurnThanTheLapsFirstIsTheFirstTurn() =>
        Assert.Equal("Car coming, at the first turn with you", Assert.Single(Run(new Scene(0.2) { Turns = [0.03, Turn] }).Said).Said);

    [Fact]
    public void NotOnOvalsUnderCautionAloneNorOnTheGrid()
    {
        Assert.Empty(Run(new Scene(0.2) { Oval = true }).Said);
        Assert.Empty(Run(new Scene(0.2) { Caution = true }).Said);
        Assert.Empty(Run(new Scene(0.2) { Type = SessionType.LoneQualify }).Said);
        Assert.Empty(Run(new Scene(0.2) { Type = SessionType.Race, State = SessionState.ParadeLaps }).Said);
        Assert.Single(Run(new Scene(0.2) { Type = SessionType.Race }).Said);
    }

    [Fact]
    public void ACarOutOfThePitsItselfIsntComing() =>
        Assert.Equal("Pit exit clear", Assert.Single(Run(new Scene(0.2) { TheirOutLap = true }).Said).Said);

    [Fact]
    public void ClearIsSaidBeforeTheSpotterWouldSpeakUnlessACarIsClose()
    {
        Assert.InRange(Run(new Scene()).Said[0].T, 4.8, 5.2); // 5 s before pit exit
        Assert.InRange(Run(new Scene(2.8)).Said[0].T, 6.8, 7.2);
    }

    [Fact]
    public void ACarWithNoTimedLapYetIsStillThere() =>
        Assert.Equal("Car coming, at turn 1 with you", Assert.Single(Run(new Scene(0.2) { Unplaced = true }).Said).Said);

    [Fact]
    public void TheEngineersCueIsHimThroughTheTurn() => Assert.InRange(Assert.Single(Run(new Scene()).Out), 19.4, 19.7);

    [Fact]
    public void EveryPhraseHasAClip()
    {
        string[] clips = [.. PitOutPhrases.All()];
        Assert.Equal(clips.Length, clips.Distinct().Count());
        Assert.Contains(PitOutPhrases.Of(1, PitOutPlace.Behind, turnOne: true), clips);
        Assert.Contains(PitOutPhrases.Of(30, PitOutPlace.Ahead, turnOne: false), clips);
    }

    /// <summary>Him 8th at 20 % of lap 10; the others by seconds ahead of him on the road and laps done.</summary>
    private static string? Around(params (int Position, double AheadS, int Laps)[] others)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: SessionType.Race);
        session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: LengthM), [], [], 0, EstLapTimeS: 60);
        session.Cars[0] = new Car(0, 8, 0, session.SessionTime, TrackSurface.OnTrack, 0.2, 10) { ClassId = 1, EstTimeS = 12 };
        for (int i = 0; i < others.Length; i++)
        {
            double est = 12 + others[i].AheadS;
            session.Cars[i + 1] = new Car(i + 1, others[i].Position, 0, session.SessionTime, TrackSurface.OnTrack, est / 60, others[i].Laps)
            {
                ClassId = 1,
                EstTimeS = est,
            };
        }
        return AroundFact.Now(session, AroundFact.DefaultRangeS)?.ToSpeech();
    }

    [Fact]
    public void AnotherClassIsOnItsOwnClock()
    {
        // The line is behind him: him at 2 % of a 60 s lap (1.2 s on the clock), a prototype 40 s round, at 98 % (39.2 s).
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: SessionType.Race);
        DriverEntry Entry(int idx, int cls, double lapS) => new(idx, "", UserId: idx + 1, CarClassId: cls, CarClassName: cls == 1 ? "GT3" : "GTP", CarClassEstLapS: lapS);
        session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: LengthM), [], [Entry(0, 1, 60), Entry(1, 2, 40)], 0, EstLapTimeS: 60);
        session.Cars[0] = new Car(0, 8, 0, session.SessionTime, TrackSurface.OnTrack, 0.02, 10) { ClassId = 1, EstTimeS = 1.2 };
        session.Cars[1] = new Car(1, 1, 0, session.SessionTime, TrackSurface.OnTrack, 0.98, 12) { ClassId = 2, EstTimeS = 39.2 };
        Assert.Equal("You're P8, clear ahead, a prototype 2 seconds behind", AroundFact.Now(session, AroundFact.DefaultRangeS)?.ToSpeech());
    }

    [Fact]
    public void WhoIsAroundHimIsTheNearestEachWayOnTheRoad()
    {
        Assert.Equal("You're P8, P7 4 seconds ahead, P9 2 seconds behind", Around((7, 4.2, 10), (6, 8, 10), (9, -2.1, 10)));
        Assert.Equal("You're P8, a lapped car 1 second ahead, P1, a lap up, 3 seconds behind", Around((20, 0.8, 9), (1, -3, 11)));
        Assert.Equal("You're P8, P4, 3 laps up, 4 seconds ahead, clear behind", Around((4, 4, 13)));
        Assert.Equal("You're P8, clear ahead, P9 6 seconds behind", Around((7, 14, 10), (9, -6.3, 10)));
        Assert.Equal("You're P8, nobody around you", Around((7, 14, 10), (9, -11, 10)));
    }
}
