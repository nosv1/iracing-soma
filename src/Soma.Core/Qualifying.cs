namespace Soma;

/// <summary>Qualifying calls (Chris, 12-09; per lap 12-11). After each of his timed laps, once iRacing has posted it (1.4 to
/// 2.0 s after the line; his, 12-26): his position and gap to P1 by iRacing's time for his lap, ranked
/// against everyone's posted times ("Still P6, now 0.2 off P1", "No improvement, still P6"). Between his laps, places
/// lost as others post ("Down to P17"): on track only as he passes spot 1 or spot 2, the place he has then (his, 12-25,
/// Motegi: 12 calls in 2 min 35 s, "a little annoying while I'm on a hot lap"); in the pits or out of the car, once they've
/// settled for <see cref="DropSettleS"/>. When
/// the session cools down, a wrap-up ("Qualified P7, ..."). 12-11 Langley: iRacing showed the checkered halfway
/// through his second lap, so a wrap-up on the checkered spoke for his first lap only. A lap with an incident
/// doesn't count (12-11 Charlotte: four wheels off, iRacing threw the lap out, Soma said "Up to P1" from P4); nor does
/// one iRacing throws out after the line (<see cref="LapVerdictWatch"/>): "Invalid lap, still P8".</summary>
internal sealed class QualifyingWatch
{
    /// <summary>Two lap times closer than this are the same lap.</summary>
    private const double SameLapS = 0.0005;

    /// <summary>iRacing's time for his lap is this close to Soma's clock, or it's another lap's (a value left from before).</summary>
    private const double PostedNearS = 0.1;

    /// <summary>Places lost are said once no one else has posted a faster time for this long (Chris, 12-11).</summary>
    public const double DefaultDropSettleS = 5;

    /// <summary>Set on the page.</summary>
    public double DropSettleS { get; set; } = DefaultDropSettleS;

    /// <summary>The track's call spots, set by the app before each frame.</summary>
    public TrackSpots Spots { get; set; } = new();

    private bool _ended;
    private double? _lastDist;
    private double? _checkeredAt;
    private double _bestS = -1;
    private int? _saidPosition;

    /// <summary>His last timed lap, over at the line, until iRacing posts it: its number and its time on Soma's clock.</summary>
    private (int Lap, double OwnS)? _pending;

    /// <summary>iRacing hasn't posted his last lap yet: the lap call and the wrap-up wait. Set by the player.</summary>
    public bool LapOpen { get; set; }

    private (int Position, double Since)? _drop;

