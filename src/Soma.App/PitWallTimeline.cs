using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace Soma.App;

/// <summary>A car class: iRacing's id, short name and colour ("#ffda59", null when the YAML has none).</summary>
internal sealed record PitWallClass(int Id, string Name, string? Color);

/// <summary>A car in the session. <paramref name="Short"/>: the name as the calls say it; <paramref name="StartPos"/>: its place on
/// iRacing's grid, over every class (races only).</summary>
internal sealed record PitWallCarInfo(int Idx, string Number, string Name, string? Short, int ClassId, string Model, int? Irating,
    string? Licence, int? StartPos);

/// <summary>The plan for the page: <paramref name="Tyres"/> "4 tyres" or "fuel only", as the box call says it.</summary>
internal sealed record PitWallPlanJson(string Name, int? NextStopLap, double? FillL, string? Tyres);

internal sealed record PitWallMeJson(int Pos, int ClassPos, int Lap, int? Incidents, double? FuelL, double? BurnL, double? LapsOfFuel,
    double? FuelTimeS, int? SpareLaps, string? Stint, PitWallPlanJson? Plan, PitWallWindow? Window, int? PitNowPos, double? IrDelta, string? CarFlag);

/// <summary>One second. <paramref name="Cars"/>: per car idx, pos, classPos, lapsDone, lapPct, gapToMeS (on the road, as the
/// relative), lastLapS, bestLapS, typicalS, stops, state (<see cref="PitWallCarState"/>), raceGapS (in the race, laps included); <paramref name="Predicted"/>: idx, lap, sure (1) or not (0).</summary>
internal sealed record PitWallFrameJson(double T, string Flag, int? LapsLeft, double? TimeLeftS, PitWallWeather Weather, PitWallMeJson? Me,
    IReadOnlyList<double?[]> Cars, IReadOnlyList<int[]> Predicted);

internal sealed record PitWallCallJson(double T, string Who, string Text);

/// <summary>A stop: <paramref name="T"/> when it drove onto pit road; <paramref name="Lap"/> its laps done as it left;
/// <paramref name="FuelL"/> null (Soma doesn't see another car's fuel); <paramref name="Tyres"/> Soma's guess from the time it
/// stood ("probably 4 tyres", "probably fuel only", "short fill, stops again": less than the fuel to the flag), null when it can't tell.</summary>
internal sealed record PitWallStopJson(int Idx, double T, int Lap, double StationaryS, double? FuelL, string? Tyres);

/// <summary>His inputs, a column each (<see cref="PitWallInputs"/>): sample i is at <paramref name="T0"/> + i × <paramref name="StepS"/>;
/// <paramref name="LockDeg"/> the wheel's lock, null when the recording doesn't say.</summary>
internal sealed record PitWallInputsJson(double T0, double StepS, int? LockDeg, IReadOnlyList<int?> Throttle, IReadOnlyList<int?> Brake,
    IReadOnlyList<int?> SteerDeg, IReadOnlyList<int?> Gear, IReadOnlyList<int?> Kph, IReadOnlyList<int?> Abs);

/// <summary>A session's timeline as the page reads it (/api/pitwall). <paramref name="TrackId"/>: iRacing's, for the track map
/// (/api/trackmap); <paramref name="Inputs"/>: null when the span has no frame.</summary>
internal sealed record PitWallDoc(string Key, int Session, string Type, string Track, double StartS, double EndS, double? GreenS,
    double? CheckeredS, int StepS, int? Me, IReadOnlyList<PitWallClass> Classes, IReadOnlyList<PitWallCarInfo> Cars,
    IReadOnlyList<PitWallFrameJson> Frames, IReadOnlyList<PitWallCallJson> Calls, IReadOnlyList<PitWallStopJson> Stops)
{
    public int TrackId { get; init; }
    public PitWallInputsJson? Inputs { get; init; }
}

/// <summary>Which session of which recording: <paramref name="Key"/> its folder's name, <paramref name="Dir"/> the folder.</summary>
internal sealed record PitWallAsk(string Key, string Dir, int SessionNum);

/// <summary>How the replay runs. <paramref name="Settings"/>: his, fixed for the run (null: Soma's defaults, as the golden
/// transcripts run); <paramref name="NameDrivers"/>: by name, as he heard it; <paramref name="Priors"/>: what races.db says.</summary>
internal sealed record PitWallRun(SomaSettings? Settings, bool NameDrivers, RacePriors? Priors)
{
    /// <summary>The track's turns, said in practice as live; null: not said.</summary>
    public Func<int, double[]>? TurnPicks { get; init; }

    /// <summary>The turns for the pit exit call alone (the golden transcripts'); null: <see cref="TurnPicks"/>.</summary>
    public Func<int, double[]>? PitExitTurns { get; init; }
    public Func<int, IReadOnlyList<OvalPlace>>? OvalPlaces { get; init; }

