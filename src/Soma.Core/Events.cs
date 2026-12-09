namespace Soma;

/// <summary>Something a car noticed this frame. Cleared at the start of every frame.</summary>
internal enum CarEvent
{
    NewLap,
}

/// <summary>Something the session noticed this frame.</summary>
internal abstract record SessionEvent;

internal sealed record SessionChanged(int OldSessionUid, int NewSessionUid) : SessionEvent;

/// <summary>The pace car left pit road (rolling) or entered it.</summary>
internal sealed record PaceCarMoved(bool Rolling) : SessionEvent;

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
