namespace Soma;

/// <summary>Qualifying wrap-up (Chris, 12-09). After his checkered, once his result is in the YAML
/// (about 13 s later in the 12-09 lone qualifying): his position, the gap to P1 (to P2 when he's
/// P1), and the gap to the iRating line when that position is ahead of him. Then, until the session
/// ends, each position he drops as others' results arrive (P6 to P7 then, with 10 of 21 in).</summary>
internal sealed class QualifyingWatch
{
    private bool _checkered;
    private int? _saidPosition;

    public QualifyingFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Events.OfType<SessionChanged>().Any()
            || session.SessionType is not (SessionType.LoneQualify or SessionType.OpenQualify))
        {
            _checkered = false;
            _saidPosition = null;
            return null;
        }
        _checkered |= session.Flags.HasFlag(SessionFlags.Checkered);
        if (!_checkered || Results(session) is not { } results
            || results.FirstOrDefault(r => r.CarIdx == session.PlayerCarIdx && r.FastestTimeS > 0) is not { } mine)
        {
            return null;
        }
        if (_saidPosition is null)
        {
            _saidPosition = mine.Position;
            return Wrap(session, results, mine);
        }
        if (mine.Position > _saidPosition)
        {
            _saidPosition = mine.Position;
            return new QualifyingFact(mine.Position, null, null, null, Dropped: true);
        }
        return null;
    }

    private static IReadOnlyList<ResultEntry>? Results(Session session) =>
        session.Info?.FindSession(session.SessionNum)?.Results is { Count: > 0 } results ? results : null;

    private static QualifyingFact Wrap(Session session, IReadOnlyList<ResultEntry> results, ResultEntry mine)
    {
        double? TimeAt(int position) =>
            results.FirstOrDefault(r => r.Position == position && r.FastestTimeS > 0)?.FastestTimeS;
        double? toP1 = mine.Position == 1 ? TimeAt(2) - mine.FastestTimeS : mine.FastestTimeS - TimeAt(1);
        int? line = session.Info is { } info && FieldRatings.From(info) is { } field
            ? IRating.BreakEvenPosition(field.Ratings, field.Me)
            : null;
        double? toLine = line is { } l && l >= 1 && l < mine.Position ? mine.FastestTimeS - TimeAt(l) : null;
        return new QualifyingFact(mine.Position, toP1, toLine is null ? null : line, toLine, Dropped: false);
    }
}
