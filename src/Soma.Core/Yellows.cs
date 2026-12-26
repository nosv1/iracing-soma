namespace Soma;

/// <summary>Who caused the yellow he's driving into (Chris, 12-09): the car ahead of him that's off
/// or crawling. iRacing names nobody; from the 12-08 recordings, when his local yellow came on the
/// cause was the nearest car ahead within a few hundred metres that was off track or under ~15 m/s
/// (P4 at 4 m/s 170 m ahead; P7 off at 5 m/s). The cars involved: every car like that within <see cref="MaxAheadM"/>.</summary>
internal static class Yellows
{
    public const SessionFlags Mask = SessionFlags.Yellow | SessionFlags.YellowWaving;

    /// <summary>How far ahead a cause can be.</summary>
    public const double MaxAheadM = 600;

    /// <summary>Slower than this on track counts as stopped or crawling.</summary>
    public const double SlowMps = 15;

    /// <summary>The cause, or null when no car fits (or the track length is unknown).</summary>
    public static YellowCause? Find(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PlayerCar is not { LapDist: >= 0, TrackSurface: not TrackSurface.NotInWorld } me || session.TrackLengthM <= 0)
        {
            return null;
        }
        Car? nearest = null;
        double nearestM = MaxAheadM;
        int cars = 0;
        foreach (Car car in session.OnRoad)
        {
            double aheadM = (((car.LapDist - me.LapDist) % 1 + 1) % 1) * session.TrackLengthM;
            if (car.Idx == me.Idx || car.LapDist < 0 || aheadM > MaxAheadM || !IsInTrouble(car, session.TrackLengthM))
            {
                continue;
            }
            cars++;
            if (aheadM <= nearestM)
            {
                (nearest, nearestM) = (car, aheadM);
            }
        }
        return nearest is null ? null : new YellowCause(nearest.Position, Lapped: nearest.RaceDistance < me.RaceDistance - 0.5)
        {
            OtherClass = nearest.SameClass(me) ? null : session.ClassNameOf(nearest.Idx), // no place: not his race (12-13)
            Cars = cars,
        };
    }

    /// <summary>Off track, or on it and slow or going backwards. Pit lane doesn't count.</summary>
    private static bool IsInTrouble(Car car, double trackLengthM) => car.TrackSurface switch
    {
        TrackSurface.OffTrack => true,
        TrackSurface.OnTrack => car.LapsPerS is { } lapsPerS && lapsPerS * trackLengthM < SlowMps,
        _ => false,
    };
}

/// <summary>The car that caused a yellow: its position (0: iRacing hasn't placed it, so it isn't named), and
/// whether he has lapped it.</summary>
internal sealed record YellowCause(int Position, bool Lapped)
{
    /// <summary>Another class's car, as said ("a GTP"); null for his own class (12-13).</summary>
    public string? OtherClass { get; init; }

    /// <summary>Cars off or crawling in the stretch ahead, the cause included (his, 12-20: "include number of cars involved
    /// in upcoming yellow (best estimate)").</summary>
    public int Cars { get; init; } = 1;
}
