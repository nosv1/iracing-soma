namespace Soma.Tests;

/// <summary>A car next to him in the order that serves a black flag (his, 12-25). He's P5 on track; the other car goes in at 5 s and is out
/// at 35 s, a frame every tenth.</summary>
public class CarPenaltyTests
{
    private const double InS = 5, OutS = 35;

    private sealed record Scene(int Position = 4)
    {
        public double FlagFromS { get; init; }
        public int Places { get; init; } = CarPenaltyWatch.DefaultPlaces;
        public int ClassId { get; init; } = 1;
        public bool HeIsInThePits { get; init; }
        public SessionType Type { get; init; } = SessionType.Race;

        /// <summary>The pit-road flag goes off for a second just after it goes in.</summary>
        public bool Flickers { get; init; }
    }

    private static Car At(int idx, int position, double t, bool pits, int classId, SessionFlags flags) =>
        new(idx, position, 0, t, pits ? TrackSurface.ApproachingPits : TrackSurface.OnTrack, 0.2 + (t / 1000), 5) { OnPitRoad = pits, ClassId = classId, Flags = flags };

    private static List<string> Said(Scene scene)
    {
        var watch = new CarPenaltyWatch { Places = scene.Places };
        var cars = new Dictionary<int, Car>();
        var said = new List<string>();
        for (int i = 0; i <= 400; i++)
        {
            double t = i / 10.0;
            Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: scene.Type);
            (session.SessionTime, session.State, session.PlayerInCar) = (t, SessionState.Racing, true);
            bool pits = t is >= InS and < OutS && !(scene.Flickers && t is >= InS + 0.5 and < InS + 1.5);
            Car[] now =
            [
                At(0, 5, t, scene.HeIsInThePits, 1, SessionFlags.None),
                At(1, scene.Position, t, pits, scene.ClassId, t >= scene.FlagFromS ? SessionFlags.Black : SessionFlags.None),
            ];
            foreach (Car car in now)
            {
                if (cars.TryGetValue(car.Idx, out Car? before))
                {
                    before.HandleFrame(car);
                }
                else
                {
                    cars[car.Idx] = car;
                }
                session.Cars[car.Idx] = cars[car.Idx];
            }
            if (watch.Update(session) is { } fact)
            {
                said.Add(fact.ToSpeech());
            }
        }
        return said;
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void TheCarAheadOrBehindIsSaidOnceAsItGoesIn(int position) =>
        Assert.Equal([$"P{position} is in the pits, serving a black flag"], Said(new Scene(position)));

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void ACarTwoPlacesAwayIsNot(int position) => Assert.Empty(Said(new Scene(position)));

    [Fact]
    public void HowManyPlacesIsASetting() => Assert.Single(Said(new Scene(7) { Places = 2 }));

    /// <summary>Pocono, 12-09, under a caution: P22 goes in behind him with its flag out since before (`car_serves_black_flag`).</summary>
    [Fact]
    public void PoconoTheCarBehindIsSaid()
    {
        var watch = new CarPenaltyWatch();
        var said = new List<string>();
        Session? session = null;
        foreach (Frame frame in Recordings.Frames("car_serves_black_flag"))
        {
            session = Handler.OnFrame(session, frame, null).Session;
            if (watch.Update(session) is { } fact)
            {
                said.Add($"{session.SessionTime:0.0} {fact.ToSpeech()}");
            }
        }

        Assert.Equal(["6644.4 P22 is in the pits, serving a black flag"], said);
    }

    /// <summary>Speeding at pit entry: the flag is for that, not what it came in for.</summary>
    [Theory]
    [InlineData(InS)]
    [InlineData(InS + 2)]
    public void AFlagThatComesOnGoingInIsANewPenalty(double flagFromS) => Assert.Empty(Said(new Scene { FlagFromS = flagFromS }));

    [Fact]
    public void AFlickerAtPitEntryIsOneVisit() => Assert.Single(Said(new Scene { Flickers = true }));

    [Fact]
    public void AnotherClassIsNot() => Assert.Empty(Said(new Scene { ClassId = 2 }));

    [Fact]
    public void NorWhileHeIsInThePits() => Assert.Empty(Said(new Scene { HeIsInThePits = true }));

    [Fact]
    public void NorInPractice() => Assert.Empty(Said(new Scene { Type = SessionType.Practice }));

    [Fact]
    public void ItNamesTheDriver() =>
        Assert.Equal("P4 Ahsan in the Ferrari is in the pits, serving a black flag", new CarPenaltyFact(1, 4) { Name = "P4 Ahsan in the Ferrari" }.ToSpeech());
}
