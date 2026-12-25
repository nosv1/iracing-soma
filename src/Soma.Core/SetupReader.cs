using System.Globalization;
using System.Text.Json;

namespace Soma;

/// <summary>What he drove in one session: the garage setup, the in-car settings as he last had them, and the weather.</summary>
internal sealed record SetupDrive(CarSetup Setup, IReadOnlyList<SetupValue> InCar, IReadOnlyList<SetupValue> Weather);

/// <summary>
/// Reads the setup he drove from a recording (12-24). The session YAML has the whole garage sheet, but it only hears of an
/// in-car change once he's out of the car (Road America 12-24: 53 % on the sheet, 51 % in the car), so brake bias, ABS and
/// the rest come from the frames. A session with two setups gives the last one he drove.
/// </summary>
internal static class SetupReader
{
    /// <summary>A frame a second is read whole; the rest only for their tick (a full race is about 700 MB of frames).</summary>
    private const int TicksBetweenReads = 60;

    /// <summary>Rule 2: frames in one recording (10 a second: 24 hours is under 900,000).</summary>
    private const int MaxFrames = 2_000_000;

    private const double KmhPerMs = 3.6;

    /// <summary>The settings he can change while driving, in the page's words; a car without one doesn't have the var.</summary>
    private static readonly (string Var, string Name, string Unit)[] InCarVars =
    [
        (IrsdkVars.DcBrakeBias, "Brake bias", " %"), (IrsdkVars.DcAbs, "ABS", ""),
        (IrsdkVars.DcTractionControl, "Traction control", ""), (IrsdkVars.DcTractionControl2, "Traction control 2", ""),
        (IrsdkVars.DcAntiRollFront, "Front anti-roll bar", ""), (IrsdkVars.DcAntiRollRear, "Rear anti-roll bar", ""),
        (IrsdkVars.DcWeightJackerRight, "Weight jacker", ""), (IrsdkVars.DcDiffEntry, "Diff, entry", ""),
        (IrsdkVars.DcDiffMiddle, "Diff, middle", ""), (IrsdkVars.DcDiffExit, "Diff, exit", ""),
        (IrsdkVars.DcThrottleShape, "Throttle shape", ""), (IrsdkVars.DcFuelMixture, "Fuel mixture", ""),
    ];

    /// <summary>Null when he didn't drive in that session, or the recording has no setup for it.</summary>
    public static SetupDrive? Read(string recordingDir, long subSessionId, int sessionNum)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingDir);
        ArgumentOutOfRangeException.ThrowIfNegative(sessionNum);
        using var yamlFiles = new YamlFiles(recordingDir);
        Dictionary<int, string> pending = yamlFiles.ReadIndex();
        using StreamReader reader = RecordingFiles.OpenFrames(recordingDir);
        var seen = new Seen();
        bool haveYaml = false, thisEvent = false;
        CarSetup? setup = null;
        int lastRead = int.MinValue;
        for (int i = 0; i < MaxFrames && reader.ReadLine() is { } line; i++)
        {
            int tick = TickOf(line);
            if (RecordingLoader.NewYamlFile(tick, pending, haveYaml) is { } fileName)
            {
                string yaml = yamlFiles.Read(fileName);
                haveYaml = true;
                thisEvent = SubSessionOf(yaml) == subSessionId;
                setup = thisEvent ? CarSetup.Parse(yaml) ?? setup : null;
            }
            // A tick that goes back is another event in the same recording.
            if (setup is null || !thisEvent || (tick >= lastRead && tick - (long)lastRead < TicksBetweenReads))
            {
                continue;
            }
            lastRead = tick;
            if (RecordingLoader.Parse(line, live: true) is not { } frame)
            {
                break; // the last line of a recording still being written
            }
            using (frame)
            {
                seen.Take(frame.RootElement, sessionNum, setup);
            }
        }
        return seen.Drive();
    }

    /// <summary>The event a session YAML is from; 0 for a test drive, which has no server.</summary>
    public static long SubSessionOf(string yaml) =>
        long.TryParse(SessionInfoYaml.ScalarOf(yaml, IrsdkVars.SubSessionId), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;

    /// <summary>A frame's tick without reading the frame; 0, as iRacing's empty frames have, when it isn't there.</summary>
    private static int TickOf(string line)
    {
        const string Key = $"\"{IrsdkVars.SessionTick}\":";
        int at = line.IndexOf(Key, StringComparison.Ordinal);
        if (at < 0)
        {
            return 0;
        }
        ReadOnlySpan<char> rest = line.AsSpan(at + Key.Length).TrimStart();
        int end = rest.IndexOfAnyExceptInRange('0', '9');
        return int.TryParse(end < 0 ? rest : rest[..end], NumberStyles.None, CultureInfo.InvariantCulture, out int tick) ? tick : 0;
    }

    /// <summary>What the frames of one session add up to.</summary>
    private sealed class Seen
    {
        private readonly Span _track = new(), _air = new(), _wind = new();
        private CarSetup? _setup;
        private List<SetupValue> _inCar = [];

        public void Take(JsonElement frame, int sessionNum, CarSetup setup)
        {
            if (RawJson.Int(frame, IrsdkVars.SessionNum) != sessionNum || !RawJson.Bool(frame, IrsdkVars.IsOnTrack))
            {
                return;
            }
            _setup = setup;
            _inCar = InCar(frame);
            _track.Add(RawJson.Double(frame, IrsdkVars.TrackTempCrew));
            _air.Add(RawJson.Double(frame, IrsdkVars.AirTemp));
            _wind.Add(RawJson.Double(frame, IrsdkVars.WindVel) * KmhPerMs);
        }

        private static List<SetupValue> InCar(JsonElement frame)
        {
            var values = new List<SetupValue>(InCarVars.Length);
            foreach ((string var, string name, string unit) in InCarVars)
            {
                // A car whose bias isn't set from the cockpit says 0 (the ARCA car, the trucks).
                if (RawJson.Double(frame, var) is { } v && !(var == IrsdkVars.DcBrakeBias && v == 0))
                {
                    values.Add(new SetupValue("", name, v.ToString("0.#", CultureInfo.InvariantCulture) + unit));
                }
            }
            return values;
        }

        public SetupDrive? Drive() => _setup is null ? null : new SetupDrive(_setup, _inCar,
            [new("", "Track", _track.Text("°C")), new("", "Air", _air.Text("°C")), new("", "Wind", _wind.Text("km/h"))]);
    }

    /// <summary>The lowest and highest of a reading.</summary>
    private sealed class Span
    {
        private double _low = double.PositiveInfinity, _high = double.NegativeInfinity;

        public void Add(double? value)
        {
            if (value is { } v && double.IsFinite(v))
            {
                _low = Math.Min(_low, v);
                _high = Math.Max(_high, v);
            }
        }

        public string Text(string unit)
        {
            if (_low > _high)
            {
                return "–";
            }
            string low = _low.ToString("0", CultureInfo.InvariantCulture), high = _high.ToString("0", CultureInfo.InvariantCulture);
            return low == high ? $"{low} {unit}" : $"{low} to {high} {unit}";
        }
    }
}
