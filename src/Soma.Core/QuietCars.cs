namespace Soma;

/// <summary>The cars a call has been said about, and which are still quiet: not said again for <paramref name="quietS"/> seconds.
/// Forgotten in another session, where iRacing's clock starts over (12-25: a car counted in at 1,500 s of practice was quiet for the
/// race's first 1,560 s; five watches each kept this for themselves, and three of them forgot nothing).</summary>
internal sealed class QuietCars(double quietS)
{
    /// <summary>Rule 3: cars remembered (the field, at most).</summary>
    public const int MaxCars = 64;

    private readonly Dictionary<int, double> _saidAt = [];
    private (int Event, int Session) _in = (-1, -1);

    public bool IsQuiet(Session session, int carIdx)
    {
        ArgumentNullException.ThrowIfNull(session);
        StartOver(session);
        return _saidAt.TryGetValue(carIdx, out double at) && session.SessionTime - at < quietS;
    }

    public void Said(Session session, int carIdx)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegative(carIdx);
        StartOver(session);
        if (_saidAt.Count >= MaxCars && !_saidAt.ContainsKey(carIdx))
        {
            _saidAt.Clear();
        }
        _saidAt[carIdx] = session.SessionTime;
    }

    private void StartOver(Session session)
    {
        (int, int) now = (session.SubSessionId, session.SessionNum);
        if (now != _in)
        {
            _saidAt.Clear();
            _in = now;
        }
    }
}
