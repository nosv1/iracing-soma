namespace Soma;

/// <summary>Whether iRacing kept his last lap. An incident in it is known at the line; a touch of the wall isn't (12-25, Langley: no
/// incident, and his last lap time read -1 1.5 s after the line). It posts the lap 1.7 s after the line, 2.0 at most (14 laps).
/// A lap thrown out is stamped not clean, for whatever reads it: the qualifying calls and the countdown to leave the pits.</summary>
internal sealed class LapVerdictWatch
{
    private (int Session, int Lap, double At, double Was)? _open;

    /// <summary>His last lap is over and iRacing hasn't posted it yet; false in recordings without the value.</summary>
    public bool Waiting => _open is not null;

    public void Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PlayerLastLapS is not { } posted || session.PlayerCar is not { } me || session.Events.OfType<SessionChanged>().Any())
        {
            _open = null;
            return;
        }
        if (me.NewLapDetected)
        {
            _open = (session.SessionNum, me.EventLapsCompleted, session.SessionTime, posted);
            return;
        }
        if (_open is not { } open)
        {
            return;
        }
        // Two laps thrown out in a row leave -1 as it was: after the wait it's the second one's.
        bool settled = !posted.Equals(open.Was) || session.SessionTime - open.At >= CarTrack.OfficialWaitS;
        if (!settled)
        {
            return;
        }
        if (posted < 0)
        {
            ThrowOut(me, open.Session, open.Lap);
        }
        _open = null;
    }

    private static void ThrowOut(Car me, int session, int number)
    {
        if (me.Laps.TryGetValue(session, out Dictionary<int, Lap>? laps) && laps.TryGetValue(number, out Lap? lap))
        {
            laps[number] = lap with { Clean = false };
        }
    }
}
