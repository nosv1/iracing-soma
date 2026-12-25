namespace Soma;

/// <summary>The car a place ahead of him or behind goes in to serve a black flag (his, 12-25: "they have a black flag and they're in the
/// pits"). No time for it: nothing shows how long it's held.</summary>
internal sealed record CarPenaltyFact(int CarIdx, int Position) : EventFact
{
    public override string ToSpeech() => $"{Who(Position)} is in the pits, serving a black flag";
}

/// <summary>
/// Races: a car of his class, <see cref="Places"/> either side of him, that goes in with its black flag already out, said once a visit. The flag has to
/// be on before pit entry: one that comes on just inside is a new penalty (speeding). Of 17 cars that went in with it on (six recordings,
/// 12-15 to 12-24), 7 had it cleared in there, 9 drove straight through and 1 kept it.
/// </summary>
internal sealed class CarPenaltyWatch
{
    /// <summary>Places ahead or behind that count. One is rare: once in 8 races with 27 such cars, two would be four times (12-25).</summary>
    public const int DefaultPlaces = 1, MaxPlaces = 10;

    public int Places { get; set; } = DefaultPlaces;

    /// <summary>Cars with the flag on in the frame before (rule 3: the field).</summary>
    private readonly HashSet<int> _flagged = [];

    /// <summary>When each car was last on pit road, for a flag that flickers at pit entry (<see cref="CarPitsWatch.FlickerS"/>).</summary>
    private readonly Dictionary<int, double> _onPitRoadAt = [];

    public CarPenaltyFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.BeforeStart || session.Events.OfType<SessionChanged>().Any())
        {
            _flagged.Clear();
            _onPitRoadAt.Clear();
            return null;
        }
        Car? me = session.PlayerInCar && !session.Flags.HasFlag(SessionFlags.Checkered) ? session.PlayerCar : null;
        CarPenaltyFact? fact = null;
        foreach (Car car in session.Cars.Values.Where(c => c.InFrame(session)).Take(IrsdkVars.CarSlots))
        {
            if (GoesInWithIt(session, car) && me is { OnPitRoad: false } && NextTo(me, car))
            {
                fact ??= new CarPenaltyFact(car.Idx, car.Position);
            }
            Remember(session, car);
        }
        return fact;
    }

    private bool GoesInWithIt(Session session, Car car) =>
        car.Events.Contains(CarEvent.EnteredPitRoad) && _flagged.Contains(car.Idx)
        && !(_onPitRoadAt.TryGetValue(car.Idx, out double last) && session.SessionTime - last < CarPitsWatch.FlickerS);

    private bool NextTo(Car me, Car car) =>
        car.Idx != me.Idx && car.SameClass(me) && car.Position > 0 && me.Position > 0 && Math.Abs(car.Position - me.Position) <= Places;

    private void Remember(Session session, Car car)
    {
        if (car.OnPitRoad)
        {
            _onPitRoadAt[car.Idx] = session.SessionTime;
        }
        if (car.Flags.HasFlag(SessionFlags.Black))
        {
            _flagged.Add(car.Idx);
        }
        else
        {
            _flagged.Remove(car.Idx);
        }
    }
}