    /// <summary>The recorded call-window counts, so the calls that wait for one go when they went live; null: at once.</summary>
    public Func<int, double, (int[] Laps, int[] Calm)>? RecordedBins { get; init; }
}

/// <summary>The pit wall's timeline (his design, 12-30: the stream beside what Soma thought): a fresh <see cref="Pipeline"/> over
/// the recording, no audio, a <see cref="PitWallSnapshot"/> each second of the asked session (<see cref="PitWallSpan"/>) and
/// every call said in it.</summary>
internal static class PitWallTimeline
{
    /// <summary>Bumped whenever what's built changes: the disk cache is keyed by it.</summary>
    public const int Version = 5; // 5 (01-01): the fill is the service Soma set, not its own sum each second

    /// <summary>Rule 3: calls kept for one session.</summary>
    public const int MaxCalls = 20_000;

    /// <summary>The build reports how far it is every this many frames.</summary>
    private const int ProgressEvery = 120;

    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Throws <see cref="KeyNotFoundException"/> when the recording has no such session.</summary>
    public static PitWallDoc Build(PitWallAsk ask, PitWallRun run, Action<PitWallSpan>? progress = null, CancellationToken stop = default)
    {
        ArgumentNullException.ThrowIfNull(ask);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentOutOfRangeException.ThrowIfNegative(ask.SessionNum);
        var span = new PitWallSpan(ask.SessionNum);
        var calls = new List<PitWallCallJson>();
        int frameSession = -1;
        void Add(string who, string text, double t)
        {
            if (frameSession == ask.SessionNum && calls.Count < MaxCalls)
            {
                calls.Add(new PitWallCallJson(R(t, 2) ?? 0, who, text.Replace('\n', ' ')));
            }
        }
        var pipeline = new Pipeline(new Player(Program.Constants), run.Settings is { } fixedSettings ? SettingsStore.Fixed(fixedSettings) : null,
            (call, t) => Add("spotter", Spotter.Phrase(call), t), (fact, t) => Add(Transcript.Who(fact), fact.ToSpeech(), t), null, run.RecordedBins)
        {
            PitExitTurns = run.PitExitTurns, OvalPlaces = run.OvalPlaces, NameDrivers = run.NameDrivers, Priors = run.Priors, PriorsAtOnce = true,
            Handled = span.Update,
        };
        pipeline.TurnPicks = run.TurnPicks;
        int read = 0;
        foreach (Frame frame in new RecordingLoader(ask.Dir).Frames())
        {
            stop.ThrowIfCancellationRequested();
            if (span.Done)
            {
                break;
            }
            frameSession = frame.SessionNum;
            pipeline.Handle(frame);
            if (++read % ProgressEvery == 0)
            {
                progress?.Invoke(span);
            }
        }
        if (pipeline.Errors > 0)
        {
            Log.Info($"pit wall: {pipeline.Errors} frame(s) of {ask.Key} skipped (logged above)");
        }
        return Doc(ask, span, [.. calls.Where(c => c.T >= (R(span.StartS, 2) ?? 0) && c.T <= (R(span.EndS, 2) ?? 0))]);
    }

    private static PitWallDoc Doc(PitWallAsk ask, PitWallSpan span, List<PitWallCallJson> calls)
    {
        if (span.StartS is not { } start || span.EndS is not { } end || span.Info is not { } info || span.Last is not { } session)
        {
            throw new KeyNotFoundException($"recording {ask.Key} has no session {ask.SessionNum} to show");
        }
        int? me = info.DriverCarIdx >= 0 ? info.DriverCarIdx : null;
        List<DriverEntry> drivers = [.. info.Drivers.Where(d => !d.IsPaceCar && !d.IsSpectator).Take(IrsdkVars.CarSlots)];
        List<PitWallClass> classes = [.. drivers.GroupBy(d => d.CarClassId).Take(IrsdkVars.CarSlots)
            .Select(g => new PitWallClass(g.Key, g.First().CarClassName, Color(g.First().CarClassColor)))];
        bool race = span.Type.IsRace();
        List<PitWallCarInfo> cars = [.. drivers.Select(d => new PitWallCarInfo(d.CarIdx, d.CarNumber, RaceHistory.SpokenName(d.UserName),
            DriverNames.Spoken(session, d.CarIdx), d.CarClassId, d.CarName, d.IRating > 0 ? d.IRating : null, SafetyRating.Shown(d.LicString),
            race ? info.Qualified.FirstOrDefault(q => q.CarIdx == d.CarIdx)?.Position : null))];
        List<PitWallStopJson> stops = [.. span.Stops.Seen.Select(s => new PitWallStopJson(s.Idx, R(s.InAtS, 1) ?? 0, s.Lap, R(s.StoppedS, 1) ?? 0, null, TyresOf(s.Kind)))];
        string type = info.FindSession(ask.SessionNum)?.SessionType is { Length: > 0 } named ? named : span.Type.ToString();
        return new PitWallDoc(ask.Key, ask.SessionNum, type, info.Weekend.TrackName, R(start, 2) ?? 0, R(end, 2) ?? 0, R(span.GreenS, 2),
            R(span.CheckeredS, 2), 1, me, classes, cars, [.. span.Frames.Select(FrameOf)], calls, stops)
        {
            TrackId = info.Weekend.TrackId,
            Inputs = InputsOf(span.Inputs),
        };
    }

