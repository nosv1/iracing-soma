namespace Soma;

/// <summary>"Wait" / "Safe to rejoin" (Chris, 12-13, after the Southern National spin: facing backwards he saw the
/// pack coming and waited, but didn't know the gap or how long until one). Said by the spotter from clips rendered
/// ahead (<see cref="RejoinPhrases"/>), so nothing renders while he's stopped. Placeholder wording.</summary>
internal sealed record RejoinFact(IReadOnlyList<string> Parts) : EventFact
{
    public override string ToSpeech() => string.Join(", ", Parts);
}

/// <summary>Every phrase the rejoin calls use, so each can be rendered once per voice and cached.</summary>
internal static class RejoinPhrases
{
    public const string Wait = "Wait";
    public const string Safe = "Safe to rejoin";

    /// <summary>Rule 3: positions and seconds with a clip; past these, no number is said.</summary>
    public const int MaxPosition = 64, MaxSeconds = 30;

    public static string After(int position) => $"After P{position}";

    public static string Seconds(int seconds) => seconds == 1 ? "1 second" : $"{seconds} seconds";

    /// <summary>The biggest gap coming, when none is as big as the safe gap.</summary>
    public static string GapOf(int seconds) => $"{seconds} second gap";

    public static IEnumerable<string> All()
    {
        yield return Wait;
        yield return Safe;
        for (int p = 1; p <= MaxPosition; p++)
        {
            yield return After(p);
        }
        for (int s = 1; s <= MaxSeconds; s++)
        {
            yield return Seconds(s);
            yield return GapOf(s);
        }
    }
}

/// <summary>
/// His rules (12-13). Watched whenever he's on the circuit under green, off pit road, in any session (his, 12-23:
/// practice and qualifying too, to rejoin without going to the pits; 12-27, the Road America out lap: "if I'm on track I
/// need to be aware of other drivers", so no waiting to be up to speed first). Dropping below <see cref="SlowPace"/> in
/// trouble starts the watch; getting back up to speed, a caution or pit road ends it, and once he's stopped and pulls away
/// (<see cref="GoingPace"/>) it falls silent; if he never stopped, it's silent while he's that much over his slowest
/// (12-15, the Glen: ran wide at 84 kph, and "Wait" came 6 times up to 195 kph). While it runs, the cars behind on track and when
/// each reaches his spot: none inside <see cref="ClearGapS"/> = "Safe to rejoin", once, and it stands until one is
/// inside <see cref="SafeGapS"/>; otherwise "Wait", with the first gap of <see cref="ClearGapS"/> or more coming (after which car, in how long), or the biggest one
/// when none is that big ("2 second gap"), and again every <see cref="WaitEveryS"/> with the time left.
/// 12-13 at 448 s: "Wait, After P5, 14 seconds" (P5 passed at 462.1 s; P1 next at about 467.7 s).
/// </summary>
internal sealed class RejoinWatch
{
    /// <summary>His defaults (12-13: "nerf the safe gap down to 4 seconds"); set on the page.</summary>
    public const double DefaultSafeGapS = 4, DefaultClearGapS = 6, DefaultWaitEveryS = 2, DefaultSlowPace = 0.5, DefaultGoingPace = 0.05;

    public double SafeGapS { get; set; } = DefaultSafeGapS;

    /// <summary>"Safe to rejoin" needs this much (his OK, 12-15, the Glen: said with P10 5.4 s back, then "Wait" 1.6 s
    /// later as P10 came inside 4 s). Never less than <see cref="SafeGapS"/>.</summary>
    public double ClearGapS { get; set; } = DefaultClearGapS;

    private double ToClearS => Math.Max(ClearGapS, SafeGapS);

    public double WaitEveryS { get; set; } = DefaultWaitEveryS;

    /// <summary>Below this much of a normal lap's pace he's off the race: the watch starts.</summary>
    public double SlowPace { get; set; } = DefaultSlowPace;

