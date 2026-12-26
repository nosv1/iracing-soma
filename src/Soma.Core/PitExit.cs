namespace Soma;

/// <summary>Where a car leaving the pits is when he gets there.</summary>
internal enum PitExitPlace
{
    /// <summary>In front of him, and still in front at the first turn.</summary>
    Ahead,

    /// <summary>In front of him, and he's past it before the first turn.</summary>
    Closing,

    /// <summary>Level with him at the exit.</summary>
    Beside,
}

/// <summary>A car leaving the pits as he gets there (his, 12-24: "any car exiting the pits needs to be made aware of"; DRE's
/// call never said "where the people are at"). The spotter's, from clips rendered ahead.</summary>
internal sealed record PitExitFact(int Cars, PitExitPlace Place) : EventFact
{
    public override string ToSpeech() => PitExitPhrases.Of(Cars, Place);
}

/// <summary>Every phrase the pit exit call uses, each rendered once per voice and kept.</summary>
internal static class PitExitPhrases
{
    /// <summary>Rule 3: numbers with a clip; more cars than this say this many.</summary>
    public const int MaxCars = 9;

    public static string Of(int cars, PitExitPlace place)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cars, 1);
        string who = cars == 1 ? "Car" : $"{Math.Min(cars, MaxCars)} cars";
        return place switch
        {
            PitExitPlace.Ahead => $"{who} exiting pits, ahead of you",
            PitExitPlace.Closing => $"{who} exiting pits, you're closing fast",
            PitExitPlace.Beside => $"{who} exiting pits, beside you",
            _ => throw new ArgumentOutOfRangeException(nameof(place), place, "unknown place"),
        };
    }

    public static IEnumerable<string> All() =>
        Enumerable.Range(1, MaxCars).SelectMany(cars => Enum.GetValues<PitExitPlace>().Select(place => Of(cars, place)));
}

/// <summary>How long he takes over each piece of the lap, from the last time he drove it on track: his time to a place ahead,
/// corners and all, which distance at a lap's average speed isn't.</summary>
internal sealed class LapClock
{
    /// <summary>Rule 3: pieces a lap is cut into.</summary>
    public const int Pieces = 200;

    /// <summary>A step longer than this, in laps, is a tow, a reset or a gap in the frames.</summary>
    private const double MaxStep = 0.02;

    private readonly double?[] _tookS = new double?[Pieces];
    private (double AtS, double Dist)? _last;
    private (int Piece, double AtS)? _edge;

    /// <summary>One frame of his; <paramref name="atPace"/> false (pit road, the garage, an out lap, a caution) breaks the
    /// piece he was in.</summary>
    public void Update(double nowS, double dist, bool atPace)
    {
        if (!atPace || dist is < 0 or >= 1)
        {
            (_last, _edge) = (null, null);
            return;
        }
        if (_last is { } last)
        {
            double step = Ahead(last.Dist, dist);
            if (nowS <= last.AtS || step > MaxStep)
            {
                _edge = null;
            }
            else
            {
                Cross(last.AtS, last.Dist, nowS, step);
            }
        }
        _last = (nowS, dist);
    }

    /// <summary>Every piece's start he passed this step (at most <see cref="MaxStep"/> of the lap's).</summary>
    private void Cross(double fromS, double fromDist, double nowS, double step)
    {
        int first = (int)Math.Floor(fromDist * Pieces) + 1;
        for (int edge = first; edge <= first + (int)(MaxStep * Pieces) + 1; edge++)
        {
            double part = ((double)edge / Pieces) - fromDist;
            if (part > step)
            {
                return;
            }
            double atS = fromS + (part / step * (nowS - fromS));
            int piece = edge % Pieces;
            if (_edge is { } start && (start.Piece + 1) % Pieces == piece)
            {
                _tookS[start.Piece] = atS - start.AtS;
            }
            _edge = (piece, atS);
        }
    }

    /// <summary>Seconds from one place on the lap to another ahead of it; pieces he hasn't driven at pace go
    /// by <paramref name="lapS"/>, a lap at the speed to assume.</summary>
    public double Between(double from, double to, double lapS)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lapS);
        double left = Ahead(from, to) * Pieces;
        double at = from * Pieces;
        double seconds = 0;
        for (int i = 0; i <= Pieces && left > 1e-9; i++)
        {
            double part = Math.Min(left, Math.Floor(at) + 1 - at);
            seconds += part * (_tookS[(int)at % Pieces] ?? lapS / Pieces);
            at = Math.Floor(at) + 1;
            left -= part;
        }
        return seconds;
    }

    /// <summary>How far <paramref name="to"/> is ahead of <paramref name="from"/>, in laps, 0 to 1.</summary>
    public static double Ahead(double from, double to) => (((to - from) % 1) + 1) % 1;
}

