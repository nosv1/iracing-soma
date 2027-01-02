using System.Globalization;
using System.Text.Json;

namespace Soma;

/// <summary>
/// One recording → the race database's rows (Chris, 12-10: save everything a race gives, for future
/// strategy). Reads every frame as recorded, so it sees vars the calls don't (temperatures, every
/// car's lap time and flags, tyre wear). Pure: frames in, a <see cref="RaceLog"/> out.
/// </summary>
internal sealed class RaceLogBuilder(string recording)
{
    /// <summary>Rule 3: per recording.</summary>
    public const int MaxEvents = 64;
    public const int MaxSessions = 256;
    public const int MaxIncidents = 2_000;
    public const int MaxFlags = 5_000;

    /// <summary>irsdk_caution | irsdk_cautionWaving (as <see cref="Session.CautionBits"/>).</summary>
    private const uint CautionBits = Session.CautionBits;

    private static readonly (uint Bit, string Name)[] CarFlags =
        [(0x10000, "black"), (0x20000, "disqualify"), (0x80000, "furled"), (0x100000, "meatball")];

    private readonly RaceLog _log = new();
    private readonly Dictionary<int, CarTrack> _cars = [];
    private readonly PlayerStopWatch _myStop = new();
    /// <summary>The session's wet tyre compounds (DriverTires), for his laps on wets.</summary>
    private IReadOnlyList<int> _wetCompounds = [];
    private EventYaml? _yaml;
    private SessionInfo? _info;
    private string _yamlAtUtc = "";
    private (int Sub, int Num)? _session;
    private SessionConditions _conditions = new();
    private int _myIncidents = -1;
    private StraightBins _straights = new();
    private LineGrid _grid = LineGrid.For(0);
    private BrakePoints _brakes = new(LineGrid.For(0));
    private SectionFinder _sections = new(LineGrid.For(0));
    private int _me = -1;

    public void Add(RawFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        JsonElement root = frame.Root;
        int num = RawJson.Int(root, IrsdkVars.SessionNum) ?? 0;
        if (frame.Yaml is { } text)
        {
            EventYaml next = RaceDbYaml.Parse(text);
            if (_session is { } open && (next.SubSessionId != open.Sub || num != open.Num))
            {
                // Same server: the new YAML has the old session's final results; a new server's doesn't.
                CloseSession(next.SubSessionId == open.Sub ? next : _yaml);
            }
            (_yaml, _info) = (next, SessionInfoYaml.Parse(text));
            _yamlAtUtc = frame.YamlFile is { } file ? StartedUtc(file) : _yamlAtUtc;
        }
        if (_yaml is not { } ev || _info is not { } info)
        {
            return;
        }
        if (_session != (ev.SubSessionId, num))
        {
            CloseSession(_yaml);
            OpenSession(ev, info, num);
        }
        int me = RawJson.Int(root, IrsdkVars.PlayerCarIdx) ?? -1;
        bool isRace = ev.Session(num)?.Type == "Race";
        _conditions.Update(root, isRace);
        var ctx = new TickContext(RawJson.Double(root, IrsdkVars.SessionTime) ?? 0, Caution(root, ev), info.Weekend.TrackLengthM,
            info.Weekend.PitSpeedLimitKph / 3.6);
        UpdateIncidents(root, me, ctx.T, ev.SubSessionId, num);
        UpdateCars(root, ev, ctx, me);
        if (me >= 0)
        {
            PlayerTick tick = MyTick(root, me, ctx.Caution);
            _straights.Add(tick);
            _brakes.Add(tick);
            _sections.Add(tick, ctx.T);
            _me = me;
        }
    }

