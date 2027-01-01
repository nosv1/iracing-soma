using System.Globalization;

namespace Soma;

/// <summary>What a request is about (his, 12-28: "I say car ahead ... Soma has the information for their typical lap, their
/// last lap time, their last pit stop").</summary>
internal enum AskSubject
{
    CarAhead,
    CarBehind,
    /// <summary>A car by name, number or model (his, 12-28: with the black box off, "the number or even just the car model").</summary>
    NamedCar,
    /// <summary>The car in a place he says (01-01, his: "P1 update or P3 update"): a phrase with # where the number goes.</summary>
    Place,
    You,
    Race,
    /// <summary>His iRating in this race (01-01, his: "I need iRating facts").</summary>
    IRating,
    /// <summary>His incidents and what this race allows (01-01, his: "incident allowance facts").</summary>
    Incidents,
    /// <summary>Things Soma does in a session he runs (01-01, his: "set that up as an admin command inside of the Ask tab").</summary>
    Admin,
}

/// <summary>Which pieces a subject offers: every car subject offers the same ones.</summary>
internal enum PieceGroup
{
    Car,
    You,
    Race,
    IRating,
    Incidents,
    Admin,
}

/// <summary>One thing Soma can tell him, as its own entry (his, 12-28: "generate it from the code ... new calls without having
/// to wire anything up. It's just looking up"). The Ask tab, the matching and the answers read <see cref="AskPieces.All"/>.</summary>
internal enum Piece
{
    CarName,
    CarGap,
    CarLastLap,
    CarTypicalLap,
    CarPace,
    CarBestLap,
    CarModel,
    CarNumber,
    CarLastStop,
    CarLapsSinceStop,
    CarIRating,
    YourPlace,
    YourFuel,
    YourLapsLeft,
    YourStint,
    YourLastLap,
    YourBestLap,
    RaceAround,
    RaceClock,
    RaceLeader,
    RaceInPits,
    RaceFastestLap,
    IRatingPlace,
    IRatingPlaceUp,
    IRatingLine,
    IRatingField,
    IncidentsCount,
    IncidentsAllowance,
    IncidentsPenalty,
    AdminCaution,
}

/// <summary>The race as it stands, for a piece: <paramref name="Car"/> is the request's car (null for him and the race, or
/// when there's none); <paramref name="Clock"/> the clock as the page shows it.</summary>
internal sealed record AskNow(Session Session, Player Player, Car? Car, string Clock, double AroundRangeS);

/// <summary>An entry: the group it's offered in, its label on the Ask tab, how it's said now (null: nothing to say yet), and
/// an example of it (01-01, his: "I can't see examples unless I'm in a race ... What the hell does leader mean?"), made by
/// the same words from made-up numbers, so the two can't drift apart.</summary>
internal sealed record AskPieceEntry(Piece Piece, PieceGroup Group, string Label, Func<AskNow, string?> Say, string Example);