/// <summary>Where cars leaving the pits meet the ones on track, for one frame, as fractions of the lap: the limiter line, and
/// the first turn after it or the blend line, whichever comes later (the limiter line when neither is known).</summary>
/// <paramref name="CarS"/>: seconds between the two for a car leaving. <paramref name="TurnOne"/>: the turn is the lap's first.
internal readonly record struct PitExitSpot(double Exit, double Turn, double CarS, double LimitMps, bool TurnOne);

/// <summary>
/// A car leaving the pits as he gets there (his design, 12-24), in any session, of any class, not under a caution. Timed to
/// the first turn after pit exit, where the two would meet, not to the exit line. Said once a car, when both hold:
/// it comes out in front of him, or level (<see cref="BesideS"/>); and by the first turn he's past it, level, or within
/// <see cref="WithinS"/> behind it. Four road races (498 cars leaving): 12 such, against 25 within 3 s at the line.
/// On pit road a car is timed at the speed limit once it has been in its box (12-20, the Glen: two were on their way into
/// it); from the exit to the turn by what cars leaving here have taken. Without the
/// track's turns, by the exit line alone. Not on his own out lap: he's leaving the pits with them.
/// Road courses only (his, 12-24: on an oval pit exit "varies by track", into turn one or halfway round).
/// </summary>
internal sealed class PitExitWatch
{
    /// <summary>His first number was 3 s at the exit, "may be able to be tighter"; set on the page.</summary>
    public const double DefaultWithinS = 2;

    /// <summary>Claude's: far enough out to look for the car; set on the page.</summary>
    public const double DefaultLeadS = 5;

    /// <summary>This much behind him at the exit is still level: about two car lengths at race speed.</summary>
    public const double BesideS = 0.5;

    /// <summary>Slower than this on pit road: not on its way yet.</summary>
    private const double MovingMps = 2;

    /// <summary>A car pulling out of its box gets up to the limit at this (the Glen, 12-20: 27 m from pit exit, it took 2 s
    /// longer than at the limit).</summary>
    private const double LaunchMs2 = 5.5;

    /// <summary>A car iRacing stops sending for up to this long is still the same car leaving (Monza, 12-18: gone for 3.5 s, then
    /// back 2 s in front of him).</summary>
    private const double UnseenS = 5;

    /// <summary>The first turn is looked for within this much of the lap after pit exit.</summary>
    private const double TurnWithinLap = 0.25;

    /// <summary>A car this far from pit exit, in laps, isn't about to leave.</summary>
    private const double PitRoadLap = 0.25;

    /// <summary>Before anyone has driven it: from the limit to the turn at this pull (Ricard and Monza, 12-24: 3.7 and
    /// 3.9 m/s²).</summary>
    private const double PullMs2 = 3.8;

    /// <summary>A car leaving again within this long was a double count, not a second stop.</summary>
    private const double QuietS = 30;

    /// <summary>Rule 3: cars remembered (the field), and times from exit to turn kept.</summary>
    private const int MaxCars = 64, MaxTimes = 32;

    /// <summary>The place moving by more than this, in laps, starts the times over.</summary>
    private const double MovedLap = 0.002;

    /// <summary>Times from exit to turn needed before they're used.</summary>
    private const int MinTimes = 3;

    private const double KphToMps = 1 / 3.6;

    public double WithinS { get; set; } = DefaultWithinS;

    public double LeadS { get; set; } = DefaultLeadS;

    /// <summary>The track's turns, as fractions of the lap; none: not known. Set by the app before each frame.</summary>
    public IReadOnlyList<double> Turns { get; set; } = [];

    private readonly LapClock _mine = new();
    private readonly Dictionary<int, double> _leftAt = [];
    private readonly Dictionary<int, double> _saidAt = [];
    /// <summary>Off pit road, not yet over the blend line.</summary>
    private readonly HashSet<int> _blending = [];
    /// <summary>On pit road: whether each has been in its box, and when it was last seen.</summary>
    private readonly Dictionary<int, (bool Served, double SeenAt)> _onPitRoad = [];
    private readonly Queue<double> _exitToTurnS = [];
    /// <summary>The blend line, in laps past the limiter line: where iRacing's surface goes from the pits to the track (his,
    /// 12-24: "the line where I have to stay in the pit exit area"). Spa and the Red Bull Ring: at or past turn 1.</summary>
    private readonly Queue<double> _blendAfter = [];
    private double _toTurn = -1;
    private (int Session, int Track) _at = (-1, -1);

    /// <summary>This frame's place, for <see cref="PitOutWatch"/>; null when it isn't known, and on ovals.</summary>
    public PitExitSpot? Here { get; private set; }

