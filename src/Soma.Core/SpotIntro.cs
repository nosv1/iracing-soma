namespace Soma;

/// <summary>Where the two spots are (Chris, 12-09, as in the ACC Soma): on his first lap of each
/// practice and qualifying session, "Spot 1" and "Spot 2" as he drives past them, on track (not the
/// pit lane), each once per session. Never in a race.</summary>
internal sealed class SpotIntro
{
    private readonly HashSet<int> _said = [];
    private double? _prevLapDist;

    public SpotFact? Update(Session session, TrackSpots spots)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(spots);
        if (session.Events.OfType<SessionChanged>().Any())
        {
            _said.Clear();
            _prevLapDist = null;
        }
        Car? me = session.PlayerCar;
        if (session.SessionType is not (SessionType.Practice or SessionType.LoneQualify or SessionType.OpenQualify)
            || _said.Count == 2 || !session.PlayerInCar || me is not { TrackSurface: TrackSurface.OnTrack, LapDist: >= 0 })
        {
            _prevLapDist = null;
            return null;
        }
        double now = me.LapDist;
        double? prev = _prevLapDist;
        _prevLapDist = now;
        if (prev is not { } before)
        {
            return null;
        }
        foreach ((int number, double at) in new[] { (1, spots.Spot1), (2, spots.Spot2) })
        {
            if (!_said.Contains(number) && CallScheduler.Passed(before, now, at))
            {
                _said.Add(number);
                return new SpotFact(number);
            }
        }
        return null;
    }
}
