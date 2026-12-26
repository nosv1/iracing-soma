namespace Soma.Tests;

/// <summary>Cold tyres (D1, his, 12-21): "Cold tyres" right before the pit exit line after new tyres or the garage, then
/// "Remember, cold tyres" held for the next spot. A 3600 m track and a 72 kph limit (20 m/s): 3 s is 60 m, 1/60 of a lap.
/// Pit exit at 0.2.</summary>
public class ColdTyresTests
{
    private static Session At(double lapDist, bool onPitRoad = true, bool inStall = false, PitService service = PitService.None,
        bool inCar = true, double? exitPct = 0.2, SessionState state = SessionState.Racing, bool oval = false,
        SessionEvent? happened = null, int sets = 1, bool paceCar = true)
    {
        Session session = SessionFlagTests.SessionWith(SessionFlags.None);
        session.State = state;
        if (happened is not null)
        {
            session.Events.Add(happened);
        }
        session.TrackLengthM = 3600;
        DriverEntry[] drivers = paceCar ? [new DriverEntry(1, "Pace Car", IsPaceCar: true)] : [];
        session.Info = new SessionInfo(new WeekendInfo(0, 0, TrackLengthM: 3600, PitSpeedLimitKph: 72, IsOval: oval), [], drivers,
            0, PitStallPct: 0.1);
        session.PriorPitExitPct = exitPct;
        session.PlayerOnPitRoad = onPitRoad;
        session.InPitStall = inStall;
        session.PitService = service;
        session.PlayerInCar = inCar;
        session.TireSetsUsed = sets;
        session.PaceCarOnPitRoad = paceCar ? false : null;
        session.Cars[0] = new Car(0, 9, 0, 0, TrackSurface.OnTrack, lapDist, 5);
        return session;
    }

    private static List<string> Said(params Session[] frames)
    {
        var watch = new ColdTyresWatch();
        return [.. frames.Select(watch.Update).OfType<ColdTyresFact>().Select(f => (f.AtNextSpot ? "spot: " : "") + f.ToSpeech())];
    }

    /// <summary>A 4-tyre stop: the ticks clear in the box; out of it, said 3 s before the exit line; the reminder as he leaves
    /// pit road, for the next spot.</summary>
    [Fact]
    public void NewTyresSaidBeforeTheExitThenAtTheNextSpot() =>
        Assert.Equal(["Cold tyres", "spot: Remember, cold tyres"], Said(
            At(0.08), At(0.1, inStall: true, service: PitService.Tyres), At(0.1, inStall: true),
            At(0.15), At(0.18), At(0.185), At(0.19), At(0.21, onPitRoad: false), At(0.3, onPitRoad: false)));

    /// <summary>His call: only new tyres or the garage. A fuel-only stop says nothing.</summary>
    [Fact]
    public void FuelOnlySaysNothing() =>
        Assert.Empty(Said(At(0.08), At(0.1, inStall: true, service: PitService.Fuel), At(0.1, inStall: true), At(0.19),
            At(0.21, onPitRoad: false)));

    /// <summary>Getting in the car in the pits counts as new tyres; with the exit not learned yet, said as he leaves pit
    /// road and the reminder the frame after.</summary>
    [Fact]
    public void FromTheGarageWithNoExitKnown() =>
        Assert.Equal(["Cold tyres", "spot: Remember, cold tyres"], Said(
            At(0.1, inStall: true, inCar: false, exitPct: null), At(0.1, inStall: true, exitPct: null), At(0.19, exitPct: null),
            At(0.21, onPitRoad: false, exitPct: null), At(0.22, onPitRoad: false, exitPct: null)));

    /// <summary>Talladega 12-25, Nashville 12-19: he gets in within 3 s of the exit, and iRacing counts the set he's on half a second later. Said
    /// twice until 12-25; new tyres in his box after that are another set.</summary>
    [Fact]
    public void TheSetHeGotInOnIsNotAnother()
    {
        Session[] getsIn = [At(0.19, inCar: false, sets: 0), At(0.19, sets: 0), At(0.19, sets: 1)];
        Assert.Equal(["Cold tyres"], Said(getsIn));
        Assert.Equal(["Cold tyres", "Cold tyres"], Said([.. getsIn, At(0.1, inStall: true), At(0.1, inStall: true, sets: 2), At(0.19, sets: 2)]));
    }

