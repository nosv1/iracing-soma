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
        var seen = new Seen();
        CarSetup? setup = null;
        SessionFrames.Read(recordingDir, subSessionId, sessionNum, yaml => setup = CarSetup.Parse(yaml) ?? setup, frame =>
        {
            if (setup is not null)
            {
                seen.Take(frame, setup);
            }
        });
        return seen.Drive();
    }

    /// <summary>What the frames of one session add up to.</summary>
    private sealed class Seen
    {
        private readonly Span _track = new(), _air = new(), _wind = new();
        private CarSetup? _setup;
        private List<SetupValue> _inCar = [];

        public void Take(JsonElement frame, CarSetup setup)
        {
            _setup = setup;
            _inCar = InCar(frame);
            _track.Add(RawJson.Double(frame, IrsdkVars.TrackTempCrew));
            _air.Add(RawJson.Double(frame, IrsdkVars.AirTemp));
            _wind.Add(RawJson.Double(frame, IrsdkVars.WindVel) * SessionWeather.KmhPerMs);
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
