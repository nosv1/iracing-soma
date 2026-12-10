namespace Soma;

/// <summary>Someone in one of his races: their finishing position, null if not classified.</summary>
internal sealed record RaceOpponent(int UserId, string Name, int IRating, int? Position);

/// <summary>One race he was in (Chris, 12-08: record who I race with).</summary>
internal sealed record RaceRecord(
    int SubSessionId, string StartedUtc, int TrackId, string TrackName, int SeriesId,
    int? MyPosition, IReadOnlyList<RaceOpponent> Opponents);

/// <summary>A driver in this event he has raced before: how often, and the last time.</summary>
internal sealed record FamiliarDriver(
    int UserId, string Name, int Times, string LastTrack, int? TheirLastPosition, int? MyLastPosition);

internal static class RaceHistory
{
    /// <summary>The race session's record from the session YAML, once it has results; null otherwise
    /// (no race session, no results yet, or he isn't a driver in it).</summary>
    public static RaceRecord? FromSessionInfo(SessionInfo info, string startedUtc)
    {
        ArgumentNullException.ThrowIfNull(info);
        SessionEntry? race = info.Sessions.LastOrDefault(s => SessionTypes.Parse(s.SessionType).IsRace());
        if (race?.Results is not { Count: > 0 } results || info.Me is not { IsRacer: true } me)
        {
            return null;
        }
        var positionOf = results.GroupBy(r => r.CarIdx).ToDictionary(g => g.Key, g => g.First().Position);
        List<RaceOpponent> opponents = [.. info.Drivers
            .Where(d => d.IsRacer && d.CarIdx != me.CarIdx)
            .Select(d => new RaceOpponent(d.UserId, d.UserName, d.IRating, positionOf.TryGetValue(d.CarIdx, out int p) ? p : null))];
        return new RaceRecord(
            info.Weekend.SubSessionId, startedUtc, info.Weekend.TrackId, info.Weekend.TrackName, info.Weekend.SeriesId,
            positionOf.TryGetValue(me.CarIdx, out int mine) ? mine : null, opponents);
    }

    /// <summary>Drivers in <paramref name="now"/> he has raced before (other events only), most
    /// raced first, then most recent.</summary>
    public static List<FamiliarDriver> Familiar(IEnumerable<RaceRecord> history, SessionInfo now)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(now);
        List<RaceRecord> past = [.. history
            .Where(r => r.SubSessionId != now.Weekend.SubSessionId)
            .OrderBy(r => r.StartedUtc, StringComparer.Ordinal)];
        var familiar = new List<FamiliarDriver>();
        foreach (DriverEntry driver in now.Drivers.Where(d => d.IsRacer && d.CarIdx != now.DriverCarIdx))
        {
            List<(RaceRecord Race, RaceOpponent Them)> shared = [.. past
                .Select(r => (Race: r, Them: r.Opponents.FirstOrDefault(o => o.UserId == driver.UserId)))
                .Where(x => x.Them is not null)
                .Select(x => (x.Race, x.Them!))];
            if (shared.Count > 0)
            {
                (RaceRecord last, RaceOpponent them) = shared[^1];
                familiar.Add(new FamiliarDriver(driver.UserId, driver.UserName, shared.Count, last.TrackName, them.Position, last.MyPosition));
            }
        }
        return [.. familiar.OrderByDescending(f => f.Times)];
    }

    /// <summary>iRacing adds digits to tell same-named drivers apart ("Ricardo Perez6"); not spoken.</summary>
    public static string SpokenName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Trim().TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').Trim();
    }
}