    /// <summary>Stopped (below this), then forward past it: he's going, and "Wait" would be wrong (12-13: it said
    /// "Wait" at 463.7 s as he pulled away at 0.06; turning round in reverse ran negative, shuffling at 0.04).</summary>
    public double GoingPace { get; set; } = DefaultGoingPace;

    /// <summary>He's the one in trouble (his, 12-15, the Glen's lap 1: "Wait, After P37" as he braked on track for two
    /// stopped GT3s, 213 to 20 kph, no incident, never off, the car straight): the watch starts only within this long of a
    /// wheel off the track, the car rotating faster than <see cref="SpinYawRadS"/>, or his incident count moving (it can
    /// lag: a contact spin counted 2.1 s after the slow-down, 12-09). Claude's numbers, 12-23.</summary>
    public const double DefaultTroubleS = 5, DefaultSpinYawRadS = 1.0;

    /// <summary>A spin, rad/s: his cornering at the Glen ran to about 0.6, the wreck stop under 0.35.</summary>
    public double SpinYawRadS { get; set; } = DefaultSpinYawRadS;

    public double TroubleS { get; set; } = DefaultTroubleS;

    /// <summary>Nothing is said at or above this (his, 12-23, from the Glen qualifying of 12-15: a 56° slide under braking,
    /// saved on track at 98 kph, got "Safe to rejoin"). See <see cref="CanDecide"/>.</summary>
    public const double DefaultMaxSpeedKph = 50;

    public double MaxSpeedKph { get; set; } = DefaultMaxSpeedKph;

    private double? _troubleAt;
    private int _incidents = -1;

    /// <summary>When he was last in trouble of his own: his incident count went up, or he's off the track.</summary>
    private void TrackTrouble(Session session, Car? me, double now)
    {
        int count = session.PlayerIncidents;
        if ((_incidents >= 0 && count > _incidents) || me?.TrackSurface == TrackSurface.OffTrack
            || Math.Abs(session.YawRateRadS) >= SpinYawRadS) // NaN (no yaw recorded) is never a spin
        {
            _troubleAt = now;
        }
        _incidents = count;
    }

    private bool InTrouble(double now) => _troubleAt is { } at && now >= at && now - at <= TroubleS;

    /// <summary>Rule 3: cars looked at (the field, at most).</summary>
    public const int MaxCars = 64;

    private double? _fastSince, _saidAt;

    /// <summary>Pace is measured across this much time, not frame to frame (12-14, the Glen: live at 60 Hz his estimated
    /// lap time stood still for a frame or two at 155 kph, read as stopped, and "Wait" was said at speed).</summary>
    public const double PaceSpanS = 0.2;

    /// <summary>Rule 3: samples kept, over a second at 60 Hz.</summary>
    private const int MaxSamples = 128;

    /// <summary>His recent (session time, estimated lap time, place on the lap), oldest first, back to <see cref="PaceSpanS"/>.</summary>
    private readonly Queue<(double T, double Est, double Dist)> _samples = new();
    private bool _watching, _saidSafe, _stopped, _going, _drivingOn;
    private double _slowest = double.MaxValue;
    private int? _targetIdx;

    /// <summary>He's being told to wait: in trouble, and not yet set off again or driving on. The counts behind him wait
    /// (12-28, his: "I'm in a don't get killed by rejoin state"; "once I get rejoined, then we can resume"). Not until he's
    /// up to speed: the 12-20 race drove on slowly for 100 s after "Safe to rejoin", prototypes passing. As of the last update.</summary>
    public bool Waiting => _watching && !_going && !_drivingOn;