    public PitExitFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        StartOver(session);
        Car? me = session.PlayerCar;
        bool atPace = OnTrack(me) && session.PlayerInCar && me is { OnOutLap: false } && !session.CautionOut;
        _mine.Update(session.SessionTime, me?.LapDist ?? -1, atPace);
        Here = Find(session);
        if (Here is not { } spot)
        {
            return null;
        }
        Watch(session, me, spot);
        if (me is null || !atPace || MyTimes(session, me, spot) is not { } mine
            || mine.ExitS > LeadS)
        {
            return null;
        }
        List<(int Idx, double AtExitS, double AtTurnS)> meets = [];
        foreach (Car car in session.OnRoad.Where(c => c.Idx != me.Idx && c.InFrame(session)).Take(MaxCars))
        {
            if (ToExitS(session, car, spot) is { } its && mine.ExitS - its is >= -BesideS and { } atExit
                && mine.TurnS - (its + spot.CarS) is { } atTurn && atTurn <= WithinS
                && !(_saidAt.TryGetValue(car.Idx, out double said) && session.SessionTime - said < QuietS))
            {
                meets.Add((car.Idx, atExit, atTurn));
            }
        }
        return meets.Count == 0 ? null : Say(session, meets);
    }

    private PitExitFact Say(Session session, List<(int Idx, double AtExitS, double AtTurnS)> meets)
    {
        foreach ((int idx, _, _) in meets)
        {
            _saidAt[idx] = session.SessionTime;
        }
        // Several at once are one call, by the one he meets first.
        (_, double atExit, double atTurn) = meets.MinBy(m => m.AtTurnS);
        PitExitPlace place = atExit < BesideS ? PitExitPlace.Beside : atTurn < -BesideS ? PitExitPlace.Closing : PitExitPlace.Ahead;
        return new PitExitFact(meets.Count, place);
    }

    /// <summary>A new session or track forgets the cars; a new track its times too.</summary>
    private void StartOver(Session session)
    {
        (int, int Track) now = (session.SessionNum, session.Info?.Weekend.TrackId ?? 0);
        if (now == _at)
        {
            return;
        }
        if (now.Track != _at.Track)
        {
            _exitToTurnS.Clear();
            _blendAfter.Clear();
        }
        _leftAt.Clear();
        _saidAt.Clear();
        _onPitRoad.Clear();
        _blending.Clear();
        _at = now;
    }

    private static bool OnTrack(Car? car) =>
        car is { OnPitRoad: false, LapDist: >= 0, TrackSurface: TrackSurface.OnTrack or TrackSurface.OffTrack };

    private PitExitSpot? Find(Session session)
    {
        if (session.PitExitPct is not { } exit || session.TrackLengthM <= 0 || session.Info is not { Weekend: { PitSpeedLimitKph: > 0, IsOval: false } } info)
        {
            return null;
        }
        double limit = info.Weekend.PitSpeedLimitKph * KphToMps;
        double first = Turns.Select(t => LapClock.Ahead(exit, t)).Where(d => d is > 0 and <= TurnWithinLap).DefaultIfEmpty(0).Min();
        double toTurn = Math.Max(first, _blendAfter.Count >= MinTimes ? PitLane.Median(_blendAfter) : 0);
        if (Math.Abs(toTurn - _toTurn) > MovedLap)
        {
            _exitToTurnS.Clear(); // timed to another place
            _toTurn = toTurn;
        }
        double carS = _exitToTurnS.Count >= MinTimes
            ? PitLane.Median(_exitToTurnS)
            : (Math.Sqrt((limit * limit) + (2 * PullMs2 * toTurn * session.TrackLengthM)) - limit) / PullMs2;
        bool turnOne = Turns.Count > 0 && first > 0 && LapClock.Ahead(exit, Turns.Min()) <= first;
        return new PitExitSpot(exit, (exit + toTurn) % 1, toTurn > 0 ? carS : 0, limit, turnOne);
    }

    /// <summary>Who is on pit road and who has just left it; how long those took to the turn.</summary>
    private void Watch(Session session, Car? me, PitExitSpot spot)
    {
        foreach (Car car in session.OnRoad.Where(c => c.Idx != me?.Idx).Take(MaxCars))
        {
            if (!car.InFrame(session) || car.LapDist < 0)
            {
                if (_onPitRoad.TryGetValue(car.Idx, out (bool, double SeenAt) lost) && session.SessionTime - lost.SeenAt > UnseenS)
                {
                    _onPitRoad.Remove(car.Idx);
                }
                _leftAt.Remove(car.Idx);
            }
            else if (car.OnPitRoad)
            {
                _onPitRoad[car.Idx] = (_onPitRoad.GetValueOrDefault(car.Idx).Served || car.TrackSurface == TrackSurface.InPitStall, session.SessionTime);
                _leftAt.Remove(car.Idx);
            }
            else if (_onPitRoad.Remove(car.Idx) && LapClock.Ahead(car.LapDist, spot.Exit) is < 0.01 or > 0.99)
            {
                _leftAt[car.Idx] = session.SessionTime; // at pit exit, not a tow or a car backing out of the entry
                _blending.Add(car.Idx);
            }
            else if (_leftAt.TryGetValue(car.Idx, out double left) && LapClock.Ahead(spot.Exit, car.LapDist) is < 0.5 and { } gone
                && gone >= LapClock.Ahead(spot.Exit, spot.Turn))
            {
                _leftAt.Remove(car.Idx);
                if (!session.Unplaced.ContainsKey(car.Idx))
                {
                    Learn(session.SessionTime - left, spot);
                }
            }
            LearnBlend(session, car, spot);
        }
    }

    /// <summary>The first frame a car that left the pits is on the track proper. The pit's times and places are learned from cars
    /// iRacing has placed, as <see cref="Session.PitExitPct"/> is: they carry into the race.</summary>
    private void LearnBlend(Session session, Car car, PitExitSpot spot)
    {
        if (!_blending.Contains(car.Idx) || car.TrackSurface == TrackSurface.ApproachingPits)
        {
            return;
        }
        _blending.Remove(car.Idx);
        if (!session.Unplaced.ContainsKey(car.Idx) && car.TrackSurface == TrackSurface.OnTrack
            && LapClock.Ahead(spot.Exit, car.LapDist) is < TurnWithinLap and { } after)
        {
            if (_blendAfter.Count >= MaxTimes)
            {
                _blendAfter.Dequeue();
            }
            _blendAfter.Enqueue(after);
        }
    }

    private void Learn(double tookS, PitExitSpot spot)
    {
        if (spot.Turn == spot.Exit || tookS <= 0)
        {
            return;
        }
        if (_exitToTurnS.Count >= MaxTimes)
        {
            _exitToTurnS.Dequeue();
        }
        _exitToTurnS.Enqueue(tookS);
    }

    /// <summary>Seconds until the car is at pit exit, minus once it has left; null when it isn't leaving.</summary>
    private double? ToExitS(Session session, Car car, PitExitSpot spot)
    {
        if (_leftAt.TryGetValue(car.Idx, out double left))
        {
            return left - session.SessionTime;
        }
        double toExit = LapClock.Ahead(car.LapDist, spot.Exit);
        return _onPitRoad.GetValueOrDefault(car.Idx).Served && car.OnPitRoad && car.TrackSurface != TrackSurface.InPitStall && toExit <= PitRoadLap
            && car.LapsPerS * session.TrackLengthM is >= MovingMps and { } speed
            ? DriveS(toExit * session.TrackLengthM, speed, spot.LimitMps)
            : null;
    }

    /// <summary>Seconds to drive <paramref name="metres"/> of pit road from <paramref name="speedMps"/>, up to the limit and
    /// then at it.</summary>
    internal static double DriveS(double metres, double speedMps, double limitMps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limitMps);
        double from = Math.Min(speedMps, limitMps);
        double launchM = ((limitMps * limitMps) - (from * from)) / (2 * LaunchMs2);
        return metres <= launchM
            ? (Math.Sqrt((from * from) + (2 * LaunchMs2 * metres)) - from) / LaunchMs2
            : ((limitMps - from) / LaunchMs2) + ((metres - launchM) / limitMps);
    }

    /// <summary>His seconds to pit exit (minus once past it) and to the turn; null past the turn, or with no lap to go by.</summary>
    private (double ExitS, double TurnS)? MyTimes(Session session, Car me, PitExitSpot spot)
    {
        if ((session.PaceWindow.TypicalS(me, session.SessionNum) ?? session.Info?.EstLapTimeS) is not (> 0 and { } typicalS))
        {
            return null;
        }
        // Where he hasn't been at pace yet: his speed now (the straight before pit exit), at least the lap's average.
        double lapS = me.LapsPerS is { } speed && speed * typicalS > 1 ? 1 / speed : typicalS;
        double past = LapClock.Ahead(spot.Exit, me.LapDist), stretch = LapClock.Ahead(spot.Exit, spot.Turn);
        if (past < 0.5)
        {
            return past > stretch ? null : (-_mine.Between(spot.Exit, me.LapDist, lapS), _mine.Between(me.LapDist, spot.Turn, lapS));
        }
        double toExit = _mine.Between(me.LapDist, spot.Exit, lapS);
        return (toExit, toExit + _mine.Between(spot.Exit, spot.Turn, lapS));
    }
}
