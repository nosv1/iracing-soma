namespace Soma;

/// <summary>A car next to him on the road, as said ("P7", "a prototype", "a lapped car"), and how far.</summary>
/// <paramref name="LapsUp"/>: on him, for his class. <paramref name="CarIdx"/>: to say its driver's name; -1: not by name.
internal sealed record Neighbour(string Who, double GapS, int LapsUp = 0, int CarIdx = -1)
{
    /// <summary>"P9, 2 laps up, 2 seconds".</summary>
    public string Say()
    {
        int s = Math.Max(1, (int)Math.Round(GapS, MidpointRounding.AwayFromZero));
        string up = LapsUp switch { <= 0 => "", 1 => ", a lap up,", _ => $", {LapsUp} laps up," };
        return $"{Who}{up} {(s == 1 ? "1 second" : $"{s} seconds")}";
    }
}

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
        string ahead = Ahead is { } a ? $"{a.Say()} ahead" : "clear ahead";
        string behind = Behind is { } b ? $"{b.Say()} behind" : "clear behind";
        return $"{me}, {ahead}, {behind}";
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
        return car is null ? null : Of(session, me, car, Math.Abs(s));
    }

    /// <summary>Another class by its name; his own by position, with the laps it's up on him, or as a lapped car.</summary>
    private static Neighbour Of(Session session, Car me, Car car, double gapS)
    {
        if (!car.SameClass(me))
        {
            return new Neighbour(session.ClassNameOf(car.Idx), gapS);
        }
        double apart = ((car.LapDist - me.LapDist + 1.5) % 1) - 0.5;
        int laps = (int)Math.Round(car.RaceDistance - me.RaceDistance - apart); // P9 behind him when he's P13 (the Glen, 12-20)
        return laps < 0 ? new Neighbour("a lapped car", gapS, laps) : new Neighbour($"P{car.Position}", gapS, laps, car.Idx);
    }

    /// <summary>Seconds a car is ahead of him on the road, minus behind: by iRacing's estimated clock, else by distance, at its
    /// lap: how long ago it was where he is, or how soon it will be.</summary>
    private static double AheadS(Session session, Car me, Car car)
    {
        double from = Gaps.ClockShare(session, me) ?? me.LapDist, to = Gaps.ClockShare(session, car) ?? car.LapDist;
        double laps = ((to - from + 1.5) % 1) - 0.5;
        return laps * (session.ClassLapS(car) ?? session.Info?.EstLapTimeS ?? 0);
    }
}
