namespace Soma;

/// <summary>Moments in a caution that calls can be ticked for (Chris, 12-09 after Pocono).</summary>
internal enum CautionMoment
{
    /// <summary>His first crossing behind the pace car: pits closed, things calm. Strategy.</summary>
    FirstLine,

    /// <summary>His first crossing after a whole lap with the pits open: whoever was stopping has.</summary>
    AfterPits,
}

/// <summary>When each caution moment comes (checked on Pocono, 12-09: caution 613.7 s, first line
/// 632.9, pits open 705.7, he pitted 726.6-761.9, after the pits 852.1, green 964.6). Each once a caution.</summary>
internal sealed class CautionClock
{
    private bool _inCaution;
    private bool _firstSaid;
    private bool _afterSaid;
    private double? _pitsOpenSince;
    private double? _lastCrossing;

    /// <summary>He has been on pit road in this caution: a pit call now is stale (12-09).</summary>
    public bool PittedThisCaution { get; private set; }

    public CautionMoment? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || !session.CautionOut)
        {
            _inCaution = false;
            PittedThisCaution = false;
            return null;
        }
        if (!_inCaution)
        {
            _inCaution = true;
            _firstSaid = _afterSaid = false;
            _pitsOpenSince = null;
            _lastCrossing = null;
            PittedThisCaution = false;
        }
        PittedThisCaution |= session.PlayerOnPitRoad;
        _pitsOpenSince = session.PitsOpen ? _pitsOpenSince ?? session.SessionTime : null;
        if (session.PlayerCar is not { NewLapDetected: true })
        {
            return null;
        }
        double? lapStart = _lastCrossing;
        _lastCrossing = session.SessionTime;
        if (!_firstSaid)
        {
            _firstSaid = true;
            return CautionMoment.FirstLine;
        }
        if (!_afterSaid && _pitsOpenSince is { } open && lapStart is { } start && start >= open)
        {
            _afterSaid = true;
            return CautionMoment.AfterPits;
        }
        return null;
    }
}