/// <summary>Every piece, one entry each. A new one is a line here (CODING.md rule 8: listed, not found by reflection).</summary>
internal static class AskPieces
{
    public static IReadOnlyList<AskPieceEntry> All { get; } =
    [
        new(Piece.CarName, PieceGroup.Car, "Name and place", n => CarSaid.Name(n), CarSaid.NameText("Dyer", 13)),
        new(Piece.CarGap, PieceGroup.Car, "Gap", n => CarSaid.Gap(n), CarSaid.GapText(1.2, behind: false)),
        new(Piece.CarLastLap, PieceGroup.Car, "Last lap", n => n.Car is { } c ? Said("last lap", CarSaid.LastLapS(c, n.Session.SessionNum)) : null, Said("last lap", 108.4)!),
        new(Piece.CarTypicalLap, PieceGroup.Car, "Typical lap", n => n.Car is { } c ? Said("typical", n.Player.Pace.Window.TypicalS(c, n.Session.SessionNum)) : null, Said("typical", 108.9)!),
        new(Piece.CarPace, PieceGroup.Car, "Pace against yours", n => CarSaid.Pace(n), CarSaid.PaceText(0.3)),
        new(Piece.CarBestLap, PieceGroup.Car, "Best lap", n => n.Car is { } c ? Said("best", c.BestLap(n.Session.SessionNum)?.LapTimeS) : null, Said("best", 107.9)!),
        new(Piece.CarModel, PieceGroup.Car, "Car model", n => CarSaid.Entry(n)?.CarName is { Length: > 0 } model ? model : null, "Mercedes-AMG GT3 2020"),
        new(Piece.CarNumber, PieceGroup.Car, "Car number", n => CarSaid.Entry(n)?.CarNumber is { Length: > 0 } number ? CarSaid.NumberText(number) : null, CarSaid.NumberText("14")),
        new(Piece.CarLastStop, PieceGroup.Car, "Last stop", n => CarSaid.LastStop(n), CarSaid.Stop(new CarLastStop(20, 18, StopKind.FourTyres), new CarLastStop(22, 20, StopKind.FuelOnly), 25)),
        new(Piece.CarLapsSinceStop, PieceGroup.Car, "Laps since its stop", n => n.Car is { } c && n.Player.CarPits.LastStopOf(c.Idx) is { } stop ? CarSaid.LapsSince(stop, c.EventLapsCompleted) : null, CarSaid.LapsSince(new CarLastStop(20, 18, StopKind.FourTyres), 25)!),
        new(Piece.CarIRating, PieceGroup.Car, "iRating", n => CarSaid.Entry(n)?.IRating is > 0 and { } ir ? CarSaid.IRatingText(ir) : null, CarSaid.IRatingText(2150)),
        new(Piece.YourPlace, PieceGroup.You, "Place", n => n.Session.PlayerCar is { Position: > 0 } me ? EventFact.YoureAt(me.Position) : null, EventFact.YoureAt(8)),
        new(Piece.YourFuel, PieceGroup.You, "Fuel", n => n.Player.Fuel.Now(n.Session)?.ToSpeech(), new FuelFact(12.4, 10, FullTankMakesIt: true, Caution: false).ToSpeech()),
        new(Piece.YourLapsLeft, PieceGroup.You, "Laps left", n => n.Session.HisLapsLeft is { } left ? LapsLeftText(left) : null, LapsLeftText(12)),
        new(Piece.YourStint, PieceGroup.You, "Stint and stop", n => n.Player.Fuel.StintNow(n.Session)?.ToSpeech(), new Stint(false, Minutes: 38).Say()),
        new(Piece.YourLastLap, PieceGroup.You, "Last lap", n => n.Session.PlayerCar is { } me ? Said("last lap", CarSaid.LastLapS(me, n.Session.SessionNum)) : null, Said("last lap", 108.6)!),
        new(Piece.YourBestLap, PieceGroup.You, "Best lap", n => n.Session.PlayerCar is { } me ? Said("best", me.BestLap(n.Session.SessionNum)?.LapTimeS) : null, Said("best", 108.1)!),
        new(Piece.RaceAround, PieceGroup.Race, "Who's around you", n => AroundFact.Now(n.Session, n.AroundRangeS)?.ToSpeech(), new AroundFact(8, new Neighbour("P7", 1.4), new Neighbour("P9", 2.6), AroundFact.DefaultRangeS).ToSpeech()),
        new(Piece.RaceClock, PieceGroup.Race, "Laps or time left", n => n.Clock.Length > 0 ? n.Clock : null, "Lap 5 · 12:34 left"),
        new(Piece.RaceLeader, PieceGroup.Race, "Leader", n => CarSaid.Leader(n.Session), CarSaid.LeaderText("Dyer", 13)),
        new(Piece.RaceInPits, PieceGroup.Race, "Cars in the pits", n => CarSaid.InPits(n.Session), CarSaid.InPitsText(2)),
        new(Piece.RaceFastestLap, PieceGroup.Race, "Fastest lap", n => CarSaid.FastestLap(n.Session), new BestLapFact(110.86, 3, Mine: false, SessionBest: true).ToSpeech()),
        new(Piece.IRatingPlace, PieceGroup.IRating, "Your place now", n => n.Session.PlayerCar is { Position: > 0 } me ? RatingSaid.At(n.Session, me.Position) : null, RatingSaid.AtText(26, -67)),
        new(Piece.IRatingPlaceUp, PieceGroup.IRating, "One place up", n => n.Session.PlayerCar is { Position: > 1 } me ? RatingSaid.At(n.Session, me.Position - 1) : null, RatingSaid.AtText(25, -60)),
        new(Piece.IRatingLine, PieceGroup.IRating, "The line", n => RatingSaid.Field(n.Session) is { } f ? new IRatingLineFact(IRating.BreakEvenPosition(f.Ratings, f.Me), f.Ratings.Count).ToSpeech() : null, new IRatingLineFact(15, 29).ToSpeech()),
        new(Piece.IRatingField, PieceGroup.IRating, "Strength of field", n => RatingSaid.Field(n.Session) is { } f ? new StrengthOfFieldFact(f.StrengthOfField, f.MyRank, f.Ratings.Count).ToSpeech() : null, new StrengthOfFieldFact(1948, 25, 29).ToSpeech()),
        new(Piece.IncidentsCount, PieceGroup.Incidents, "Your incidents", n => RatingSaid.Incidents(n), RatingSaid.IncidentsText(3, 9)),
        new(Piece.IncidentsAllowance, PieceGroup.Incidents, "This race's allowance", n => n.Player.Incidents.Allowance is { } a ? new IncidentAllowanceFact(a).ToSpeech() : null, new IncidentAllowanceFact(9).ToSpeech()),
        new(Piece.IncidentsPenalty, PieceGroup.Incidents, "Next penalty", n => RatingSaid.Penalty(n.Session), RatingSaid.PenaltyText(12, (17, false))),
        new(Piece.AdminCaution, PieceGroup.Admin, "Throw a caution (!yellow)", n => null, AdminCommands.Thrown),
    ];

