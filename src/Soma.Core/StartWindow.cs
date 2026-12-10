namespace Soma;

/// <summary>
/// The window where iRacing's own spotter data is off (12-08: CarLeftRight said clear for ~12 s
/// after every road-course green while cars were alongside): from the race's green flag until
/// iRacing reports its first overlap, at most <see cref="MaxS"/>. Only then does Soma's side-less
/// "car alongside" stand in; outside it, iRacing knows the sideways distance Soma doesn't.
/// </summary>
internal sealed class StartWindow
{
    public const double MaxS = 30.0;

    private double? _greenAt;
    private bool _closed;
    private int _sessionNum = -1;
    private int _subSession = -1;

    /// <summary>One frame; true while the window is open.</summary>
    public bool Update(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.SessionNum != _sessionNum || frame.Info.Weekend.SubSessionId != _subSession)
        {
            (_sessionNum, _subSession, _greenAt, _closed) = (frame.SessionNum, frame.Info.Weekend.SubSessionId, null, false);
        }
        bool race = frame.Info.FindSession(frame.SessionNum) is { } entry && SessionTypes.Parse(entry.SessionType).IsRace();
        if (_closed || !race)
        {
            return false;
        }
        if (_greenAt is null && SessionFlagsExtensions.FromRaw(frame.SessionFlags).HasFlag(SessionFlags.Green))
        {
            _greenAt = frame.SessionTime;
        }
        bool overlap = frame.CarLeftRight is >= (int)CarLeftRight.CarLeft and <= (int)CarLeftRight.TwoCarsRight;
        if (_greenAt is { } green && (overlap || frame.SessionTime - green > MaxS))
        {
            _closed = true;
        }
        return _greenAt is not null && !_closed;
    }
}
