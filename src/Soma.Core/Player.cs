namespace Soma;

internal abstract record RaceDistanceMilestone;

internal sealed record LapsRemainingMilestone(int LapsRemaining) : RaceDistanceMilestone;

internal sealed record PercentRemainingMilestone(double PercentRemaining) : RaceDistanceMilestone;

internal sealed record PlayerConstants(IReadOnlyList<RaceDistanceMilestone> RaceMilestones);

/// <summary>Per-player constants and which race milestones are still to come this session.</summary>
internal sealed class Player
{
    private readonly List<RaceDistanceMilestone> _raceMilestones = [];

    public Player(PlayerConstants constants)
    {
        ArgumentNullException.ThrowIfNull(constants);
        Constants = constants;
        HandleSessionChange();
    }

    public PlayerConstants Constants { get; }
    public IReadOnlyList<RaceDistanceMilestone> RaceMilestones => _raceMilestones;
    public List<ReachedRaceDistanceMilestone> Events { get; } = [];

    /// <summary>Re-arms every milestone from the constants (the constants never change).</summary>
    public void HandleSessionChange()
    {
        _raceMilestones.Clear();
        _raceMilestones.AddRange(Constants.RaceMilestones);
    }

    public void HandleReachedRaceMilestone(double? timeRemaining, double? lapsRemaining)
    {
        if (_raceMilestones.Count == 0)
        {
            throw new InvalidOperationException("no milestone left to reach");
        }
        Events.Add(new ReachedRaceDistanceMilestone(_raceMilestones[0], timeRemaining, lapsRemaining));
        _raceMilestones.RemoveAt(0);
    }

    public void HandleFrame(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Events.Clear();
        if (session.Events.OfType<SessionChanged>().Any())
        {
            HandleSessionChange();
        }
        CheckForLapMilestones(session);
    }

    /// <summary>At the player's crossing, says the next milestone once it's reached.</summary>
    private void CheckForLapMilestones(Session session)
    {
        if (_raceMilestones.Count == 0 || !session.IsRace || session.PlayerCar is not { NewLapDetected: true })
        {
            return;
        }
        bool reached = _raceMilestones[0] switch
        {
            LapsRemainingMilestone lap => session.LapsRemaining is { } laps && laps <= lap.LapsRemaining,
            PercentRemainingMilestone pct =>
                session.PercentRemaining is { } percent && percent <= pct.PercentRemaining,
            _ => throw new InvalidOperationException($"unknown milestone {_raceMilestones[0]}"),
        };
        if (reached)
        {
            HandleReachedRaceMilestone(session.SessionTimeRemain, session.LapsRemaining);
        }
    }
}