    /// <summary>Getting in on the grid: no pit exit to come, nothing said, then or at the next pit exit.</summary>
    [Fact]
    public void GettingInOnTheGridSaysNothing() =>
        Assert.Empty(Said(At(0.9, onPitRoad: false, inCar: false), At(0.9, onPitRoad: false), At(0.95, onPitRoad: false),
            At(0.08), At(0.1, inStall: true), At(0.19), At(0.21, onPitRoad: false)));

    /// <summary>Out of the pits to the grid on a road course (his, 12-21): "Cold tyres" at the exit, the reminder right after
    /// "Pace car in the pits", not at a spot.</summary>
    [Fact]
    public void ToTheGridTheReminderGoesWithThePaceCarIn()
    {
        const SessionState grid = SessionState.GetInCar;
        Assert.Equal(["Cold tyres", "Remember, cold tyres"], Said(
            At(0.1, inStall: true, inCar: false, state: grid), At(0.1, inStall: true, state: grid), At(0.19, state: grid),
            At(0.21, onPitRoad: false, state: grid), At(0.5, onPitRoad: false, state: grid),
            At(0.6, onPitRoad: false, state: SessionState.ParadeLaps, happened: new GriddingClosed()),
            At(0.9, onPitRoad: false, state: SessionState.ParadeLaps, happened: new PaceCarMoved(Rolling: false)),
            At(0.95, onPitRoad: false)));
    }

    /// <summary>The Glen (12-20): a race spawns him straight on the grid, on track, the set count going 0 to 1 as he appears.
    /// His call (12-21): no "Cold tyres" on clicking to the grid, only the reminder with the start.</summary>
    [Fact]
    public void SpawnedOnTheGridOnlyTheReminder()
    {
        const SessionState grid = SessionState.GetInCar;
        Assert.Equal(["Remember, cold tyres"], Said(
            At(0.9, onPitRoad: false, inCar: false, state: grid, sets: 0), At(0.9, onPitRoad: false, state: grid),
            At(0.9, onPitRoad: false, state: grid),
            At(0.5, onPitRoad: false, state: SessionState.ParadeLaps, happened: new PaceCarMoved(Rolling: false))));
    }

    /// <summary>12-09: in the car but not yet placed (surface -1) for a frame, then on pit road. Nothing until he's placed,
    /// so said once.</summary>
    [Fact]
    public void NotPlacedYetWaits()
    {
        Session unplaced = At(0.1, onPitRoad: false, sets: 0);
        unplaced.PlayerCar!.TrackSurface = TrackSurface.NotInWorld;
        Assert.Equal(["Cold tyres", "spot: Remember, cold tyres"], Said(
            At(0.1, onPitRoad: false, inCar: false, sets: 0), unplaced, At(0.1, inStall: true, sets: 0), At(0.1, inStall: true),
            At(0.19), At(0.21, onPitRoad: false), At(0.3, onPitRoad: false)));
    }

    /// <summary>On an oval the reminder goes with "Gridding has ended".</summary>
    [Fact]
    public void ToTheGridOnAnOvalTheReminderGoesWithGriddingEnded() =>
        Assert.Equal(["Cold tyres", "Remember, cold tyres"], Said(
            At(0.1, inStall: true, inCar: false, state: SessionState.GetInCar, oval: true),
            At(0.1, inStall: true, state: SessionState.GetInCar, oval: true),
            At(0.21, onPitRoad: false, state: SessionState.GetInCar, oval: true),
            At(0.5, onPitRoad: false, state: SessionState.GetInCar, oval: true),
            At(0.6, onPitRoad: false, state: SessionState.ParadeLaps, oval: true, happened: new GriddingClosed()),
            At(0.9, onPitRoad: false, oval: true)));