    /// <summary>His inputs as the page reads them; null with none.</summary>
    internal static PitWallInputsJson? InputsOf(PitWallInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        return inputs.T0S is not { } t0 || inputs.Count == 0 ? null
            : new PitWallInputsJson(t0, PitWallInputs.StepS, inputs.LockDeg, inputs.Throttle, inputs.Brake, inputs.SteerDeg, inputs.Gear,
                inputs.Kph, inputs.Abs);
    }

    /// <summary>One snapshot as the page reads it: numbers rounded to what's shown, anything not finite null (JSON has no NaN).</summary>
    internal static PitWallFrameJson FrameOf(PitWallSnapshot s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var weather = new PitWallWeather(R(s.Weather.TrackC, 1), R(s.Weather.AirC, 1), s.Weather.Wetness, R(s.Weather.Precip, 3));
        List<double?[]> cars = [.. s.Cars.Select(c => new double?[]
        {
            c.Idx, c.Pos, c.ClassPos, c.LapsDone, R(c.LapPct, 4), R(c.GapToMeS, 2), R(c.LastLapS, 3), R(c.BestLapS, 3), R(c.TypicalS, 3),
            c.Stops, (int)c.State, R(c.RaceGapS, 2),
        })];
        List<int[]> predicted = [.. s.Predicted.Select(p => new[] { p.Idx, p.Lap, p.Sure ? 1 : 0 })];
        return new PitWallFrameJson(s.T, FlagName(s.Flag), s.LapsLeft, R(s.TimeLeftS, 1), weather, s.Me is { } me ? MeOf(me) : null, cars, predicted);
    }

    private static PitWallMeJson MeOf(PitWallMe me) => new(me.Pos, me.ClassPos, me.Lap, me.Incidents, R(me.FuelL, 2), R(me.BurnL, 3),
        R(me.LapsOfFuel, 2), R(me.FuelTimeS, 0), me.SpareLaps, me.Stint?.Replace('\n', ' '),
        me.Plan is { } plan ? new PitWallPlanJson(plan.Name, plan.NextStopLap, R(plan.FillL, 1), plan.Tyres is { } t ? (t ? "4 tyres" : "fuel only") : null) : null,
        me.Window, me.PitNowPos, R(me.IrDelta, 1), me.CarFlag);

    private static string FlagName(PitWallFlag flag) => flag switch
    {
        PitWallFlag.Green => "green",
        PitWallFlag.Caution => "caution",
        PitWallFlag.White => "white",
        PitWallFlag.Checkered => "checkered",
        _ => "other",
    };

    /// <summary>A guess from how long the car stood, so said as one, as the Ask tab says it (12-30, his: "the events suggest fuel only
    /// for every driver": at Motegi every stop stood about the time of its fill, and tyres changed during a fill don't show).</summary>
    private static string? TyresOf(StopKind kind) => kind switch
    {
        StopKind.FourTyres => "probably 4 tyres",
        StopKind.FuelOnly => "probably fuel only",
        StopKind.StopsAgain => "short fill, stops again",
        _ => null,
    };

    /// <summary>iRacing's "0xffda59" as "#ffda59"; null when it isn't six hex digits.</summary>
    internal static string? Color(string iracing)
    {
        ArgumentNullException.ThrowIfNull(iracing);
        string hex = iracing.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? iracing[2..] : iracing;
        return hex.Length is > 0 and <= 6 && int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)
            ? "#" + rgb.ToString("x6", CultureInfo.InvariantCulture)
            : null;
    }

    private static double? R(double? value, int digits) => value is { } v && double.IsFinite(v) ? Math.Round(v, digits) : null;

    /// <summary>The timeline as gzipped JSON, as it's kept and served.</summary>
    public static byte[] Gzip(PitWallDoc doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        using var bytes = new MemoryStream();
        using (var zip = new GZipStream(bytes, CompressionLevel.Optimal, leaveOpen: true))
        {
            JsonSerializer.Serialize(zip, doc, Json);
        }
        return bytes.ToArray();
    }
}
