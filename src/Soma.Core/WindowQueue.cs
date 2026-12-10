namespace Soma;

/// <summary>
/// Calls that can wait for a call window (Chris, 12-10): held until he is in a window (<see cref="StraightWindow"/>)
/// with time left to finish the line, and not racing anyone (no car within <see cref="RacingRangeS"/> ahead
/// or behind on the track, none alongside). Spot 1 and spot 2 calls don't come here. Each held call is
/// checked every frame and dropped once it's no longer worth saying: older than <see cref="MaxAgePercent"/>
/// of his lap (<see cref="DefaultMaxAgeS"/> before he has a lap time), or no longer relevant
/// (<see cref="Relevant"/>). A track with no windows known yet says them at once, racing rule aside.
/// One call per window opening: the next waits until the last one is done.
/// </summary>
internal sealed class WindowQueue
{
    /// <summary>His defaults (12-10); set on the page.</summary>
    public const double DefaultMaxAgePercent = 20;
    public const double DefaultMaxAgeS = 30;
    public const double DefaultRacingRangeS = 0.5;

    /// <summary>Spoken length estimate (Kokoro at 1x), for replays and the choice of window; live, the
    /// rendered line is shorter or longer by a little.</summary>
    public const double SecondsPerWord = 0.36;

    /// <summary>Rule 3.</summary>
    public const int MaxHeld = 4;

    public double MaxAgePercent { get; set; } = DefaultMaxAgePercent;
    public double RacingRangeS { get; set; } = DefaultRacingRangeS;

    /// <summary>Cars that went off (relevance: a car out of its window is dropped).</summary>
    public double WentOffWindowS { get; set; } = OffWatch.DefaultWindowS;

    private readonly List<(EventFact Fact, double HeldAt)> _held = [];
    private double _busyUntil = double.NegativeInfinity;

    public int Count => _held.Count;

    public void Hold(EventFact fact, double now)
    {
        ArgumentNullException.ThrowIfNull(fact);
        if (_held.Count >= MaxHeld)
        {
            _held.RemoveAt(0);
        }
        _held.Add((fact, now));
    }

    /// <summary>The call to say this frame, if any. <paramref name="alongside"/>: a car beside him (the
    /// spotter's left/right).</summary>
    public EventFact? Due(Session session, IReadOnlyList<StraightWindow> windows, bool alongside)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(windows);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _held.Clear();
            return null;
        }
        double now = session.SessionTime;
        double? lapS = Gaps.Pace(session);
        double maxAge = lapS is { } lap ? lap * MaxAgePercent / 100 : DefaultMaxAgeS;
        _held.RemoveAll(h => now - h.HeldAt > maxAge || !Relevant(h.Fact, session));
        if (_held.Count == 0 || now < _busyUntil || session.PlayerCar is not { LapDist: >= 0 } me
            || alongside || Racing(session, me))
        {
            return null;
        }
        double timeLeft = windows.Count == 0 ? double.PositiveInfinity : TimeLeftS(windows, me.LapDist, lapS);
        int i = _held.FindIndex(h => LengthS(h.Fact) <= timeLeft);
        if (i < 0)
        {
            return null;
        }
        EventFact due = _held[i].Fact;
        _held.RemoveAt(i);
        _busyUntil = now + LengthS(due);
        return due;
    }

    /// <summary>Estimated seconds to say a call.</summary>
    public static double LengthS(EventFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        return fact.ToSpeech().Split(' ', StringSplitOptions.RemoveEmptyEntries).Length * SecondsPerWord;
    }

    /// <summary>Seconds left in the window he's in at his lap pace; 0 outside one or without a lap time. A window
    /// round the whole lap (a flat-out oval) has no end: a full lap is always left, so the line isn't a false end
    /// that pushes a call onto spot 1's lap call there (Chris, 12-10).</summary>
    public static double TimeLeftS(IReadOnlyList<StraightWindow> windows, double lapDist, double? lapS)
    {
        ArgumentNullException.ThrowIfNull(windows);
        if (lapS is not { } lap)
        {
            return 0;
        }
        foreach (StraightWindow w in windows)
        {
            if (w.Length >= 1)
            {
                return lap;
            }
            double into = (((lapDist - w.Start) % 1) + 1) % 1;
            if (into < w.Length)
            {
                return (w.Length - into) * lap;
            }
        }
        return 0;
    }

    /// <summary>A car on the track within <see cref="RacingRangeS"/> of him, ahead or behind, any lap.</summary>
    private bool Racing(Session session, Car me)
    {
        double estLap = session.Info?.EstLapTimeS ?? 0;
        if (me.EstTimeS is not { } mine || estLap <= 0)
        {
            return false;
        }
        foreach (Car car in session.Cars.Values)
        {
            if (car.Idx == me.Idx || car.TrackSurface != TrackSurface.OnTrack || car.OnPitRoad || car.EstTimeS is not { } est)
            {
                continue;
            }
            double apart = Math.Abs((((est - mine) % estLap) + estLap) % estLap);
            if (Math.Min(apart, estLap - apart) < RacingRangeS)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Still worth saying. A car that went off: while it's still ahead of him (passed, the pass
    /// call has it), on the track and within the window.</summary>
    private bool Relevant(EventFact fact, Session session) => fact switch
    {
        WentOffFact off => session.PlayerCar is { } me && session.Cars.TryGetValue(off.CarIdx, out Car? car)
            && !car.OnPitRoad && car.TrackSurface != TrackSurface.NotInWorld && car.Position < me.Position
            && Gaps.LiveS(session, car, me) is { } gap && gap <= WentOffWindowS,
        _ => true,
    };
}
