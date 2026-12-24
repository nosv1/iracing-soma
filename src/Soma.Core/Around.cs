namespace Soma;

/// <summary>A car next to him on the road, as said ("P7", "a prototype", "a lapped car"), and how far.</summary>
internal sealed record Neighbour(string Who, double GapS);

/// <summary>Who he has come out with, after a stop (his, 12-24: the engineer "after that's all handled, saying, here's the
/// situation, with the cars on track at least"): the nearest car each way on the road, not by position. Measured again as
/// it's said. Placeholder wording.</summary>
/// <paramref name="Ahead"/> and <paramref name="Behind"/>: null when nobody is within <paramref name="RangeS"/>.
internal sealed record AroundFact(int Position, Neighbour? Ahead, Neighbour? Behind, double RangeS) : EventFact
{
    /// <summary>Claude's number, 12-24; set on the page.</summary>
    public const double DefaultRangeS = 10;

    /// <summary>Rule 3: cars looked at.</summary>
    private const int MaxCars = 64;

    public override string ToSpeech()
    {
        string me = $"You're P{Position}";
        if (Ahead is null && Behind is null)
        {
            return $"{me}, nobody around you";
        }
        string ahead = Ahead is { } a ? $"{a.Who} {Seconds(a.GapS)} ahead" : "clear ahead";
        string behind = Behind is { } b ? $"{b.Who} {Seconds(b.GapS)} behind" : "clear behind";
        return $"{me}, {ahead}, {behind}";
    }

    private static string Seconds(double gapS)
    {
        int s = Math.Max(1, (int)Math.Round(gapS, MidpointRounding.AwayFromZero));
        return s == 1 ? "1 second" : $"{s} seconds";
    }

    /// <summary>As it stands this frame; null without him on track.</summary>
    public static AroundFact? Now(Session session, double rangeS)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rangeS);
        if (session.PlayerCar is not { LapDist: >= 0, OnPitRoad: false } me)
        {
            return null;
        }
        List<(Car Car, double S)> near = [.. session.Cars.Values
            .Where(c => c.Idx != me.Idx && c.ClassId != Car.NoClass && c.InFrame(session)
                && c is { OnPitRoad: false, LapDist: >= 0, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack })
            .Take(MaxCars).Select(c => (c, AheadS(session, me, c))).Where(x => Math.Abs(x.Item2) <= rangeS)];
        return new AroundFact(me.Position,
            Nearest(session, me, near.Where(x => x.S >= 0)), Nearest(session, me, near.Where(x => x.S < 0)), rangeS);
    }

    private static Neighbour? Nearest(Session session, Car me, IEnumerable<(Car Car, double S)> side)
    {
        (Car? car, double s) = side.OrderBy(x => Math.Abs(x.S)).FirstOrDefault();
        return car is null ? null : new Neighbour(Who(session, me, car), Math.Abs(s));
    }

    /// <summary>Another class by its name; his own by position, with the laps it's up on him, or as a lapped car.</summary>
    private static string Who(Session session, Car me, Car car)
    {
        if (!car.SameClass(me))
        {
            return session.ClassNameOf(car.Idx);
        }
        double apart = ((car.LapDist - me.LapDist + 1.5) % 1) - 0.5;
        return (int)Math.Round(car.RaceDistance - me.RaceDistance - apart) switch
        {
            < 0 => "a lapped car",
            0 => $"P{car.Position}",
            1 => $"P{car.Position}, a lap up,",
            int laps => $"P{car.Position}, {laps} laps up,", // P9 behind him when he's P13 (the Glen, 12-20)
        };
    }

    /// <summary>Seconds a car is ahead of him on the road, minus behind: iRacing's estimated clock, else distance at his
    /// class's lap.</summary>
    private static double AheadS(Session session, Car me, Car car)
    {
        double laps = ((car.LapDist - me.LapDist + 1.5) % 1) - 0.5;
        double refLap = session.Info?.EstLapTimeS ?? 0;
        if (car.EstTimeS is { } its && me.EstTimeS is { } mine && refLap > 0)
        {
            double s = its - mine;
            return s - (refLap * Math.Round(s / refLap));
        }
        return laps * (session.ClassLapS(me) ?? Gaps.Pace(session) ?? refLap);
    }
}
