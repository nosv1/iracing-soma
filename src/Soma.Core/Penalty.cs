namespace Soma;

/// <summary>What is said about his black flag, in the order it can come.</summary>
internal enum PenaltyMoment
{
    Out,

    /// <summary>At the line, still to be served.</summary>
    LapsLeft,

    /// <summary>Onto pit road with it.</summary>
    In,

    /// <summary>In his box, service done, still being held.</summary>
    Held,
    Go,
    Cleared,

    /// <summary>Back on track and it wasn't served.</summary>
    StillOn,
}

/// <summary>Where a black flag came from, as far as the data shows.</summary>
internal enum PenaltyCause
{
    Unknown,

    /// <summary>As he left the pits: an unsafe exit or the pit limit.</summary>
    Pits,

    /// <summary>The race's incident line: always a drive-through (sporting code 3.5.5).</summary>
    IncidentLimit,
}

/// <summary>His black flag (his, 12-24: "any information regarding the black flag that Soma can get, it should speak"). iRacing's
/// data has no type and no time for it, so the words cover both. Claude's wording. <paramref name="Ticked"/>: pit service is
/// still ticked, which adds time to a stop (sporting code 7.6.6).</summary>
internal sealed record PenaltyFact(PenaltyMoment Moment, PenaltyCause Cause = PenaltyCause.Unknown, int LapsLeft = 0, bool Ticked = false) : EventFact
{
    public override string ToSpeech() => Moment switch
    {
        PenaltyMoment.Out => $"Black flag{From()}. {Laps(LapsLeft)} to serve it",
        PenaltyMoment.LapsLeft => LapsLeft switch
        {
            <= 0 => "Black flag not served, box now",
            1 => "Black flag, last lap to serve it",
            _ => $"Black flag, {Laps(LapsLeft)} left to serve it",
        },
        PenaltyMoment.In => "Serving the black flag. "
            + (Cause == PenaltyCause.IncidentLimit ? "Drive through, don't stop" : "Drive through, or stop in the box if it's a stop and go")
            + (Ticked ? ". Clear your pit service" : ""),
        PenaltyMoment.Held => "Hold",
        PenaltyMoment.Go => "Go",
        PenaltyMoment.Cleared => "Black flag cleared",
        PenaltyMoment.StillOn => "Black flag still on",
        _ => throw new InvalidOperationException($"unknown moment {Moment}"),
    };

    /// <summary>The lines with nothing to work out, to render ahead.</summary>
    public static IEnumerable<string> Fixed() =>
    [
        .. Enum.GetValues<PenaltyCause>().Select(c => new PenaltyFact(PenaltyMoment.Out, c, PenaltyWatch.LapsToServe).ToSpeech()),
        .. Enumerable.Range(0, PenaltyWatch.LapsToServe).Select(n => new PenaltyFact(PenaltyMoment.LapsLeft, LapsLeft: n).ToSpeech()),
        .. new[] { PenaltyCause.Unknown, PenaltyCause.IncidentLimit }.Select(c => new PenaltyFact(PenaltyMoment.In, c).ToSpeech()),
        .. new[] { PenaltyMoment.Held, PenaltyMoment.Go, PenaltyMoment.Cleared, PenaltyMoment.StillOn }.Select(m => new PenaltyFact(m).ToSpeech()),
    ];

    private string From() => Cause switch
    {
        PenaltyCause.Pits => ", from the pits",
        PenaltyCause.IncidentLimit => ", drive-through",
        _ => "",
    };

    private static string Laps(int n) => n == 1 ? "1 lap" : $"{n} laps";
}

/// <summary>
/// His black flag in a race, from out to served. Held in the box is iRacing's pit stop still running with no service in
/// progress (one stop on record, 12-11: 85 s of it after the tyres were on); its end is "Go". How long is left isn't in the data.
/// </summary>
internal sealed class PenaltyWatch
{
    /// <summary>"Within the next three laps" (sporting code 7.6.6.2, June 2025).</summary>
    public const int LapsToServe = 3;

    /// <summary>Out this soon after pit road, it's from the pits (Road America, 12-24: an unsafe exit, 14 s after).</summary>
    public const double DefaultFromPitsS = 20;