    /// <summary>His car this frame, for the straights; off the track reads as -1.</summary>
    private static PlayerTick MyTick(JsonElement root, int me, bool caution)
    {
        bool onTrack = RawJson.IntAt(root, IrsdkVars.CarIdxTrackSurface, me) == (int)TrackSurface.OnTrack;
        return new PlayerTick(
            onTrack ? RawJson.DoubleAt(root, IrsdkVars.CarIdxLapDistPct, me) ?? -1 : -1,
            RawJson.Double(root, IrsdkVars.YawRate) ?? double.NaN,
            RawJson.Double(root, IrsdkVars.Brake) ?? 0,
            RawJson.Double(root, IrsdkVars.Throttle) ?? 0,
            RawJson.Double(root, IrsdkVars.Speed) ?? 0,
            RawJson.BoolAt(root, IrsdkVars.CarIdxOnPitRoad, me),
            caution,
            SessionConditions.MyIncidents(root) ?? -1);
    }

    public RaceLog Finish()
    {
        CloseSession(_yaml);
        return _log;
    }

    private void OpenSession(EventYaml ev, SessionInfo info, int num)
    {
        _session = (ev.SubSessionId, num);
        _cars.Clear();
        _conditions = new SessionConditions();
        _myIncidents = -1;
        _straights = new StraightBins();
        _grid = LineGrid.For(info.Weekend.TrackLengthM); // 25 m apart (12-20)
        _wetCompounds = info.WetCompounds ?? [];
        _brakes = new BrakePoints(_grid);
        _sections = new SectionFinder(_grid);
        _me = -1;
        if (_log.Events.Count < MaxEvents && !_log.Events.Any(e => e.SubSessionId == ev.SubSessionId))
        {
            DriverYaml? me = ev.Driver(ev.DriverCarIdx);
            _log.Events.Add(new EventRow(ev.SubSessionId, ev.SessionId, ev.SeriesId, ev.TrackId, ev.Track, ev.TrackConfig,
                ev.Category, info.Weekend.TrackLengthM, me?.Car ?? "", me?.CarId ?? 0, ev.DriverCarIdx, info.FuelMaxL,
                _yamlAtUtc, recording) { Official = ev.Official });
        }
    }

    /// <summary>Caution: iRacing's caution bits, or the pace car out on track while racing (the bits hadn't shown in his
    /// recordings by 12-09; the 12-12 Michigan race has them, waving from 228.97 s, 5 s before the pace car left).</summary>
    private static bool Caution(JsonElement root, EventYaml ev)
    {
        if (((uint)(RawJson.Long(root, IrsdkVars.SessionFlags) ?? 0) & CautionBits) != 0)
        {
            return true;
        }
        return ev.Drivers.FirstOrDefault(d => d.IsPaceCar) is { } pace
            && RawJson.Int(root, IrsdkVars.SessionState) == (int)SessionState.Racing
            && RawJson.IntAt(root, IrsdkVars.CarIdxTrackSurface, pace.CarIdx) == (int)TrackSurface.OnTrack
            && !RawJson.BoolAt(root, IrsdkVars.CarIdxOnPitRoad, pace.CarIdx);
    }

    private void UpdateCars(JsonElement root, EventYaml ev, TickContext ctx, int me)
    {
        int? myIncidents = SessionConditions.MyIncidents(root);
        foreach (DriverYaml driver in ev.Drivers.Where(d => d.IsRacer))
        {
            if (CarTrack.Read(root, driver.CarIdx) is not { } car)
            {
                continue;
            }
            if (!_cars.TryGetValue(driver.CarIdx, out CarTrack? track))
            {
                track = new CarTrack(ev.SubSessionId, _session!.Value.Num, driver.CarIdx, _grid);
                _cars[driver.CarIdx] = track;
            }
            bool mine = driver.CarIdx == me;
            if (mine)
            {
                _myStop.Update(root, car.OnPitRoad);
            }
            track.Update(car, ctx, SessionConditions.Extras(root, mine, myIncidents, _wetCompounds));
            if (mine && track.ClosedStop is { } stop)
            {
                track.ReplaceLastStop(_myStop.Amend(stop, root));
            }
            AddFlags(track, car, ctx.T);
        }
    }