    public QualifyingFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any()
            || session.SessionType is not (SessionType.LoneQualify or SessionType.OpenQualify))
        {
            _ended = false;
            _checkeredAt = null;
            _bestS = -1;
            _saidPosition = null;
            _pending = null;
            _drop = null;
            _lastDist = null;
            return null;
        }
        bool atSpot = AtSpot(session);
        if (_checkeredAt is null && session.Flags.HasFlag(SessionFlags.Checkered))
        {
            _checkeredAt = session.SessionTime;
        }
        if (_pending is not null)
        {
            return LapOpen ? null : Posted(session);
        }
        if (session.State == SessionState.CoolDown)
        {
            return _ended || LapOpen ? null : WrapUp(session);
        }
        QualifyingFact? lap = NewLap(session);
        return lap is not null || _pending is not null ? lap : Dropped(session, atSpot); // a lap waiting carries the drops
    }

    /// <summary>A lap that doesn't count: where the best one leaves him, if there is one.</summary>
    private QualifyingFact Invalid(Session session)
    {
        int? before = _saidPosition;
        if (_bestS <= 0)
        {
            _saidPosition = null;
            return new QualifyingFact(0, null, null, null, QualifyingCall.Invalid);
        }
        QualifyingFact standing = Standing(session, _bestS, QualifyingCall.Invalid);
        _saidPosition = standing.Position;
        return standing with { Before = before };
    }

    private static bool OnTrack(Session session) => session.PlayerInCar && !session.PlayerOnPitRoad;

    /// <summary>He passed spot 1 or spot 2 on track this frame.</summary>
    private bool AtSpot(Session session)
    {
        double? now = OnTrack(session) && session.PlayerCar is { LapDist: >= 0 } me ? me.LapDist : null;
        double? was = _lastDist;
        _lastDist = now;
        return was is { } from && now is { } to
            && (CallScheduler.Passed(from, to, Spots.Spot1) || CallScheduler.Passed(from, to, Spots.Spot2));
    }

    /// <summary>His timed lap, at the line: invalid now if it had an incident, else it waits for iRacing's time. The out lap
    /// has no time. A lap started after the
    /// checkered is a cool-down lap: ignored (Chris, 12-11). The checkered can come mid-lap (Langley: halfway
    /// through his second lap), so it's the lap's start that counts.</summary>
    private QualifyingFact? NewLap(Session session)
    {
        if (session.PlayerCar is not { NewLapDetected: true } me
            || !me.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) || laps.Count == 0
            || laps[laps.Keys.Max()] is not { LapTimeS: { } lap } done || lap <= 0
            || done.EstimatedTimestamp - lap > _checkeredAt)
        {
            return null;
        }
        _drop = null;
        if (done.Clean == false)
        {
            return Invalid(session);
        }
        _pending = (done.LapNumber, lap);
        return LapOpen ? null : Posted(session);
    }

    /// <summary>iRacing has posted his lap, or there's nothing to wait for (recordings without it): said, improved or not, by
    /// iRacing's time as everyone else's is (12-26 Michigan, his flag: Soma's clock had his 38.084 at 38.101, behind 38.090 and
    /// 38.097, and said "Qualified P12" for P10); invalid if iRacing threw it out (12-25 Langley, a touch of the wall).</summary>
    private QualifyingFact Posted(Session session)
    {
        if (_pending is not { } pending)
        {
            throw new InvalidOperationException("No lap is waiting for iRacing's time.");
        }
        _pending = null;
        if (session.PlayerCar is { } me && me.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps)
            && laps.TryGetValue(pending.Lap, out Lap? done) && done.Clean == false)
        {
            return Invalid(session);
        }
        double lap = session.PlayerLastLapS is { } posted && posted > 0 && Math.Abs(posted - pending.OwnS) <= PostedNearS
            ? posted
            : pending.OwnS;
        bool improved = _bestS <= 0 || lap < _bestS - SameLapS;
        _bestS = improved ? lap : _bestS;
        int? before = _saidPosition;
        QualifyingCall call = before is null ? QualifyingCall.FirstLap
            : improved ? QualifyingCall.Improved : QualifyingCall.NoImprovement;
        QualifyingFact standing = Standing(session, _bestS, call);
        _saidPosition = standing.Position;
        return standing with { Before = before };
    }

    /// <summary>Others posting faster times push him down: on track said at a spot, else once the place has held for
    /// <see cref="DropSettleS"/>; each new drop restarts the wait.</summary>
    private QualifyingFact? Dropped(Session session, bool atSpot)
    {
        if (_saidPosition is not { } said || _bestS <= 0)
        {
            return null;
        }
        int now = 1 + OthersFastest(session).Count(t => t < _bestS);
        if (now <= said)
        {
            _drop = null;
            return null;
        }
        if (OnTrack(session))
        {
            _drop = null;
            _saidPosition = atSpot ? now : said;
            return atSpot ? new QualifyingFact(now, null, null, null, QualifyingCall.Dropped) : null;
        }
        if (_drop is not { } drop || drop.Position != now)
        {
            _drop = (now, session.SessionTime);
            return null;
        }
        if (session.SessionTime - drop.Since < DropSettleS)
        {
            return null;
        }
        _saidPosition = now;
        _drop = null;
        return new QualifyingFact(now, null, null, null, QualifyingCall.Dropped);
    }

    /// <summary>Once, as the session cools down: where he qualified.</summary>
    private QualifyingFact? WrapUp(Session session)
    {
        double best = _bestS > 0 ? _bestS : MyPostedTime(session);
        if (best <= 0)
        {
            return null;
        }
        _ended = true;
        return Standing(session, best, QualifyingCall.Final);
    }

    /// <summary>His place with this best lap among everyone else's posted times, the gap to P1 (to P2 when he's P1),
    /// and the gap to the iRating line when that place is ahead of him.</summary>
    private static QualifyingFact Standing(Session session, double best, QualifyingCall call)
    {
        double[] others = [.. OthersFastest(session).Order()];
        int position = 1 + others.Count(t => t < best);
        double? gap = others.Length == 0 ? null : position == 1 ? others[0] - best : best - others[0];
        int? line = session.Info is { } info && FieldRatings.From(info) is { } field
            ? IRating.BreakEvenPosition(field.Ratings, field.Me)
            : null;
        double? toLine = line is { } l && l >= 1 && l < position ? best - others[l - 1] : null;
        return new QualifyingFact(position, gap, toLine is null ? null : line, toLine, call);
    }

    /// <summary>The other posted times in his class (12-13: "always position in class").</summary>
    private static IEnumerable<double> OthersFastest(Session session)
    {
        int myClass = ClassOf(session, session.PlayerCarIdx);
        return Results(session).Where(r => r.CarIdx != session.PlayerCarIdx && r.FastestTimeS > 0 && ClassOf(session, r.CarIdx) == myClass)
            .Select(r => r.FastestTimeS);
    }

    /// <summary>A car's class from the session info; 0 when it isn't listed (old fixtures carry no classes).</summary>
    private static int ClassOf(Session session, int carIdx) =>
        session.Info?.Drivers.FirstOrDefault(d => d.CarIdx == carIdx)?.CarClassId ?? 0;

    private static double MyPostedTime(Session session) =>
        Results(session).FirstOrDefault(r => r.CarIdx == session.PlayerCarIdx)?.FastestTimeS ?? -1;

    private static IReadOnlyList<ResultEntry> Results(Session session) =>
        session.Info?.FindSession(session.SessionNum)?.Results ?? [];
}