    /// <summary>Held this long with no service in progress: at 12-11 the service began 1 s after the stop did.</summary>
    private const double HeldAfterS = 2;

    /// <summary>Back on track with it this long: iRacing takes a served one off within about a second.</summary>
    private const double StillOnAfterS = 3;

    /// <summary>iRacing's PlayerCarPitSvStatus while it works on the car.</summary>
    private const int ServiceInProgress = 1;

    public double FromPitsS { get; set; } = DefaultFromPitsS;

    /// <summary>He has a black flag to serve.</summary>
    public bool On { get; private set; }

    private bool _seen, _onPitRoad, _serving, _heldSaid, _active;
    private double? _leftPitsAt, _heldFrom;
    private int? _lapsLeft;
    private int _incidents = -1;
    private PenaltyCause _cause;

    /// <param name="session">The session this frame.</param>
    /// <param name="cameIn">He has come onto pit road from the track (<see cref="PitServiceWatch"/>).</param>
    public PenaltyFact? Update(Session session, bool cameIn)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.Events.OfType<SessionChanged>().Any())
        {
            Reset();
            return null;
        }
        bool black = session.Flags.HasFlag(SessionFlags.Black), was = On;
        bool leftPits = _onPitRoad && !session.PlayerOnPitRoad;
        On = black;
        _leftPitsAt = leftPits ? session.SessionTime : _leftPitsAt;
        _onPitRoad = session.PlayerOnPitRoad;
        PenaltyFact? fact = (was, black) switch
        {
            (false, true) => CameOut(session),
            (true, false) => Off(session),
            (true, true) => Serve(session, cameIn),
            _ => null,
        };
        _incidents = session.PlayerIncidents;
        _active = session.PitStopActive;
        _seen = true;
        return fact;
    }

    private void Reset() =>
        (On, _seen, _onPitRoad, _serving, _heldSaid, _active, _leftPitsAt, _heldFrom, _lapsLeft, _incidents, _cause) =
            (false, false, false, false, false, false, null, null, null, -1, PenaltyCause.Unknown);

    private PenaltyFact? CameOut(Session session)
    {
        (_serving, _heldSaid, _heldFrom) = (false, false, null);
        if (!_seen)
        {
            (_lapsLeft, _cause) = (null, PenaltyCause.Unknown); // it was out before Soma was: how long ago isn't known
            return null;
        }
        bool pits = session.PlayerOnPitRoad || (_leftPitsAt is { } at && session.SessionTime - at <= FromPitsS);
        _cause = CrossedLine(session) ? PenaltyCause.IncidentLimit : pits ? PenaltyCause.Pits : PenaltyCause.Unknown;
        _lapsLeft = LapsToServe;
        return new PenaltyFact(PenaltyMoment.Out, _cause, LapsToServe);
    }

    /// <summary>His count reached a penalty line on this frame.</summary>
    private bool CrossedLine(Session session) =>
        _incidents >= 0 && session.PlayerIncidents > _incidents
            && session.IncidentLimits.NextLine(_incidents) is { IsDq: false } line && session.PlayerIncidents >= line.At;

    private PenaltyFact? Off(Session session)
    {
        (_serving, _lapsLeft) = (false, null);
        return session.PlayerInCar ? new PenaltyFact(PenaltyMoment.Cleared) : null;
    }

    private PenaltyFact? Serve(Session session, bool cameIn)
    {
        bool line = session.PlayerCar is { NewLapDetected: true, EventLapsCompleted: >= 1 } && !session.CautionOut
            && session.State == SessionState.Racing;
        _lapsLeft = line ? _lapsLeft - 1 : _lapsLeft;
        if (cameIn)
        {
            _serving = true;
            return new PenaltyFact(PenaltyMoment.In, _cause, Ticked: session.PitService != PitService.None);
        }
        if (session.InPitStall)
        {
            return InBox(session);
        }
        if (_serving && !session.PlayerOnPitRoad && _leftPitsAt is { } at && session.SessionTime - at >= StillOnAfterS)
        {
            _serving = false;
            return new PenaltyFact(PenaltyMoment.StillOn);
        }
        return line && !session.PlayerOnPitRoad && _lapsLeft is >= 0 and { } left ? new PenaltyFact(PenaltyMoment.LapsLeft, _cause, left) : null;
    }

    private PenaltyFact? InBox(Session session)
    {
        if (_active && !session.PitStopActive)
        {
            (_heldFrom, _heldSaid) = (null, false);
            return new PenaltyFact(PenaltyMoment.Go);
        }
        bool held = session.PitStopActive && session.PitServiceStatus != ServiceInProgress && session.PitRepairLeftS <= 0;
        _heldFrom = held ? _heldFrom ?? session.SessionTime : null;
        if (_heldSaid || _heldFrom is not { } from || session.SessionTime - from < HeldAfterS)
        {
            return null;
        }
        _heldSaid = true;
        return new PenaltyFact(PenaltyMoment.Held);
    }
}