    private void AddFlags(CarTrack track, CarTick car, double t)
    {
        foreach ((uint bit, string name) in CarFlags)
        {
            if ((track.NewFlags & bit) != 0 && _log.Flags.Count < MaxFlags)
            {
                _log.Flags.Add(new FlagRow(_session!.Value.Sub, _session.Value.Num, track.CarIdx, t, car.LapCompleted + 1, name));
            }
        }
    }

    private void UpdateIncidents(JsonElement root, int me, double t, int sub, int num)
    {
        if (SessionConditions.MyIncidents(root) is not { } count)
        {
            return;
        }
        if (_myIncidents >= 0 && count > _myIncidents && _log.Incidents.Count < MaxIncidents)
        {
            int lap = (RawJson.IntAt(root, IrsdkVars.CarIdxLapCompleted, Math.Max(me, 0)) ?? 0) + 1;
            _log.Incidents.Add(new IncidentRow(sub, num, t, lap,
                RawJson.DoubleAt(root, IrsdkVars.CarIdxLapDistPct, Math.Max(me, 0)) ?? -1, count - _myIncidents, count));
        }
        _myIncidents = count;
    }

    /// <summary>The session's pit stretch (12-19): pit road where the cars driven in entered and left it (the median of
    /// each), widened to his braking points either side; null with no stop driven in.</summary>
    private PitStretch? Stretch()
    {
        StopRow[] driven = [.. _cars.Values.SelectMany(c => c.Stops).Where(s => s.FromTrack).Take(CarTrack.MaxStops)];
        if (driven.Length == 0)
        {
            return null;
        }
        double entry = driven.Select(s => s.InPct).Order().ElementAt(driven.Length / 2);
        double exit = driven.Select(s => s.OutPct).Order().ElementAt(driven.Length / 2);
        return _brakes.Stretch(entry, exit);
    }

    /// <summary>The session's laps and stops into the log, then its summary and drivers. A session with no
    /// laps at all (a brief mismatch while a server switches) is left out.</summary>
    private void CloseSession(EventYaml? ev)
    {
        if (_session is not { } key)
        {
            return;
        }
        _session = null;
        _log.TrackBins.AddRange(_straights.Rows(key.Sub, key.Num));
        PitStretch? stretch = Stretch();
        foreach (CarTrack track in _cars.Values)
        {
            track.Finish(stretch);
            _log.Laps.AddRange(track.Laps);
            _log.Stops.AddRange(track.Stops);
        }
        // Where his sections go and his line crossings (12-20): the Debrief times the track's sections from them; other
        // cars' crossings later, if wanted.
        _log.SectionMarks.AddRange(_sections.Marks(key.Sub, key.Num));
        if (_cars.TryGetValue(_me, out CarTrack? mine))
        {
            _log.LapLines.AddRange(mine.LineRows());
        }
        if (ev is null || ev.SubSessionId != key.Sub || ev.Session(key.Num) is not { } yaml
            || !_cars.Values.Any(c => c.Laps.Count > 0) || _log.Sessions.Count >= MaxSessions)
        {
            return;
        }
        _log.Sessions.Add(RaceLogSummary.Session(ev, yaml, _info, _conditions, _cars));
        _log.Drivers.AddRange(RaceLogSummary.Drivers(ev, yaml, _conditions.Grid, _cars));
    }

    /// <summary>The recorder names YAML files "tick-unixseconds.yaml".</summary>
    private static string StartedUtc(string file) =>
        double.TryParse(Path.GetFileNameWithoutExtension(file).Split('-', 2)[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out double unix)
            ? DateTimeOffset.FromUnixTimeMilliseconds((long)(unix * 1000)).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
            : "";

    /// <summary>Reads a whole recording.</summary>
    public static RaceLog FromRecording(string recordingDir, bool live = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingDir);
        var builder = new RaceLogBuilder(Path.GetFileName(Path.TrimEndingDirectorySeparator(recordingDir)));
        foreach (RawFrame frame in new RecordingLoader(recordingDir).RawFrames(live))
        {
            builder.Add(frame);
        }
        return builder.Finish();
    }
}
