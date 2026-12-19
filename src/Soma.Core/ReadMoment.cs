namespace Soma;

/// <summary>
/// When races.db reads the recording being written (12-19, his: "we can't update live... it causes lag. If I'm in the
/// car, wait till I'm in the box. If I'm out of the car, then do it once I'm out of the car... based on triggers"). A
/// moment is settling after driving: stopped in his pit box, or out of the car. Never at a race stop before the flag
/// (he's about to leave the box); after it, getting out of the car reads the race. Pure: frame facts in, yes or no out.
/// </summary>
internal sealed class ReadMoment
{
    /// <summary>Driving shorter than this isn't a run (a nudge out of the stall and back).</summary>
    public const double MinDrivenS = 10;

    /// <summary>Session time he started driving; null while settled.</summary>
    private double? _drivingSinceS;

    /// <summary>True on the frame he settles after a run, when a read is welcome.</summary>
    public bool Update(double timeS, bool onTrack, bool inStall, SessionType type, SessionState state)
    {
        if (!double.IsFinite(timeS))
        {
            return false;
        }
        bool settled = !onTrack || inStall;
        if (!settled)
        {
            _drivingSinceS ??= timeS;
            return false;
        }
        bool drove = _drivingSinceS is { } since && timeS - since >= MinDrivenS; // a new session's clock restarts: no read
        _drivingSinceS = null;
        bool raceStop = onTrack && type == SessionType.Race && state < SessionState.Checkered;
        return drove && !raceStop;
    }
}
