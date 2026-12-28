namespace Soma;

/// <summary>His slowest speed through each turn in practice, against his best lap's (his, 12-28: "that's actually useful"; the ACC
/// Soma's live minimum speeds were jumpy, iRacing's 60 Hz speed isn't). A turn's stretch runs from halfway back to the turn before
/// (no more than <see cref="BeforeM"/>) to halfway on to the next (no more than <see cref="AfterM"/>); at its end, the slowest speed
/// in it is said when it differs from his best lap's there by at least <see cref="FromKph"/> and no more than <see cref="UpToKph"/>
/// (a spin or a stop isn't a corner speed). Silent on the out lap, after leaving the track or entering pit road in the stretch, and
/// until he has a green lap. The track's turns as everywhere (his, else Soma's picks). Numbers are Claude's defaults (12-28).</summary>
internal sealed class MinSpeedWatch
{
    public const double DefaultFromKph = 3;
    public const double DefaultUpToKph = 25;

    /// <summary>A turn's stretch starts no further back than this (a braking zone).</summary>
    public const double BeforeM = 300;

    /// <summary>A turn's stretch ends no further on than this: the call comes on the way out, not down the straight.</summary>
    public const double AfterM = 150;

    /// <summary>Rule 3: turns on one track (as <see cref="Corners.Max"/>).</summary>
    public const int MaxTurns = Corners.Max;

    public double FromKph { get; set; } = DefaultFromKph;
    public double UpToKph { get; set; } = DefaultUpToKph;

    private string _session = "";
    private double[] _turns = [];
    private double[] _before = []; // each turn's stretch back from it, share of the lap
    private double[] _after = [];
    private double[] _lapMins = []; // m/s, each turn's latest pass; NaN when spoiled or not yet driven
    private double[] _bestMins = [];
    private double? _bestLapS;
    private int _inTurn = -1;
    private double _min;
    private bool _spoiled;

    public MinSpeedFact? Update(Session session, IReadOnlyList<double> turnPcts)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(turnPcts);
        Reset(session, turnPcts);
        Car? me = session.PlayerCar;
        if (_turns.Length == 0 || session.SessionType is not (SessionType.Practice or SessionType.Unknown)
            || !session.PlayerInCar || me is null || me.LapDist < 0)
        {
            _inTurn = -1;
            return null;
        }
        if (me.Events.Contains(CarEvent.NewLap))
        {
            LapDone(session, me);
        }
        int turn = TurnAt(me.LapDist);
        MinSpeedFact? said = null;
        if (turn != _inTurn)
        {
            said = Leave(me);
            (_inTurn, _min, _spoiled) = (turn, double.MaxValue, false);
        }
        if (turn >= 0)
        {
            _min = Math.Min(_min, session.SpeedMs);
            _spoiled |= me.OnPitRoad || me.TrackSurface != TrackSurface.OnTrack;
        }
        return said;
    }

    /// <summary>A new session or new turns start fresh: a best lap's speeds belong to its turns.</summary>
    private void Reset(Session session, IReadOnlyList<double> turnPcts)
    {
        string key = $"{session.SubSessionId}:{session.SessionNum}:{session.TrackLengthM}";
        double[] turns = [.. turnPcts.Take(MaxTurns)];
        if (key == _session && turns.SequenceEqual(_turns))
        {
            return;
        }
        (_session, _turns, _bestLapS, _inTurn) = (key, turns, null, -1);
        _lapMins = [.. turns.Select(_ => double.NaN)];
        _bestMins = [.. _lapMins];
        double lengthM = session.TrackLengthM > 0 ? session.TrackLengthM : 1;
        int n = turns.Length;
        _before = [.. turns.Select((t, i) => Math.Min(BeforeM / lengthM, Wrapped(t - turns[(i + n - 1) % n], n) / 2))];
        _after = [.. turns.Select((t, i) => Math.Min(AfterM / lengthM, Wrapped(turns[(i + 1) % n] - t, n) / 2))];
    }

    /// <summary>The share of the lap from one turn on to another, 0 to 1; one turn alone is a whole lap from itself.</summary>
    private static double Wrapped(double gap, int turns) => turns == 1 ? 1 : (gap % 1 + 1) % 1;

    /// <summary>The turn whose stretch he's in, or -1.</summary>
    private int TurnAt(double lapPct)
    {
        for (int i = 0; i < _turns.Length; i++)
        {
            double d = lapPct - _turns[i];
            d = d > 0.5 ? d - 1 : d < -0.5 ? d + 1 : d;
            if (d >= -_before[i] && d <= _after[i])
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>A green lap faster than his best becomes the one each turn is held against.</summary>
    private void LapDone(Session session, Car me)
    {
        if (BestLapWatch.GreenLapS(session, me) is not { } lapS || lapS >= (_bestLapS ?? double.MaxValue))
        {
            return;
        }
        _bestLapS = lapS;
        _bestMins = [.. _lapMins];
    }

    /// <summary>Leaving a turn's stretch: keep its slowest speed, and say it against the best lap's when it's far enough off.</summary>
    private MinSpeedFact? Leave(Car me)
    {
        if (_inTurn < 0 || _inTurn >= _turns.Length)
        {
            return null;
        }
        double now = _spoiled || _min == double.MaxValue ? double.NaN : _min;
        _lapMins[_inTurn] = now;
        double best = _bestMins[_inTurn];
        if (double.IsNaN(now) || double.IsNaN(best) || me.OnOutLap)
        {
            return null;
        }
        double diffKph = (now - best) * 3.6;
        int said = (int)Math.Round(diffKph, MidpointRounding.AwayFromZero);
        return Math.Abs(diffKph) >= FromKph && Math.Abs(diffKph) <= UpToKph && said != 0 ? new MinSpeedFact(_inTurn + 1, said) : null;
    }
}