    /// <summary>Each subject as the Ask tab names it, in its order.</summary>
    public static IReadOnlyList<(AskSubject Subject, string Label)> Subjects { get; } =
    [
        (AskSubject.CarAhead, "Car ahead"),
        (AskSubject.CarBehind, "Car behind"),
        (AskSubject.NamedCar, "A car"),
        (AskSubject.Place, "A place"),
        (AskSubject.You, "You"),
        (AskSubject.Race, "The race"),
        (AskSubject.IRating, "iRating"),
        (AskSubject.Incidents, "Incidents"),
        (AskSubject.Admin, "Admin"),
    ];

    /// <summary>The group a subject's pieces come from.</summary>
    public static PieceGroup GroupOf(AskSubject subject) => subject switch
    {
        AskSubject.You => PieceGroup.You,
        AskSubject.Race => PieceGroup.Race,
        AskSubject.IRating => PieceGroup.IRating,
        AskSubject.Incidents => PieceGroup.Incidents,
        AskSubject.Admin => PieceGroup.Admin,
        _ => PieceGroup.Car,
    };

    /// <summary>A piece's entry.</summary>
    public static AskPieceEntry Of(Piece piece) =>
        All.FirstOrDefault(e => e.Piece == piece) ?? throw new ArgumentOutOfRangeException(nameof(piece), piece, "no entry");

    private static string? Said(string what, double? seconds) =>
        seconds is > 0 and { } s ? $"{what} {EventFact.LapTime(s)}" : null;

    private static string LapsLeftText(int left) => left == 1 ? "1 lap left" : $"{left} laps left";
}

/// <summary>How the car pieces are worked out, apart so each stays a line in <see cref="AskPieces.All"/>.</summary>
internal static class CarSaid
{
    /// <summary>"Wood, P13": the name as the calls say it, else the place alone.</summary>
    public static string? Name(AskNow now)
    {
        ArgumentNullException.ThrowIfNull(now);
        if (now.Car is not { } car)
        {
            return null;
        }
        return NameText(DriverNames.Spoken(now.Session, car.Idx), car.Position).NullIfEmpty();
    }

    /// <summary>"Wood, P13", the name alone, or the place alone; empty with neither.</summary>
    public static string NameText(string? name, int position)
    {
        string place = position > 0 ? $"P{position}" : "";
        return name is { Length: > 0 } ? (place.Length > 0 ? $"{name}, {place}" : name) : place;
    }

