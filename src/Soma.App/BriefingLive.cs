namespace Soma.App;

/// <summary>The session iRacing has loaded, as the briefing follows it (his ask, 12-11: "we have to make this automatic"):
/// the track and his car, the tank this event allows, the track's kind, and the race and qualifying lengths from the
/// session itself, so a first visit is briefed before races.db has a lap of it.</summary>
internal sealed record LiveCombo(int TrackId, string Track, int CarId, string Car, double TankL, string Kind, RaceLength Race, RaceLength Quali)
{
    /// <summary>Ovals under this length are short ovals (as <see cref="RaceStats.Kind"/>: Langley, South Boston, Lanier).</summary>
    public const double ShortOvalM = 1700;

    /// <summary>The car's tank as built, before any balance-of-performance cap; 0 unknown.</summary>
    public double FullTankL { get; init; }

    /// <summary>The session's info, for his licence and the corners of a lap (12-25).</summary>
    public SessionInfo? Info { get; init; }

    /// <summary>The series' pit rules (12-23).</summary>
    public PitRule PitRule { get; init; }

    /// <summary>Null until a session with a track and his car is loaded.</summary>
    public static LiveCombo? From(SessionInfo? info)
    {
        if (info is not { Weekend.TrackId: > 0 } || info.Me is not { CarId: > 0 } me)
        {
            return null;
        }
        WeekendInfo w = info.Weekend;
        string kind = !w.IsOval ? "road" : w.TrackLengthM is > 0 and < ShortOvalM ? "short oval" : "oval";
        return new LiveCombo(w.TrackId, w.TrackName, me.CarId, me.CarName, info.FuelMaxL, kind,
            LengthOf(info.Sessions.LastOrDefault(s => s.SessionType == "Race")),
            LengthOf(info.Sessions.LastOrDefault(s => s.SessionType.Contains("Qualify", StringComparison.Ordinal))))
        {
            FullTankL = info.FullTankL,
            Info = info,
            PitRule = w.PitRule,
        };
    }

    public bool Is(int trackId, int carId) => TrackId == trackId && CarId == carId;

    /// <summary>A count of laps, else the clock in minutes; neither when the session has none (or isn't there).</summary>
    private static RaceLength LengthOf(SessionEntry? session)
    {
        if (session is null)
        {
            return new RaceLength(null, null);
        }
        if (int.TryParse(session.SessionLaps, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int laps)
            && laps > 0)
        {
            return new RaceLength(laps, null);
        }
        return new RaceLength(null, session.TimeS > 0 ? session.TimeS / 60 : null);
    }
}
