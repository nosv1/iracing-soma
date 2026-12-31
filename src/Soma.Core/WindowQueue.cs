namespace Soma;

/// <summary>
/// Calls that can wait for a call window (Chris, 12-10): held until he is in a window (<see cref="StraightWindow"/>)
/// with time left to finish the line, and not racing anyone (no car within <see cref="RacingRangeS"/> ahead
/// or behind on the track, none alongside). Spot 1 and spot 2 calls don't come here. Each held call is
/// checked every frame and dropped once it's no longer worth saying: older than <see cref="MaxAgePercent"/>
/// of his lap (<see cref="DefaultMaxAgeS"/> before he has a lap time), once a window has opened since it
/// was held (every call gets one chance: at Lanier, 20 % of a 15 s lap was gone before the next straight),
/// or no longer relevant (<see cref="Relevant"/>). A call longer than every window at the track (short
/// ovals: Lanier's two are 1.3 and 1.5 s) goes at the start of the longest one. A track with no windows
/// known yet says them at once, racing rule aside. One call at a time: the next waits until the last is done. Best
/// laps and his answers aren't dropped for age: they're said at his next line crossing instead (12-12, his; answers 12-30).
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

    private sealed class Held(EventFact fact, double at)
    {
        public EventFact Fact { get; } = fact;
        public double At { get; } = at;
        /// <summary>A window has opened (or he was in a whole-lap one) since it was held.</summary>
        public bool HadAChance { get; set; }
    }

    private readonly List<Held> _held = [];
    private double _busyUntil = double.NegativeInfinity;
    private bool _wasInWindow;

    /// <summary>A call too good to drop that waited too long (12-12, his: best laps; in a pack a window rarely opens):
    /// said at his next line crossing instead, racing or not. The newest only.</summary>
    private EventFact? _atLine;

    /// <summary>Too good to drop: best laps (12-12, his), and an answer he asked for (12-30), unlike its "Say again".</summary>
    private static bool SaidAnyway(EventFact fact) => fact is BestLapFact or AnswerFact { Request: not null };

    public int Count => _held.Count + (_atLine is null ? 0 : 1);

    /// <summary>The calls waiting, to render ahead.</summary>
    public IEnumerable<EventFact> Waiting => _atLine is { } line ? [.. _held.Select(h => h.Fact), line] : _held.Select(h => h.Fact);

    public void Hold(EventFact fact, double now)
    {
        ArgumentNullException.ThrowIfNull(fact);
        if (fact is CarPitsFact newer)
        {
            _held.RemoveAll(h => h.Fact is CarPitsFact older && older.CarIdx == newer.CarIdx); // what's known now, not before it
        }
        if (_held.Count >= MaxHeld)
        {
            _held.RemoveAt(0);
        }
        _held.Add(new Held(fact, now));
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
            _atLine = null;
            return null;
        }
        double now = session.SessionTime;
        double? lapS = Gaps.Pace(session);
        double maxAge = lapS is { } lap ? lap * MaxAgePercent / 100 : DefaultMaxAgeS;
        StraightWindow? inWindow = session.PlayerCar is { LapDist: >= 0 } car ? Containing(windows, car.LapDist) : null;
        bool opened = windows.Count == 0 || (inWindow is { } w && (!_wasInWindow || w.Length >= 1));
        _wasInWindow = inWindow is not null;
        foreach (Held h in _held.Where(_ => opened))
        {
            h.HadAChance = true;
        }
        foreach (Held h in _held.Where(h => h.HadAChance && now - h.At > maxAge && SaidAnyway(h.Fact)))
        {
            _atLine = h.Fact; // the newest last
        }
        _held.RemoveAll(h => (h.HadAChance && now - h.At > maxAge) || !Relevant(h, session));
        if (_atLine is { } anyway && session.PlayerCar is { NewLapDetected: true })
        {
            _atLine = null;
            _busyUntil = now + LengthS(anyway);
            return anyway;
        }
        if (_held.Count == 0 || now < _busyUntil || session.PlayerCar is not { LapDist: >= 0 } me
            || alongside || Racing(session, me))
        {
            return null;
        }
        double timeLeft = windows.Count == 0 ? double.PositiveInfinity : TimeLeftS(windows, me.LapDist, lapS);
        // Longer than every window here: said at the start of the longest one, the best place there is.
        double longest = windows.Count == 0 || lapS is not { } pace ? double.PositiveInfinity : windows.Max(x => x.Length) * pace;
        bool inLongest = inWindow is { } here && here.Length >= windows.Max(x => x.Length);
        int i = _held.FindIndex(h => Fits(LengthS(h.Fact), timeLeft, inLongest, longest));
        if (i < 0)
        {
            return null;
        }
        EventFact due = _held[i].Fact;
        _held.RemoveAt(i);
        _busyUntil = now + LengthS(due);
        return due;
    }

    /// <summary>A call this long goes now: it finishes before the window ends, or it's longer than every window
    /// at the track (<paramref name="longestS"/>) and he's in the longest one.</summary>
    public static bool Fits(double lengthS, double timeLeftS, bool inLongest, double longestS) =>
        lengthS <= timeLeftS || (inLongest && lengthS > longestS);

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

    /// <summary>The window he's in, if any.</summary>
    public static StraightWindow? Containing(IReadOnlyList<StraightWindow> windows, double lapDist)
    {
        ArgumentNullException.ThrowIfNull(windows);
        foreach (StraightWindow w in windows)
        {
            if (w.Length >= 1 || (((lapDist - w.Start) % 1) + 1) % 1 < w.Length)
            {
                return w;
            }
        }
        return null;
    }

    /// <summary>A car on the track within <see cref="RacingRangeS"/> of him, ahead or behind, any lap.</summary>
    private bool Racing(Session session, Car me)
    {
        double estLap = session.Info?.EstLapTimeS ?? 0;
        if (me.EstTimeS is not { } mine || estLap <= 0)
        {
            return false;
        }
        foreach (Car car in session.OnRoad)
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
    /// call has it), on the track and within the window. A car pitting: until it's out, by the time worked out
    /// and by its pit-road flag, once past that flag's flicker as it goes in.</summary>
    private bool Relevant(Held held, Session session) => held.Fact switch
    {
        WentOffFact off => session.PlayerCar is { } me && session.Cars.TryGetValue(off.CarIdx, out Car? car)
            && !car.OnPitRoad && car.TrackSurface != TrackSurface.NotInWorld && !Handler.OnOtherSide(off, session)
            && Gaps.LiveS(session, car, me) is { } gap && gap <= WentOffWindowS,
        CarPitsFact pits => session.SessionTime <= pits.Exit.AtS + CarPitsFact.StaleAfterS
            && (pits.Moment == CarPitsMoment.Leaving || StillIn(held, pits.CarIdx, session)),
        CarPenaltyFact penalty => StillIn(held, penalty.CarIdx, session),
        _ => true,
    };

    private static bool StillIn(Held held, int carIdx, Session session) => session.SessionTime - held.At < CarPitsWatch.FlickerS
        || (session.Cars.TryGetValue(carIdx, out Car? pitting) && pitting.OnPitRoad);
}
