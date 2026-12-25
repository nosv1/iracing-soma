namespace Soma;

/// <summary>
/// The fuel window sets the service, silently (his, the Ricard debrief B1, 12-22: "when fuel window opens, every one of
/// those laps needs to have the fuel service ready to go, expect driver to come in, do not have to say box tho"): at each
/// line with the window open, what the box call would set that lap. Once he changes the fuel himself, it's his for the rest
/// of the stint (Claude's lean, 12-23, not objected to: or it fights him every lap). Him = iRacing's pit fuel moving more
/// than <see cref="MovedL"/> from what it showed <see cref="SettleS"/> after Soma's set: with autofill on it flickers by
/// 1 L on its own (Ricard 12-22: 67 / 68, 70 / 71 every few seconds); his own change there was 71 to 73.
/// </summary>
internal sealed class WindowServiceWatch
{
    /// <summary>His default, Claude's pick (12-23): above autofill's 1 L flicker. Set on the page.</summary>
    public const double DefaultMovedL = 1.5;

    /// <summary>iRacing shows a set within a frame or two; this long covers it (Claude's, 12-22 notes).</summary>
    public const double SettleS = 2;

    public double MovedL { get; set; } = DefaultMovedL;

    private double? _setAt, _shownL;

    /// <summary>He changed the fuel himself this stint: Soma leaves the service alone until his next stop.</summary>
    public bool His { get; private set; }

    /// <summary>The service to set this frame, or null.</summary>
    /// <param name="service">What the box call would set now, when the window is open at a line; else null.</param>
    public PitPlan? Update(Session session, PitPlan? service)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.InPitStall)
        {
            (_setAt, _shownL, His) = (null, null, false); // the stop ends the stint: the next window is Soma's again
            return null;
        }
        Watch(session);
        if (service is null || His)
        {
            return null;
        }
        (_setAt, _shownL) = (session.SessionTime, null);
        return service;
    }

    /// <summary>Something else is setting the service (a black flag, 12-24): a change of the fuel now isn't his.</summary>
    public void Forget() => (_setAt, _shownL) = (null, null);

    private void Watch(Session session)
    {
        if (_setAt is not { } at || session.SessionTime < at)
        {
            return;
        }
        if (_shownL is not { } shown)
        {
            _shownL = session.SessionTime - at >= SettleS ? session.PitFuelL : null;
            return;
        }
        His |= Math.Abs(session.PitFuelL - shown) > MovedL;
    }
}
