namespace Soma;

/// <summary>The fuel window opening (his, 12-20, the Glen: "I need to know I'm now able to stop for fuel without increasing
/// the number of total stops"): once a stint, at the first line where boxing at the end of that lap still needs no more
/// stops than running the fuel out, at his highest burn. Wording his: "Fuel window open, box by lap 31".</summary>
internal sealed record FuelWindowFact(int BoxByLap) : EventFact
{
    public override string ToSpeech() => $"Fuel window open, box by lap {BoxByLap}";
}

/// <summary>The laps he can stop early over the rest of the race without adding a stop changed by more than his burn's
/// spread explains (his, 12-20: "if it ever changes i can be made aware of it"), the least of them ("read the minimum,
/// can't hope there's more laps to spare"): "Box up to 9 laps early now, was 12" (his pick of the wording: "spare" sounded
/// like too much fuel on board); the stops when even his lowest burn needs a new count; none left, the lap to box on.
/// <paramref name="Stops"/>: null when the count didn't change.</summary>
internal sealed record SpareFact(int Laps, int Was, int BoxByLap, int? Stops = null) : EventFact
{
    public override string ToSpeech()
    {
        if (Stops is { } stops)
        {
            return $"{(stops == 1 ? "One stop" : $"{stops} stops")} now, {Early(Laps)}";
        }
        return Laps <= 0 ? $"No room to box early, box on lap {BoxByLap}" : $"Box up to {LapsText(Laps)} early now, was {Was}";
    }

    /// <summary>"box up to 9 laps early", "box up to 1 lap early", "no room to box early".</summary>
    public static string Early(int laps) => laps <= 0 ? "no room to box early" : $"box up to {LapsText(laps)} early";

    /// <summary>A sentence of its own, the plan's: "You can box up to 11 laps early", "No room to box early".</summary>
    public static string Sentence(int laps) => laps <= 0 ? "No room to box early" : $"You can box up to {LapsText(laps)} early";

    private static string LapsText(int laps) => laps == 1 ? "1 lap" : $"{laps} laps";
}

/// <summary>The pot of laps (his, 12-20: "i can technically stop a couple laps early every stint if the last stint still
/// has enough fuel"): the fewest stops the fuel needs from here, each a full tank, cover this many laps more than are left.
/// Counted at his highest burn of his last five laps and, in a timed race, with the leader's extra lap when it's close (the
/// worst case: "can't hope"); his lowest burn gives the other end of the error bar. Said on the grid with the plan, leaving
/// the box with the stint, and at the line when the error bar no longer overlaps the one he last heard, or even his lowest burn
/// needs another stop count; the window once a stint when it opens (not when the stint starts open). Races only; nothing
/// when the fuel reaches the end.</summary>
internal sealed class FuelWindowWatch
{
    /// <summary>What he last heard: the stops and the error bar on the spare (the highest burn's to the lowest's).</summary>
    private (int Stops, int Low, int High)? _said;
    private bool _openSaid;
    private bool _fresh = true;
    private bool _wasInStall;

    /// <summary>At a line this frame with the window open (his, the Ricard debrief B1, 12-22: "every one of those laps needs
    /// to have the fuel service ready to go"); else false.</summary>
    public bool OpenAtLine { get; private set; }

    /// <summary>Leaving the box this frame, the pot to say with the stint (the player puts it on the fuel line); else null.</summary>
    public int? LeftWithSpare { get; private set; }

    /// <summary>The fewest stops from here and the laps they leave spare; null with fuel to the end.</summary>
    public static (int Stops, int Spare)? Pot(StintCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(counts.TankLaps);
        if (counts.FuelLaps >= counts.LapsLeft)
        {
            return null;
        }
        int stops = (counts.LapsLeft - counts.FuelLaps + counts.TankLaps - 1) / counts.TankLaps;
        return (stops, counts.FuelLaps + (stops * counts.TankLaps) - counts.LapsLeft);
    }

    /// <summary>The stops at the highest burn and the spare at both ends; the top end is the bottom when there's no lowest
    /// burn yet or it needs another stop count (<paramref name="straddles"/>). Null with fuel to the end.</summary>
    public static (int Stops, int Low, int High)? Range(StintCounts worst, StintCounts? best, out bool straddles)
    {
        ArgumentNullException.ThrowIfNull(worst);
        straddles = false;
        if (Pot(worst) is not { } low)
        {
            return null;
        }
        var high = best is null ? low : Pot(best) ?? (0, int.MaxValue);
        straddles = high.Stops != low.Stops;
        return (low.Stops, low.Spare, straddles ? low.Spare : high.Spare);
    }

    /// <summary>The pot just said elsewhere (the plan on the grid, no error bar yet): changes are counted from it.</summary>
    public void Said(int spare, int stops) => _said = (stops, spare, spare);

    /// <param name="worst">At his highest burn, the leader's extra lap counted when it's close.</param>
    /// <param name="best">At his lowest burn; null until he has five clean green laps (no error bar, no change said).</param>
    public EventFact? Update(Session session, StintCounts? worst, StintCounts? best)
    {
        ArgumentNullException.ThrowIfNull(session);
        LeftWithSpare = null;
        OpenAtLine = false;
        if (!session.IsRace || session.PlayerCar is not { } me || session.Flags.HasFlag(SessionFlags.Checkered)
            || session.LeaderFinished || session.Events.OfType<SessionChanged>().Any())
        {
            (_said, _openSaid, _fresh) = (null, false, true);
            return null;
        }
        bool leftStall = _wasInStall && !session.InPitStall;
        _wasInStall = session.InPitStall;
        if (leftStall)
        {
            _fresh = true;
            _said = worst is null ? null : Range(worst, best, out _);
            LeftWithSpare = _said?.Low;
            return null;
        }
        return me.NewLapDetected && !session.PlayerOnPitRoad && worst is not null
            ? AtLine(worst, best, Math.Max(0, me.EventLapsCompleted)) : null;
    }

    private EventFact? AtLine(StintCounts worst, StintCounts? best, int done)
    {
        if (Range(worst, best, out bool straddles) is not { } now)
        {
            _said = null;
            return null;
        }
        int boxBy = done + worst.FuelLaps;
        bool open = worst.FuelLaps >= 2 && now.Low >= worst.FuelLaps - 1;
        OpenAtLine = open;
        if (_fresh)
        {
            // The stint's first line: a window already open isn't news, and changes count from here if nothing was said.
            (_fresh, _openSaid) = (false, open);
            _said ??= now;
            return null;
        }
        if (!_openSaid && open)
        {
            _openSaid = true;
            return new FuelWindowFact(boxBy);
        }
        return best is null || straddles ? null : Changed(now, boxBy);
    }

    /// <summary>A change worth saying: even the lowest burn needs another stop count, or the error bar now doesn't overlap
    /// the one he last heard. A lap apart counts as overlapping: the laps are whole, rounded down, so rounding alone moves
    /// one by a lap (the Glen, last stint: 15, 14, 15).</summary>
    private SpareFact? Changed((int Stops, int Low, int High) now, int boxBy)
    {
        if (_said is not { } said)
        {
            _said = now;
            return null;
        }
        bool stopsChanged = now.Stops != said.Stops;
        if (!stopsChanged && now.Low <= said.High + 1 && now.High >= said.Low - 1)
        {
            return null;
        }
        _said = now;
        return new SpareFact(now.Low, said.Low, boxBy, stopsChanged ? now.Stops : null);
    }
}