    /// <summary>A standing start (10-14, 12-09): the pace car listed but kept on pit road. The reminder when gridding ends.</summary>
    [Fact]
    public void StandingStartTheReminderGoesWithGriddingEnded()
    {
        Session ended = At(0.6, onPitRoad: false, state: SessionState.Warmup, happened: new GriddingClosed());
        ended.PaceCarOnPitRoad = true;
        Assert.Equal(["Cold tyres", "Remember, cold tyres"], Said(
            At(0.1, inStall: true, inCar: false, state: SessionState.GetInCar), At(0.1, inStall: true, state: SessionState.GetInCar),
            At(0.21, onPitRoad: false, state: SessionState.GetInCar), ended));
    }

    /// <summary>No pace car on a road course (his, 12-21): the reminder when gridding ends, not at the green.</summary>
    [Fact]
    public void NoPaceCarTheReminderGoesWithGriddingEnded() =>
        Assert.Equal(["Cold tyres", "Remember, cold tyres"], Said(
            At(0.1, inStall: true, inCar: false, state: SessionState.GetInCar, paceCar: false),
            At(0.1, inStall: true, state: SessionState.GetInCar, paceCar: false),
            At(0.21, onPitRoad: false, state: SessionState.GetInCar, paceCar: false),
            At(0.5, onPitRoad: false, state: SessionState.GetInCar, paceCar: false),
            At(0.6, onPitRoad: false, state: SessionState.Warmup, paceCar: false, happened: new GriddingClosed()),
            At(0.9, onPitRoad: false, paceCar: false)));

    /// <summary>Out of the pits after its cue has gone (gridding over, no pace car): the reminder at the green.</summary>
    [Fact]
    public void CueGoneTheReminderGoesAtTheGreen() =>
        Assert.Equal(["Cold tyres", "Remember, cold tyres"], Said(
            At(0.1, inStall: true, inCar: false, state: SessionState.Warmup, paceCar: false),
            At(0.1, inStall: true, state: SessionState.Warmup, paceCar: false),
            At(0.21, onPitRoad: false, state: SessionState.Warmup, paceCar: false),
            At(0.5, onPitRoad: false, state: SessionState.Warmup, paceCar: false),
            At(0.6, onPitRoad: false, paceCar: false)));

    /// <summary>12-09: the set count changed just after he left pit road and "Cold tyres" was said twice. A set goes on
    /// only on pit road; a change out on track says nothing.</summary>
    [Fact]
    public void ASetCountChangeOnTrackSaysNothing() =>
        Assert.Equal(["Cold tyres", "spot: Remember, cold tyres"], Said(
            At(0.1, inStall: true, inCar: false), At(0.1, inStall: true), At(0.19), At(0.21, onPitRoad: false, sets: 2),
            At(0.3, onPitRoad: false, sets: 2), At(0.4, onPitRoad: false, sets: 3)));

    /// <summary>The reminder takes no lap call's slot: held, it goes out as he passes the next spot, whichever.</summary>
    [Fact]
    public void TheReminderWaitsForTheNextSpot()
    {
        var scheduler = new CallScheduler();
        var spots = new TrackSpots(0.0, 0.5);
        IReadOnlyCollection<Moment> On(FactKind _) => [Moment.OnChange];
        Assert.Empty(scheduler.Due([], 0.2, On, spots));
        Assert.Empty(scheduler.Due([new ColdTyresFact(Reminder: true)], 0.21, On, spots));
        Assert.Empty(scheduler.Due([], 0.45, On, spots));
        Assert.Equal(["Remember, cold tyres"], scheduler.Due([], 0.51, On, spots).Select(f => f.ToSpeech()));
        Assert.Equal(["Cold tyres"], scheduler.Due([new ColdTyresFact(Reminder: false)], 0.52, On, spots).Select(f => f.ToSpeech()));
    }

    /// <summary>Its kind turned off: the reminder is dropped, not held.</summary>
    [Fact]
    public void OffMeansNoReminder()
    {
        var scheduler = new CallScheduler();
        IReadOnlyCollection<Moment> Off(FactKind _) => [];
        Assert.Empty(scheduler.Due([new ColdTyresFact(Reminder: true)], 0.2, Off, new TrackSpots()));
        Assert.Empty(scheduler.Due([], 0.6, Off, new TrackSpots()));
    }
}