/// <summary>The pit service boxes to tick in iRacing, all others off; none: all off.</summary>
internal sealed record PitTicks(PitService Service, double FuelL)
{
    public static readonly PitTicks Clear = new(PitService.None, 0);
}

/// <summary>
/// His pit service under a black flag (his, 12-24: "untake all the service elements and then retake them when the black flag is
/// cleared"): service during a stop-and-go or a hold adds time to it. Off as the flag comes out, and again if he leaves the pits
/// with it still on (iRacing ticks its own as he goes); back as they were once it's cleared and he's out of the pits. Asked again
/// up to <see cref="MaxTries"/> times until iRacing shows it. What he ticks himself in between is left alone.
/// </summary>
internal sealed class PenaltyServiceWatch
{
    /// <summary>Rule 2: asks per change.</summary>
    private const int MaxTries = 3;

    /// <summary>On track this long first (iRacing's own ticks come as he leaves), and between asks, for iRacing to show it.</summary>
    private const double SettleS = 2;

    private PitTicks? _kept;
    private bool _toClear, _was, _onPitRoad;
    private double _nextAt;
    private int _tries;

    /// <summary>The service is the black flag's for now: nothing else sets it.</summary>
    public bool Holding => _was || _kept is not null;

    /// <summary>A service Soma would have set meanwhile: ticked in place of the old one when the flag is cleared.</summary>
    public void Keep(PitPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        PitService extras = (_kept?.Service ?? PitService.None) & (PitService.Tearoff | PitService.FastRepair);
        _kept = new PitTicks(extras | (plan.Tyres ? PitService.Tyres : PitService.None) | (plan.Litres > 0 ? PitService.Fuel : PitService.None), plan.Litres);
    }

    /// <summary>What to tick this frame, or null.</summary>
    public PitTicks? Update(Session session, bool black)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.Events.OfType<SessionChanged>().Any())
        {
            (_kept, _toClear, _was, _onPitRoad, _tries) = (null, false, false, false, 0);
            return null;
        }
        bool leftPits = _onPitRoad && !session.PlayerOnPitRoad;
        if (black != _was || leftPits)
        {
            (_toClear, _tries, _nextAt) = (black, 0, session.SessionTime + (leftPits || !black ? SettleS : 0));
        }
        (_was, _onPitRoad) = (black, session.PlayerOnPitRoad);
        if (session.PlayerOnPitRoad || !session.PlayerInCar || session.SessionTime < _nextAt)
        {
            return null;
        }
        return black ? TickOff(session) : TickBack(session);
    }

    private PitTicks? TickOff(Session session)
    {
        if (!_toClear || session.PitService == PitService.None || _tries >= MaxTries)
        {
            _toClear = false;
            return null;
        }
        _kept ??= new PitTicks(session.PitService, session.PitFuelL);
        return Ask(session, PitTicks.Clear);
    }

    private PitTicks? TickBack(Session session)
    {
        if (_kept is not { } kept)
        {
            return null;
        }
        if (_tries >= MaxTries || (_tries > 0 && session.PitService == kept.Service))
        {
            _kept = null;
            return null;
        }
        return Ask(session, kept);
    }

    private PitTicks Ask(Session session, PitTicks ticks)
    {
        (_tries, _nextAt) = (_tries + 1, session.SessionTime + SettleS);
        return ticks;
    }
}
