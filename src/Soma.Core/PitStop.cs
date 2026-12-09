namespace Soma;

/// <summary>Repairs in the pit stall (Chris, 12-09, from his meatball stop: 393 s required, 132 s
/// optional). On stopping: both times. Then a countdown of the required time; when it's done he may
/// leave, so that's said with the optional time left; if he stays, the optional time counts down.
/// iRacing counts the optional time only after the required.</summary>
internal sealed class PitStopWatch
{
    /// <summary>Marks counted down, in seconds left (Claude's, like gridding).</summary>
    public static readonly IReadOnlyList<int> MarksS = [300, 240, 180, 120, 60, 30, 15, 10, 5, 3, 2, 1];

    private bool _inStall;
    private double _required;
    private double _optional;

    public PitFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        double required = Math.Max(0, session.PitRepairLeftS), optional = Math.Max(0, session.PitOptRepairLeftS);
        PitFact? fact = null;
        if (session.InPitStall && !_inStall)
        {
            fact = required > 0 || optional > 0 ? new PitFact(PitMoment.Stopped, required, optional) : null;
        }
        else if (session.InPitStall)
        {
            fact = Countdown(required, optional);
        }
        _inStall = session.InPitStall;
        _required = required;
        _optional = optional;
        return fact;
    }

    private PitFact? Countdown(double required, double optional)
    {
        if (_required > 0 && required <= 0)
        {
            return new PitFact(PitMoment.RequiredDone, 0, optional);
        }
        if (_optional > 0 && optional <= 0 && required <= 0)
        {
            return new PitFact(PitMoment.OptionalDone, 0, 0);
        }
        bool optionalRunning = required <= 0;
        double before = optionalRunning ? _optional : _required, now = optionalRunning ? optional : required;
        int? passed = MarksS.Where(m => before > m && now <= m).Select(m => (int?)m).Min();
        return passed is { } mark ? new PitFact(PitMoment.Countdown, mark, 0, optionalRunning) : null;
    }
}

internal enum PitMoment
{
    Stopped,
    Countdown,
    RequiredDone,
    OptionalDone,
}
