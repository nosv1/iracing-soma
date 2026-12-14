namespace Soma;

/// <summary>Something a car noticed this frame. Cleared at the start of every frame.</summary>
internal enum CarEvent
{
    NewLap,
    /// <summary>The -1 -> 0 crossing at the end of an out lap: no lap finished, the first timed lap starts.</summary>
    FirstLapStarted,
    /// <summary>Came off pit road onto the track this frame (where: its lap distance).</summary>
    LeftPitRoad,
    /// <summary>Drove onto pit road from the track this frame (where: its lap distance; not a tow or reset).</summary>
    EnteredPitRoad,
}

/// <summary>Something the session noticed this frame.</summary>
internal abstract record SessionEvent;

internal sealed record SessionChanged(int OldSessionUid, int NewSessionUid) : SessionEvent;

/// <summary>The pace car left pit road (rolling) or entered it.</summary>
internal sealed record PaceCarMoved(bool Rolling) : SessionEvent;

/// <summary>A race session started gridding with the player out of the car.</summary>
internal sealed record GriddingOpened : SessionEvent;

/// <summary>A race session left gridding (GetInCar to warmup, parade or racing).</summary>
internal sealed record GriddingClosed : SessionEvent;

/// <summary>The session clock passed a minute mark: gridding closing, or practice / qualifying
/// running out.</summary>
internal sealed record TimeLeftPassed(int Seconds, SessionType Type, bool Gridding) : SessionEvent;

internal sealed record FlagsChanged(SessionFlags OldFlags, SessionFlags CurFlags) : SessionEvent
{
    /// <summary>Flags on now that weren't before, in speaking order.</summary>
    public IEnumerable<SessionFlags> NewFlags
    {
        get
        {
            SessionFlags turnedOn = CurFlags & ~OldFlags;
            return SessionFlagsExtensions.Known.Where(flag => (turnedOn & flag) != 0);
        }
    }
}

internal sealed record ReachedRaceDistanceMilestone(
    RaceDistanceMilestone Milestone, double? TimeRemaining, double? LapsRemaining);
