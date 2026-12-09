namespace Soma.App;

/// <summary>Frame in, calls out: the spotter first (lowest latency), then the engineer's
/// facts. Live and replay both feed it.</summary>
internal sealed class Pipeline(
    Player player, SettingsStore? settings, Action<SpotterCall, double> onSpotter, Action<EventFact, double> onFact)
{
    /// <summary>Errors logged in full before going quiet (then every Nth), so a bad var
    /// can't flood the console at 60 Hz.</summary>
    private const int ErrorsLoggedInFull = 5;
    private const int ErrorLogEvery = 600;

    private readonly Spotter _spotter = new();
    private readonly CallScheduler _scheduler = new();
    private WeekendInfo? _weekend;

    /// <summary>The track of the latest frame (the settings page sets its spots); null before one.</summary>
    public WeekendInfo? Weekend => Volatile.Read(ref _weekend);
    private Session? _session;
    private static readonly SomaSettings Defaults = new();
    private int _errors;

    /// <summary>Frames that threw (logged, then skipped). The transcript reports it.</summary>
    public int Errors => _errors;

    public void Handle(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        Volatile.Write(ref _weekend, frame.Info.Weekend);
        SomaSettings? current = settings?.Current;
        if (current is not null)
        {
            _spotter.ClearHoldS = current.ClearHoldS;
            _spotter.StillThereIntervalS = current.StillThereS;
            _spotter.CountDropHoldS = current.CountDropHoldS;
        }
        if (_spotter.Update((CarLeftRight)frame.CarLeftRight, frame.SessionTime, frame.IsOnTrack) is { } call)
        {
            onSpotter(call, frame.SessionTime);
        }

        // A bad frame costs the engineer one frame, never the spotter or the run.
        try
        {
            StuffPacket packet = Handler.DoStuff(_session, frame, player);
            _session = packet.Session;
            SomaSettings rules = current ?? Defaults;
            double? lapDist = _session.PlayerCar?.LapDist;
            TrackSpots spots = rules.SpotsFor(frame.Info.Weekend.TrackId);
            foreach (EventFact fact in _scheduler.Due(packet.EventFacts, lapDist, rules.MomentsOf, spots))
            {
                onFact(fact, frame.SessionTime);
            }
        }
        catch (Exception e) when (e is CorruptRecordingException or KeyNotFoundException
            or InvalidOperationException or ArgumentException)
        {
            _errors++;
            if (_errors <= ErrorsLoggedInFull || _errors % ErrorLogEvery == 0)
            {
                Log.Error($"frame at tick {frame.SessionTick} skipped ({_errors} so far)", e);
            }
        }
    }
}
