namespace Soma.App;

/// <summary>A <see cref="RaceLog"/>'s rows into the race database, one INSERT per row.</summary>
internal static class RaceDbWrite
{
    public static void All(RaceDb db, string recording, RaceLog log)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(log);
        foreach (EventRow e in log.Events)
        {
            db.Run("INSERT INTO events VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14)",
                recording, e.SubSessionId, e.SessionId, e.SeriesId, e.TrackId, e.Track, e.TrackConfig, e.Category,
                e.TrackLengthM, e.Car, e.CarId, e.MyCarIdx, e.FuelMaxL, e.StartedUtc, e.Official);
        }
        foreach (SessionRow s in log.Sessions)
        {
            Session(db, recording, s);
            Tread(db, recording, (s.SubSessionId, s.SessionNum, "end", s.LapsComplete, null), s.TreadEndStrips);
        }
        foreach (DriverRow d in log.Drivers)
        {
            db.Run("INSERT INTO drivers VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15)",
                recording, d.SubSessionId, d.SessionNum, d.CarIdx, d.UserId, d.Name, d.IRating, d.CarClassId, d.Car,
                d.StartPosition, d.FinishPosition, d.LapsComplete, d.BestLapS, d.Incidents, d.ReasonOut, d.Licence);
        }
        foreach (LapRow l in log.Laps)
        {
            db.Run("INSERT INTO laps VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15,$p16,$p17,$p18)",
                recording, l.SubSessionId, l.SessionNum, l.CarIdx, l.Lap, l.CrossedAtS, l.LapTimeS, l.Official, l.Position,
                l.Caution, l.PitRoad, l.StintLap, l.FuelL, l.Incidents, l.TrackTempC, l.AirTempC, l.Wetness, l.Precipitation, l.WetTyres);
        }
        foreach (StopRow s in log.Stops)
        {
            Stop(db, recording, s);
            Tread(db, recording, (s.SubSessionId, s.SessionNum, "stop", s.Lap, s.InAtS), s.Strips);
        }
        foreach (IncidentRow i in log.Incidents)
        {
            db.Run("INSERT INTO incidents VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",
                recording, i.SubSessionId, i.SessionNum, i.AtS, i.Lap, i.LapPct, i.Added, i.Total);
        }
        foreach (TrackBinRow b in log.TrackBins)
        {
            db.Run("INSERT INTO track_bins VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10)",
                recording, b.SubSessionId, b.SessionNum, b.Bin, b.Laps, b.Calm[0], b.Calm[1], b.Calm[2], b.Calm[3], b.Calm[4], b.Calm[5]);
        }
        foreach (SectionMarkRow m in log.SectionMarks)
        {
            db.Run("INSERT INTO section_marks VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
                recording, m.SubSessionId, m.SessionNum, m.Laps, m.Line, m.Ends, m.Brakes);
        }
        foreach (LapLineRow c in log.LapLines)
        {
            db.Run("INSERT INTO lap_lines VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)",
                recording, c.SubSessionId, c.SessionNum, c.CarIdx, c.Lap, c.Line, c.AtS, c.Caution ? 1 : 0, c.Pit ? 1 : 0);
        }
        foreach (FlagRow f in log.Flags)
        {
            db.Run("INSERT INTO flags VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
                recording, f.SubSessionId, f.SessionNum, f.CarIdx, f.AtS, f.Lap, f.Flag);
        }
    }

    /// <summary>One row per tyre read: a stop's (in the box) or the session's end (builder 12, his, 12-23).</summary>
    private static void Tread(RaceDb db, string recording, (int Sub, int Session, string Reading, int? Lap, double? AtS) at,
        IReadOnlyList<TreadStrips?> strips)
    {
        for (int i = 0; i < strips.Count && i < TreadStrips.Tyres.Count; i++)
        {
            if (strips[i] is { } t)
            {
                db.Run("INSERT INTO tread VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9)",
                    recording, at.Sub, at.Session, at.Reading, at.Lap, at.AtS, TreadStrips.Tyres[i], t.Inner, t.Middle, t.Outer);
            }
        }
    }

    private static void Session(RaceDb db, string recording, SessionRow s) =>
        db.Run("""
            INSERT INTO sessions VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15,$p16,
                $p17,$p18,$p19,$p20,$p21,$p22,$p23,$p24,$p25,$p26,$p27,$p28,$p29,$p30,$p31,$p32,$p33)
            """,
            recording, s.SubSessionId, s.SessionNum, s.Type, s.LapsTotal, s.TimeTotalS, s.WeatherType, s.Skies,
            s.AirTempStartC, s.TrackTempStartC, s.TrackTempEndC, s.WetnessMax, s.DeclaredWet, s.FuelStartL, s.FuelEndL,
            s.StartPosition, s.FinishPosition, s.FinishClassPosition, s.LapsComplete, s.BestLapS, s.ClassBestLapS,
            s.Incidents, s.ReasonOut, s.GreenLaps, s.CautionLaps, s.FieldSize, s.StrengthOfField, s.MyIRating,
            s.IRatingLine, s.IRatingChangeEst, s.TreadEndLf, s.TreadEndRf, s.TreadEndLr, s.TreadEndRr);

    private static void Stop(RaceDb db, string recording, StopRow s) =>
        db.Run("""
            INSERT INTO stops VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15,$p16,
                $p17,$p18,$p19,$p20,$p21,$p22,$p23,$p24,$p25,$p26)
            """,
            recording, s.SubSessionId, s.SessionNum, s.CarIdx, s.Lap, s.InAtS, s.OutAtS, s.LaneS, s.StoppedS, s.Caution,
            s.FromTrack, s.InPct, s.OutPct, s.LossS, s.DriveThroughS, s.FuelAddedL, s.TyresChanged, s.RepairS,
            s.OptRepairS, s.WearLf, s.WearRf, s.WearLr, s.WearRr, s.BoxInS, s.LaunchS, s.OutEstS, s.OptRepairDoneS);
}