    public RejoinFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        double now = session.SessionTime;
        double? pace = me is null ? null : PaceNow(me, now);
        TrackTrouble(session, me, now);
        if (me is null || session.State != SessionState.Racing || !session.ClassStarted || session.CautionOut || me.OnPitRoad
            || !OnCircuit(me))
        {
            Reset();
            return null;
        }
        if (pace is not { } p)
        {
            return null; // across the line or no estimate: this frame says nothing
        }
        bool upToSpeed = UpToSpeed(me, p, now);
        if (!_watching)
        {
            _watching = p < SlowPace && InTrouble(now);
            return null;
        }
        if (upToSpeed)
        {
            Reset();
            return null;
        }
        _stopped |= p < GoingPace;
        _going |= _stopped && p >= GoingPace;
        _slowest = Math.Min(_slowest, p);
        // Not latched: a car that slows again (the slide becomes a spin) hears "Wait" again.
        _drivingOn = !_stopped && p >= _slowest + GoingPace;
        return _going || _drivingOn || !CanDecide(session, me) ? null : Call(session, me, now);
    }

    /// <summary>His rule (12-23): "wait until I can actually act on the wait call ... mid-slide, I don't need to hear
    /// wait. I need to hear wait when I can finally decide." Under <see cref="MaxSpeedKph"/> and stopped, or off the track
    /// (the pit-entry lane is beside it). The watch runs from the trouble on, its clips rendered ahead, so the first call
    /// comes the moment he can decide. The Glen qualifying save (12-15) rolled on through the corner on track: never.</summary>
    private bool CanDecide(Session session, Car me) =>
        session.SpeedMs * 3.6 < MaxSpeedKph
        && (_stopped || me.TrackSurface is TrackSurface.OffTrack or TrackSurface.ApproachingPits);

    private void Reset()
    {
        (_watching, _saidSafe, _stopped, _going, _drivingOn) = (false, false, false, false, false);
        (_targetIdx, _saidAt, _fastSince) = (null, null, null);
        _slowest = double.MaxValue;
    }

    /// <summary>How fast his estimated lap time ran over the last <see cref="PaceSpanS"/> (1.0 = a normal lap); null
    /// across the line, after a jump back in time or a step in the estimate, or until there's that much to measure.</summary>
    private double? PaceNow(Car me, double now)
    {
        if (me.EstTimeS is not { } est || (_samples.Count > 0 && (now <= _samples.Last().T || est < _samples.Last().Est - 1)))
        {
            _samples.Clear(); // the line, a reset or a replay jump: start measuring again
            return null;
        }
        if (_samples.Count > 0 && Gaps.EstimateSlipped(_samples.Last().Est, est, _samples.Last().Dist, me.LapDist))
        {
            _samples.Clear(); // never measure across the step: again from this frame
        }
        _samples.Enqueue((now, est, me.LapDist));
        while (_samples.Count > MaxSamples || (_samples.Count > 2 && now - _samples.ElementAt(1).T >= PaceSpanS))
        {
            _samples.Dequeue();
        }
        (double t0, double est0, _) = _samples.Peek();
        return now - t0 >= PaceSpanS ? (est - est0) / (now - t0) : null;
    }

    private bool UpToSpeed(Car me, double pace, double now)
    {
        if (me.TrackSurface != TrackSurface.OnTrack || pace < OffWatch.DefaultUpToSpeed)
        {
            _fastSince = null;
            return false;
        }
        _fastSince ??= now;
        return now - _fastSince.Value >= OffWatch.SteadyS;
    }

    private RejoinFact? Call(Session session, Car me, double now)
    {
        List<(Car Car, double AtS)> coming = Coming(session, me);
        if (coming.Count == 0 || coming[0].AtS >= (_saidSafe ? SafeGapS : ToClearS))
        {
            if (_saidSafe)
            {
                return null;
            }
            (_saidSafe, _targetIdx, _saidAt) = (true, null, now);
            return new RejoinFact([RejoinPhrases.Safe]);
        }
        _saidSafe = false;
        (Car after, double inS, double gapS) = Target(session, coming);
        bool newTarget = after.Idx != _targetIdx;
        if (!newTarget && _saidAt is { } at && now - at < WaitEveryS)
        {
            return null;
        }
        (_targetIdx, _saidAt) = (after.Idx, now);
        int seconds = Math.Max(1, (int)Math.Round(inS, MidpointRounding.AwayFromZero));
        if (seconds > RejoinPhrases.MaxSeconds)
        {
            return new RejoinFact([RejoinPhrases.Wait]);
        }
        List<string> parts = [RejoinPhrases.Wait];
        // Another class's place means nothing to him (12-15: a GTP was "P1"); in practice a car with no lap yet has no
        // place (0), so only the seconds are said (12-23).
        if (newTarget && after.SameClass(me) && after.Position is >= 1 and <= RejoinPhrases.MaxPosition)
        {
            parts.Add(RejoinPhrases.After(after.Position));
        }
        parts.Add(RejoinPhrases.Seconds(seconds));
        int gap = (int)Math.Floor(gapS);
        if (newTarget && gapS < ToClearS && gap >= 1)
        {
            parts.Add(RejoinPhrases.GapOf(gap));
        }
        return new RejoinFact(parts);
    }

    /// <summary>The first gap of the safe size coming (the car it opens after, when, how big), else the biggest.
    /// After the last car the next is the first one again, a lap later.</summary>
    private (Car After, double InS, double GapS) Target(Session session, List<(Car Car, double AtS)> coming)
    {
        (Car, double, double)? biggest = null;
        for (int i = 0; i < coming.Count; i++)
        {
            double next = i + 1 < coming.Count ? coming[i + 1].AtS
                : coming[0].AtS + (LapS(session, coming[0].Car) ?? double.MaxValue / 2);
            double gap = next - coming[i].AtS;
            if (gap >= ToClearS)
            {
                return (coming[i].Car, coming[i].AtS, gap);
            }
            if (biggest is null || gap > biggest.Value.Item3)
            {
                biggest = (coming[i].Car, coming[i].AtS, gap);
            }
        }
        return biggest!.Value;
    }

    /// <summary>On the track, off it, or in the pit-entry lane beside it (iRacing's "approaching pits"; pit road is
    /// <see cref="Car.OnPitRoad"/>). 12-20, the Glen at 9833 s: he spun into the pit-entry lane and stopped there, and a
    /// watch that took only on or off track ended. Other calls leave that lane out on purpose: a car there is pitting.</summary>
    private static bool OnCircuit(Car car) =>
        car.TrackSurface is TrackSurface.OnTrack or TrackSurface.OffTrack or TrackSurface.ApproachingPits;

    /// <summary>The cars on track behind him, soonest first, and the seconds until each reaches his spot.</summary>
    private static List<(Car Car, double AtS)> Coming(Session session, Car me)
    {
        var coming = new List<(Car Car, double AtS)>();
        foreach (Car car in session.OnRoad.Take(MaxCars))
        {
            if (car.Idx == me.Idx || !car.InFrame(session) || car.LapDist < 0 || car.OnPitRoad
                || !OnCircuit(car)
                || BehindS(session, me, car) is not { } atS)
            {
                continue;
            }
            coming.Add((car, atS));
        }
        coming.Sort((a, b) => a.AtS.CompareTo(b.AtS));
        return coming;
    }

    /// <summary>Seconds until <paramref name="car"/> reaches his spot: iRacing's reference lap, the same for every car
    /// (a car's own last lap ran long when it slowed past him: 12-13 the gaps came out a third short), else the
    /// distance at its last lap.</summary>
    private static double? BehindS(Session session, Car me, Car car)
    {
        double estLap = session.Info?.EstLapTimeS ?? 0;
        if (me.EstTimeS is { } mine && car.EstTimeS is { } theirs && estLap > 0)
        {
            return me.LapDist >= car.LapDist ? Math.Max(0, mine - theirs) : mine + estLap - theirs;
        }
        double behindLaps = (((me.LapDist - car.LapDist) % 1) + 1) % 1;
        return BlueFlagWatch.Pace(session, car) is { } lapS ? behindLaps * lapS : null;
    }

    /// <summary>A lap: the reference lap, else the car's last.</summary>
    private static double? LapS(Session session, Car car) =>
        session.Info?.EstLapTimeS is > 0 and { } est ? est : BlueFlagWatch.Pace(session, car);
}
