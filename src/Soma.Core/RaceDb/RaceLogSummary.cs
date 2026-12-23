namespace Soma;

/// <summary>A session's summary row and its drivers, from iRacing's results and what the cars did.</summary>
internal static class RaceLogSummary
{
    public static SessionRow Session(
        EventYaml ev, SessionYaml session, SessionInfo? info, SessionConditions conditions, IReadOnlyDictionary<int, CarTrack> cars)
    {
        ArgumentNullException.ThrowIfNull(ev);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(conditions);
        ArgumentNullException.ThrowIfNull(cars);
        ResultYaml? mine = session.Results.FirstOrDefault(r => r.CarIdx == ev.DriverCarIdx);
        int myClass = ev.Driver(ev.DriverCarIdx)?.CarClassId ?? 0;
        double[] classBests = [.. session.Results
            .Where(r => ev.Driver(r.CarIdx)?.CarClassId == myClass && r.BestLapS is > 0).Select(r => r.BestLapS!.Value)];
        IReadOnlyList<LapRow> myLaps = cars.TryGetValue(ev.DriverCarIdx, out CarTrack? me) ? me.Laps : [];
        var row = new SessionRow(ev.SubSessionId, session.SessionNum, session.Type)
        {
            LapsTotal = session.LapsTotal,
            TimeTotalS = session.LapsTotal is null ? session.TimeTotalS : null,
            WeatherType = ev.WeatherType,
            Skies = ev.Skies,
            AirTempStartC = conditions.AirTempStartC,
            TrackTempStartC = conditions.TrackTempStartC,
            TrackTempEndC = conditions.TrackTempEndC,
            WetnessMax = conditions.WetnessMax,
            DeclaredWet = conditions.DeclaredWet,
            FuelStartL = conditions.FuelStartL,
            FuelEndL = conditions.FuelEndL,
            TreadEndLf = conditions.TreadEnd[0], TreadEndRf = conditions.TreadEnd[1],
            TreadEndLr = conditions.TreadEnd[2], TreadEndRr = conditions.TreadEnd[3],
            TreadEndStrips = conditions.TreadEndStrips.Any(s => s is not null) ? [.. conditions.TreadEndStrips] : [],
            StartPosition = conditions.Grid.TryGetValue(ev.DriverCarIdx, out int grid) ? grid : null,
            FinishPosition = mine?.Position,
            FinishClassPosition = mine?.ClassPosition,
            LapsComplete = mine?.LapsComplete,
            BestLapS = mine?.BestLapS,
            ClassBestLapS = classBests.Length > 0 ? classBests.Min() : null,
            Incidents = mine?.Incidents,
            ReasonOut = mine?.ReasonOut ?? "",
            GreenLaps = myLaps.Count(l => !l.Caution),
            CautionLaps = myLaps.Count(l => l.Caution),
        };
        return session.Type == "Race" && info is not null ? WithIRating(row, info, mine) : row;
    }

    /// <summary>Strength of field, the iRating line and the estimated change at his class finish.</summary>
    private static SessionRow WithIRating(SessionRow row, SessionInfo info, ResultYaml? mine)
    {
        if (FieldRatings.From(info) is not { } field)
        {
            return row;
        }
        int? finish = mine?.ClassPosition is > 0 and { } p && p <= field.Ratings.Count ? p : null;
        return row with
        {
            FieldSize = field.Ratings.Count,
            StrengthOfField = field.StrengthOfField,
            MyIRating = field.Ratings[field.Me],
            IRatingLine = IRating.BreakEvenPosition(field.Ratings, field.Me),
            IRatingChangeEst = finish is { } f ? Math.Round(IRating.ChangeAt(field.Ratings, field.Me, f), 1) : null,
        };
    }

    /// <summary>Every racer who has a result or ran a lap.</summary>
    public static IEnumerable<DriverRow> Drivers(
        EventYaml ev, SessionYaml session, IReadOnlyDictionary<int, int> grid, IReadOnlyDictionary<int, CarTrack> cars)
    {
        ArgumentNullException.ThrowIfNull(ev);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(cars);
        foreach (DriverYaml d in ev.Drivers.Where(d => d.IsRacer))
        {
            ResultYaml? r = session.Results.FirstOrDefault(x => x.CarIdx == d.CarIdx);
            bool ran = cars.TryGetValue(d.CarIdx, out CarTrack? track) && track.Laps.Count > 0;
            if (r is null && !ran)
            {
                continue;
            }
            yield return new DriverRow(ev.SubSessionId, session.SessionNum, d.CarIdx, d.UserId, d.Name, d.IRating, d.CarClassId,
                d.Car, grid.TryGetValue(d.CarIdx, out int start) ? start : null, r?.Position, r?.LapsComplete, r?.BestLapS,
                r?.Incidents, r?.ReasonOut ?? "");
        }
    }
}
