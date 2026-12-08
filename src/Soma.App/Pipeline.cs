namespace Soma.App;

/// <summary>Frame in, calls out: the spotter first (lowest latency), then the engineer's
/// facts. Live and replay both feed it.</summary>
internal sealed class Pipeline(Player player, Action<SpotterCall, double> onSpotter, Action<EventFact, double> onFact)
{
    /// <summary>Errors logged in full before going quiet (then every Nth), so a bad var
    /// can't flood the console at 60 Hz.</summary>
    private const int ErrorsLoggedInFull = 5;
    private const int ErrorLogEvery = 600;

    private readonly Spotter _spotter = new();
    private Session? _session;
    private int _errors;

    public void Handle(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (_spotter.Update((CarLeftRight)frame.CarLeftRight, frame.SessionTime, frame.IsOnTrack) is { } call)
        {
            onSpotter(call, frame.SessionTime);
        }

        // A bad frame costs the engineer one frame, never the spotter or the run.
        try
        {
            StuffPacket packet = Handler.DoStuff(_session, frame, player);
            _session = packet.Session;
            foreach (EventFact fact in packet.EventFacts)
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
