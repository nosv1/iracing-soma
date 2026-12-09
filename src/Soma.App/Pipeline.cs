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
    private Session? _session;
    private int _errors;

    /// <summary>Frames that threw (logged, then skipped). The transcript reports it.</summary>
    public int Errors => _errors;

    private static FactKind KindOf(EventFact fact) => fact switch
    {
        CaughtFact or SlowestAheadFact => FactKind.CaughtCall,
        GapFact => FactKind.GapAhead,
        FlagsChangedFact => FactKind.Flags,
        SessionChangedFact => FactKind.SessionChanged,
        _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, "fact with no settings row"),
    };

    public void Handle(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        SomaSettings? current = settings?.Current;
        if (current is not null)
        {
            _spotter.ClearHoldS = current.ClearHoldS;
            _spotter.StillThereIntervalS = current.StillThereS;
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
            foreach (EventFact fact in packet.EventFacts)
            {
                if (current is null || current.IsOn(KindOf(fact)))
                {
                    onFact(fact, frame.SessionTime);
                }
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