    /// <summary>"1.2 ahead" or "0.8 behind", by where the car is placed against him.</summary>
    public static string? Gap(AskNow now)
    {
        ArgumentNullException.ThrowIfNull(now);
        if (now.Car is not { } car || now.Session.PlayerCar is not { } me || me.GetGapTo(car) is not { } gap)
        {
            return null;
        }
        return GapText(gap, behind: car.Position > 0 && me.Position > 0 && car.Position > me.Position);
    }

    public static string GapText(double gapS, bool behind) =>
        $"{Math.Abs(gapS).ToString("0.0", CultureInfo.InvariantCulture)} {(behind ? "behind" : "ahead")}";

    /// <summary>"0.3 a lap quicker than you" or "you're 0.3 a lap quicker": typical against typical, in the pass call's words.</summary>
    public static string? Pace(AskNow now)
    {
        ArgumentNullException.ThrowIfNull(now);
        if (now.Car is not { } car || now.Session.PlayerCar is not { } me
            || now.Player.Pace.Window.TypicalVersus(me, car, now.Session.SessionNum) is not { } hisMinusTheirs)
        {
            return null;
        }
        return PaceText(hisMinusTheirs);
    }

    /// <summary><paramref name="hisMinusTheirs"/> over 0: the car is quicker.</summary>
    public static string PaceText(double hisMinusTheirs)
    {
        string by = Math.Abs(hisMinusTheirs).ToString("0.0", CultureInfo.InvariantCulture);
        return hisMinusTheirs > 0 ? $"{by} a lap quicker than you" : $"you're {by} a lap quicker";
    }

    public static string NumberText(string number) => $"number {number}";

    public static string IRatingText(int iRating) => $"{iRating} iRating";

    /// <summary>The newest lap time of this session; null without one.</summary>
    public static double? LastLapS(Car car, int sessionNum)
    {
        ArgumentNullException.ThrowIfNull(car);
        return car.Laps.TryGetValue(sessionNum, out Dictionary<int, Lap>? laps)
            ? laps.Values.Where(l => l.LapTimeS is > 0).OrderByDescending(l => l.LapNumber).FirstOrDefault()?.LapTimeS
            : null;
    }

    /// <summary>The car's line in iRacing's driver list.</summary>
    public static DriverEntry? Entry(AskNow now)
    {
        ArgumentNullException.ThrowIfNull(now);
        return now.Car is { } car ? now.Session.Info?.Drivers.FirstOrDefault(d => d.CarIdx == car.Idx) : null;
    }

