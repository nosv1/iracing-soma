namespace Soma;

/// <summary>A car ahead went off and is back up to speed, still ahead (Chris, 12-10): he didn't see it, so
/// who and how far ahead matter. <see cref="Position"/> is the car's place when said (named as he'd see it
/// now, not when it went off: in a wreck two cars can each go off as P9); <see cref="LostS"/> how much the
/// gap from him to it shrank; <see cref="GapS"/> it now.</summary>
internal sealed record WentOffFact(int Position, int CarIdx, double LostS, double GapS, bool Damage) : EventFact
{
    public override string ToSpeech()
    {
        long lost = (long)Math.Round(LostS, MidpointRounding.AwayFromZero);
        string said = $"{Who(Position)} went off{(Damage ? " with damage" : "")}";
        said += lost >= 1 ? $", lost {lost} second{(lost == 1 ? "" : "s")}" : "";
        return $"{said}, now {OneDecimal(GapS)} ahead";
    }
}

/// <summary>He went past cars that had gone off (Chris, 12-10): he saw the wreck, so only his place, and what the
/// place ahead is worth (filled when said).</summary>
internal sealed record OffGainFact(int MyPosition, double? IRatingAvailable = null) : EventFact
{
    public override string ToSpeech() =>
        IRatingAvailable is { } total ? $"Up to P{MyPosition}, {IRatingSaid(total)}" : $"Up to P{MyPosition}";
}

/// <summary>A car ahead that went off was towed (Chris, 12-10): a place he gains without seeing it.
/// <see cref="Position"/> is where it was running before the tow; <see cref="MyPosition"/> his place when said,
/// once the tow has put him ahead of it, with what the place ahead is worth.</summary>
internal sealed record TowedFact(int Position, int CarIdx, int? MyPosition = null, double? IRatingAvailable = null) : EventFact
{
    public override string ToSpeech()
    {
        string said = $"{Who(Position)} towed";
        if (MyPosition is { } mine)
        {
            said += $". Up to P{mine}";
            said += IRatingAvailable is { } total ? $", {IRatingSaid(total)}" : "";
        }
        return said;
    }
}

/// <summary>
/// Cars ahead going off (Chris, 12-10; backlog "A car ahead goes off"). Watched: a car ahead of him in the
/// race, within <see cref="WindowS"/> ahead, and past the yellow call's range (600 m: there the yellow
/// covers it). Then one of:
/// <list type="bullet">
/// <item>It gets back up to speed still ahead: <see cref="WentOffFact"/>. Back up to speed = on the track
/// at <see cref="UpToSpeed"/> of a normal pace for a second (pace = how fast iRacing's estimated lap time
/// runs for it; 1.0 = a normal lap; measured on the 10-20 race: P6 off at 384 s, up to speed at 395 s).</item>
/// <item>He passes it first: no overtake call (<see cref="Recovering"/>) and no went-off call; once
/// <see cref="SettleS"/> pass with no further such pass, <see cref="OffGainFact"/> (12-09 Daytona's lap-1
/// wreck: two cars passed 3.4 s apart, one call).</item>
/// <item>It's towed (out of the world or into its stall without driving down pit road): <see cref="TowedFact"/>.</item>
/// <item>Driven into the pits, or not back within a lap: nothing.</item>
/// </list>
/// For a lap after its off, a car's lap gain isn't a catch (<see cref="Affects"/>); in the yellow's range too, once it's off the road and crawling (12-29).
/// </summary>
internal sealed class OffWatch
{
    /// <summary>His defaults (12-10); set on the page.</summary>
    public const double DefaultWindowS = 10;
    public const double DefaultUpToSpeed = 0.9;
    public const double DefaultSettleS = 5;

    /// <summary>Seconds at speed before it counts as back.</summary>
    public const double SteadyS = 1;

    /// <summary>Used for "a lap" before he has a lap time.</summary>
    public const double DefaultLapS = 120;

    /// <summary>Rule 3: cars followed at once.</summary>
    public const int MaxOffs = 8;

    public double WindowS { get; set; } = DefaultWindowS;
    public double UpToSpeed { get; set; } = DefaultUpToSpeed;
    public double SettleS { get; set; } = DefaultSettleS;

    private sealed class Off(int carIdx, double at, double gapS, int position)
    {
        public int CarIdx { get; } = carIdx;
        public double At { get; } = at;
        public double GapS { get; } = gapS;
        /// <summary>Its place the last frame it was still on track or off it (before any tow).</summary>
        public int Position { get; set; } = position;
        public double? FastSince { get; set; }
        public double? LastEst { get; set; }
        public double LastDist { get; set; } = -1;
        public double LastT { get; set; } = at;
    }

    private readonly List<Off> _offs = [];
    private readonly Dictionary<int, TrackSurface> _surface = [];
    /// <summary>Car → session time until which its off still colours lap gains.</summary>
    private readonly Dictionary<int, double> _affected = [];
    /// <summary>Car → session time until which passing it is the off's gain, not an overtake.</summary>
    private readonly Dictionary<int, double> _passedWhileOff = [];
    /// <summary>Session time of his last pass of a car that was off; null when none is waiting to be said.</summary>
    private double? _gainAt;

    /// <summary>Whether <paramref name="carIdx"/> went off within the last lap (or is still recovering).</summary>
    public bool Affects(int carIdx, double now) => _affected.TryGetValue(carIdx, out double until) && now < until;

    /// <summary>Whether passing <paramref name="carIdx"/> now is a gain from its off, not an overtake.</summary>
    public bool Recovering(int carIdx, double now) =>
        _offs.Any(o => o.CarIdx == carIdx) || (_passedWhileOff.TryGetValue(carIdx, out double until) && now < until);