    /// <summary>"Leader Dyer, on lap 13": his class's leader.</summary>
    public static string? Leader(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.Positions.TryGetValue(1, out int idx) || session.Cars.GetValueOrDefault(idx) is not { } leader)
        {
            return null;
        }
        string who = DriverNames.Spoken(session, idx) ?? "P1";
        return leader.Idx == session.PlayerCar?.Idx ? "You're leading" : LeaderText(who, leader.EventLapsCompleted + 1);
    }

    public static string LeaderText(string who, int lap) => $"Leader {who}, on lap {lap}";

    /// <summary>The session's fastest lap in his class, in the fastest-lap call's words (01-01, his: the call off, "given I can ask
    /// for it now"); null before anyone has one.</summary>
    public static string? FastestLap(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Car? me = session.PlayerCar;
        (Car Car, double LapS)? best = null;
        foreach (Car car in session.Cars.Values.Take(IrsdkVars.CarSlots).Where(c => c.InFrame(session) && (me is null || c.SameClass(me))))
        {
            if (car.BestLap(session.SessionNum)?.LapTimeS is > 0 and { } lapS && (best is null || lapS < best.Value.LapS))
            {
                best = (car, lapS);
            }
        }
        return best is { } b
            ? new BestLapFact(b.LapS, b.Car.Position > 0 ? b.Car.Position : null, b.Car.Idx == session.PlayerCarIdx, SessionBest: true).ToSpeech()
            : null;
    }

    /// <summary>"2 cars in the pits", every class.</summary>
    public static string InPits(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return InPitsText(session.Cars.Values.Count(c => c.OnPitRoad && c.InFrame(session) && c.Idx != session.PlayerCar?.Idx));
    }

    public static string InPitsText(int count) => count switch { 0 => "No cars in the pits", 1 => "1 car in the pits", _ => $"{count} cars in the pits" };

    /// <summary>The request's car's last stop against his own, or "no stop yet"; races only, as the pit watch keeps them.</summary>
    public static string? LastStop(AskNow now)
    {
        ArgumentNullException.ThrowIfNull(now);
        if (now.Car is not { } car || !now.Session.IsRace || now.Session.PlayerCar is not { } me)
        {
            return null;
        }
        return now.Player.CarPits.LastStopOf(car.Idx) is { } stop
            ? Stop(stop, now.Player.CarPits.LastStopOf(me.Idx), me.EventLapsCompleted)
            : "no stop yet";
    }

    /// <summary>His words (12-28): "pit x laps before/after you, probably took tires", in his laps; before his own stop, how
    /// long ago. The kind is a guess from how long it stood, hence "probably"; nothing when it can't be told.</summary>
    public static string Stop(CarLastStop stop, CarLastStop? his, int hisLapsNow)
    {
        ArgumentNullException.ThrowIfNull(stop);
        int ago = hisLapsNow - stop.HisLaps;
        string when = his is { } mine ? Versus(stop.HisLaps - mine.HisLaps)
            : ago <= 0 ? "pit this lap"
            : $"pit {Laps(ago)} ago";
        string kind = stop.Kind switch
        {
            StopKind.FourTyres => ", probably took tires",
            StopKind.FuelOnly => ", probably fuel only",
            StopKind.StopsAgain => ", probably stops again",
            _ => "",
        };
        return when + kind;
    }

    /// <summary>"2 laps since its stop", in the car's own laps; nothing on the lap it came out.</summary>
    public static string? LapsSince(CarLastStop stop, int carLapsNow)
    {
        ArgumentNullException.ThrowIfNull(stop);
        int since = carLapsNow - stop.Laps;
        return since > 0 ? $"{Laps(since)} since its stop" : null;
    }

    private static string Versus(int laps) => laps == 0 ? "pit the same lap as you"
        : $"pit {Laps(Math.Abs(laps))} {(laps < 0 ? "before" : "after")} you";

    private static string Laps(int laps) => laps == 1 ? "1 lap" : $"{laps} laps";

    private static string? NullIfEmpty(this string text) => text.Length > 0 ? text : null;
}

/// <summary>How the iRating and incident pieces are worked out (01-01, his), in the words of the calls that say them.</summary>
internal static class RatingSaid
{
    /// <summary>His class's rated field; null outside a race or with under two rated drivers.</summary>
    public static FieldRatings? Field(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.IsRace && session.Info is { } info ? FieldRatings.From(info) : null;
    }

    /// <summary>"P26, minus 67 iRating": what finishing in that place is worth (an estimate, as the pass calls say it).</summary>
    public static string? At(Session session, int position)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || PassWatch.IRatingAt(session, position) is not { } total)
        {
            return null;
        }
        return AtText(position, total);
    }

    public static string AtText(int position, double total)
    {
        long points = (long)Math.Round(total, MidpointRounding.AwayFromZero);
        return $"P{position}, {(points >= 0 ? "plus" : "minus")} {Math.Abs(points)} iRating";
    }

    /// <summary>"You're at 3x, 6x left": his count, and what's left of this race's allowance once it's worked out.</summary>
    public static string? Incidents(AskNow now)
    {
        ArgumentNullException.ThrowIfNull(now);
        int count = now.Session.PlayerIncidents;
        if (count < 0)
        {
            return null;
        }
        return IncidentsText(count, now.Player.Incidents.Allowance);
    }

    public static string IncidentsText(int count, int? allowance) =>
        $"You're at {count}x" + (allowance is { } a ? IncidentFact.Allowance(a - count) : "");

    /// <summary>"5 to the penalty, at 17x": the next line this race draws; null when it has none.</summary>
    public static string? Penalty(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsRace || session.PlayerIncidents < 0 || session.IncidentLimits.NextLine(session.PlayerIncidents) is not { } next)
        {
            return null;
        }
        return PenaltyText(session.PlayerIncidents, next);
    }

    public static string PenaltyText(int count, (int At, bool IsDq) next) =>
        $"{next.At - count} to the {(next.IsDq ? "DQ" : "penalty")}, at {next.At}x";
}