    public EventFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        if (!session.IsRace || me is null || me.LapDist < 0 || session.CautionOut || session.BeforeStart
            || session.LeaderFinished // 12-23: finished cars head for the garage; none of it is a place gained or a tow
            || session.Events.OfType<SessionChanged>().Any())
        {
            _offs.Clear();
            _surface.Clear();
            _affected.Clear();
            _passedWhileOff.Clear();
            _gainAt = null;
            return null;
        }
        double now = session.SessionTime;
        double lapS = Gaps.Pace(session) ?? DefaultLapS;
        EventFact? fact = null;
        if (_gainAt is { } at && now - at >= SettleS)
        {
            _gainAt = null;
            fact = new OffGainFact(me.Position);
        }
        for (int i = _offs.Count - 1; i >= 0 && fact is null; i--) // one call a frame; the rest wait a frame
        {
            fact = Follow(session, me, _offs[i], now, lapS, out bool done);
            if (done)
            {
                _offs.RemoveAt(i);
            }
        }
        Watch(session, me, now, lapS);
        return fact;
    }

    /// <summary>New offs this frame: a car of his class ahead within the window off the track. Leaving it past the yellow range, it's
    /// followed for the went-off call. Off it and crawling (<see cref="Car.Crawling"/>), in the yellow's range too: its lap gain isn't
    /// a catch for a lap (12-29 Motegi: Woodmansee spun off 200 m ahead, and the next line said "you'll catch them next lap" on the
    /// 4.5 s he lost; at speed, a cut kerb, it is: Monza's chicanes read off track for cars every lap).</summary>
    private void Watch(Session session, Car me, double now, double lapS)
    {
        foreach (Car car in session.Cars.Values)
        {
            TrackSurface was = _surface.GetValueOrDefault(car.Idx, car.TrackSurface);
            _surface[car.Idx] = car.TrackSurface;
            if (car.Idx == me.Idx || !car.SameClass(me) || car.TrackSurface != TrackSurface.OffTrack
                || car.Position <= 0 || car.Position >= me.Position || Gaps.LiveS(session, car, me) is not { } gap || gap <= 0 || gap > WindowS)
            {
                continue;
            }
            if (car.Crawling(session.TrackLengthM))
            {
                _affected[car.Idx] = Math.Max(_affected.GetValueOrDefault(car.Idx), now + lapS);
            }
            double metresAhead = ((((car.LapDist - me.LapDist) % 1) + 1) % 1) * session.TrackLengthM;
            if (was != TrackSurface.OnTrack || _offs.Count >= MaxOffs || _offs.Any(o => o.CarIdx == car.Idx) || metresAhead <= Yellows.MaxAheadM)
            {
                continue;
            }
            _offs.Add(new Off(car.Idx, now, gap, car.Position) { LastEst = car.EstTimeS, LastDist = car.LapDist });
            _affected[car.Idx] = Math.Max(_affected.GetValueOrDefault(car.Idx), now + lapS);
        }
        Prune(_affected, now);
        Prune(_passedWhileOff, now);
    }

    private static void Prune(Dictionary<int, double> until, double now)
    {
        foreach (int idx in until.Where(a => a.Value <= now).Select(a => a.Key).ToList())
        {
            until.Remove(idx);
        }
    }

    /// <summary>One car being followed: its call when it's back up to speed or towed, else null.</summary>
    private EventFact? Follow(Session session, Car me, Off off, double now, double lapS, out bool done)
    {
        done = true;
        if (!session.Cars.TryGetValue(off.CarIdx, out Car? car))
        {
            return null;
        }
        TrackSurface was = _surface.GetValueOrDefault(car.Idx, car.TrackSurface); // last frame's (Watch runs after)
        if (car.TrackSurface == TrackSurface.NotInWorld
            || (car.TrackSurface == TrackSurface.InPitStall && was is TrackSurface.OnTrack or TrackSurface.OffTrack))
        {
            // Lifted out of the world, or in its stall without driving down pit road (12-09 Daytona: cars 15
            // and 8 went -1 for a second, then into the stall).
            return new TowedFact(off.Position, car.Idx);
        }
        if (car.OnPitRoad || now - off.At > lapS)
        {
            return null; // driven into the pits, or not back within a lap
        }
        if (car.Position > me.Position)
        {
            // He went past it before it was back up to speed: he saw it; his place is the news (12-10).
            _passedWhileOff[car.Idx] = now + lapS;
            _gainAt = now;
            return null;
        }
        done = false;
        off.Position = car.Position;
        return BackUpToSpeed(session, me, off, car, now, lapS, out done);
    }

    private WentOffFact? BackUpToSpeed(Session session, Car me, Off off, Car car, double now, double lapS, out bool done)
    {
        done = false;
        double? pace = Pace(off, car, now);
        if (car.TrackSurface != TrackSurface.OnTrack || pace is not { } p || p < UpToSpeed)
        {
            off.FastSince = pace is null ? off.FastSince : null; // a frame without a pace keeps the count
            return null;
        }
        off.FastSince ??= now;
        if (now - off.FastSince.Value < SteadyS || Gaps.LiveS(session, car, me) is not { } gap)
        {
            return null;
        }
        done = true;
        _affected[car.Idx] = Math.Max(_affected.GetValueOrDefault(car.Idx), now + lapS);
        return new WentOffFact(car.Position, car.Idx, off.GapS - gap, gap, car.Flags.HasFlag(SessionFlags.Meatball));
    }

    /// <summary>How fast its estimated lap time ran since the last frame (1.0 = a normal lap); null across
    /// the line (the estimate restarts), across a step in the estimate (12-20) or without one.</summary>
    private static double? Pace(Off off, Car car, double now)
    {
        double dt = now - off.LastT;
        (double? last, double lastDist) = (off.LastEst, off.LastDist);
        (off.LastEst, off.LastDist, off.LastT) = (car.EstTimeS, car.LapDist, now);
        if (car.EstTimeS is not { } est || last is not { } prev || dt <= 0 || est < prev - 1
            || Gaps.EstimateSlipped(prev, est, lastDist, car.LapDist))
        {
            return null;
        }
        return (est - prev) / dt;
    }
}
