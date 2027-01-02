using System.Text.Json;

namespace Soma;

/// <summary>What only his own car reports about a stop (12-10): fuel added, tyres changed, the repair
/// time, and the tread left on the tyres that came in. 12-20, the Glen: a tyre changed resets its odometer (iRacing's set
/// count stayed at 1 through two changes); tread is updated on reaching the box and held after (a drive-through has
/// none); optional repair done is what ran down in the box.</summary>
internal sealed class PlayerStopWatch
{
    private static readonly string[] Corners = ["LF", "RF", "LR", "RR"];

    private bool _open;
    private bool _onPitRoad;
    private double? _fuelIn;
    private readonly int[] _tyresIn = new int[4];
    private readonly double[] _odometerIn = new double[4];
    private readonly double?[] _wear = new double?[4];
    private readonly TreadStrips?[] _strips = new TreadStrips?[4];
    private double _repairS, _optRepairS, _optLeftS;

    /// <summary>An odometer this far under where it came in was reset: a new tyre, metres.</summary>
    private const double ResetM = 500;

    public void Update(JsonElement root, bool onPitRoad)
    {
        bool entering = onPitRoad && !_onPitRoad;
        _onPitRoad = onPitRoad;
        if (!onPitRoad)
        {
            return;
        }
        if (!_open || entering)
        {
            Open(root);
        }
        _repairS = Math.Max(_repairS, RawJson.Double(root, IrsdkVars.PitRepairLeft) ?? 0);
        double optional = RawJson.Double(root, IrsdkVars.PitOptRepairLeft) ?? 0;
        _optRepairS = Math.Max(_optRepairS, optional);
        if (!RawJson.Bool(root, IrsdkVars.PlayerCarInPitStall))
        {
            return; // tread and repairs are only real in the box
        }
        _optLeftS = optional > 0 ? optional : _optLeftS;
        for (int i = 0; i < Corners.Length; i++)
        {
            _wear[i] = Tread(root, Corners[i]) ?? _wear[i];
            _strips[i] = TreadStrips.Read(root, Corners[i]) ?? _strips[i];
        }
    }

    /// <summary>A visit to pit road starts here: what came in. Every visit reads afresh (C6, 12-21: a pre-race sit in the
    /// stall is no stop, and the first stop of the 12-15 race read against it, 18 L and odometers at 0).</summary>
    private void Open(JsonElement root)
    {
        _open = true;
        _fuelIn = RawJson.Double(root, IrsdkVars.FuelLevel);
        _repairS = _optRepairS = _optLeftS = 0;
        for (int i = 0; i < Corners.Length; i++)
        {
            _tyresIn[i] = RawJson.Int(root, Corners[i] + "TiresUsed") ?? 0;
            _odometerIn[i] = RawJson.Double(root, Corners[i] + "odometer") ?? 0;
            _wear[i] = null;
            _strips[i] = null;
        }
    }

    /// <summary>A tyre changed: iRacing's set count went up, or its odometer was reset.</summary>
    private bool Changed(JsonElement root, int i) =>
        (RawJson.Int(root, Corners[i] + "TiresUsed") ?? 0) > _tyresIn[i]
        || (RawJson.Double(root, Corners[i] + "odometer") is { } odometer && odometer < _odometerIn[i] - ResetM);

    /// <summary>The stop with his car's details, from the frame it left pit road.</summary>
    public StopRow Amend(StopRow stop, JsonElement root)
    {
        ArgumentNullException.ThrowIfNull(stop);
        if (!_open)
        {
            return stop;
        }
        _open = false;
        int changed = Enumerable.Range(0, Corners.Length).Count(i => Changed(root, i));
        double? fuelOut = RawJson.Double(root, IrsdkVars.FuelLevel);
        return stop with
        {
            FuelAddedL = fuelOut - _fuelIn is { } added ? Math.Max(0, added) : null,
            TyresChanged = changed,
            RepairS = _repairS,
            OptRepairS = _optRepairS,
            // Ran down in the box; the rest was left when he pulled away (12-20: iRacing zeroes it as he goes).
            OptRepairDoneS = _optRepairS > 0 ? _optRepairS - _optLeftS : null,
            WearLf = _wear[0], WearRf = _wear[1], WearLr = _wear[2], WearRr = _wear[3],
            Strips = _strips.Any(s => s is not null) ? [.. _strips] : [],
        };
    }

    /// <summary>Tread left, % (iRacing gives 0..1 per strip): the mean of the three strips.</summary>
    internal static double? Tread(JsonElement root, string corner) =>
        RawJson.Double(root, corner + "wearL") is { } l && RawJson.Double(root, corner + "wearM") is { } m
            && RawJson.Double(root, corner + "wearR") is { } r
            ? (l + m + r) / 3 * 100 : null;
}

/// <summary>A session's conditions and his fuel, start to end, and the grid at the green.</summary>
internal sealed class SessionConditions
{
    /// <summary>Temperatures while he was in the car, null if he never was (12-25): before that iRacing sends the air's plus a
    /// fixed amount until the track has loaded (32.7 °C at Road America, 12-24, on a 26 °C track), and now and then an empty frame.</summary>
    public double? AirTempStartC { get; private set; }
    public double? TrackTempStartC { get; private set; }
    public double? TrackTempEndC { get; private set; }
    public int WetnessMax { get; private set; }
    public bool DeclaredWet { get; private set; }
    public double? FuelStartL { get; private set; }
    public double? FuelEndL { get; private set; }

    /// <summary>His incident count at the session's last reading (12-26), null if he was never in the car: iRacing's results
    /// keep it at 0 until they're posted.</summary>
    public int? IncidentsEnd => _drove ? _incidents : null;

    private bool _drove;
    private int? _incidents;

    /// <summary>His tread at the session's last reading, % (LF, RF, LR, RR): iRacing updates it in the box and when the car
    /// leaves the track, so after the flag it's the set as it finished (12-23, his: "do we not have the tire wear data from end
    /// of race?"; Ricard 12-22, read at 5912 s, after the flag).</summary>
    public double?[] TreadEnd { get; } = new double?[4];

    /// <summary>The same reading by strip (builder 12).</summary>
    public TreadStrips?[] TreadEndStrips { get; } = new TreadStrips?[4];

    private static readonly string[] Corners = ["LF", "RF", "LR", "RR"];

    /// <summary>Overall position per car at the first racing frame (races only); empty before.</summary>
    public Dictionary<int, int> Grid { get; } = [];

    public void Update(JsonElement root, bool isRace)
    {
        bool inCar = RawJson.Bool(root, IrsdkVars.IsOnTrack);
        if (inCar && RawJson.Double(root, IrsdkVars.TrackTempCrew) is { } track)
        {
            AirTempStartC ??= RawJson.Double(root, IrsdkVars.AirTemp);
            TrackTempStartC ??= track;
            TrackTempEndC = track;
        }
        WetnessMax = Math.Max(WetnessMax, RawJson.Int(root, IrsdkVars.TrackWetness) ?? 0);
        DeclaredWet |= RawJson.Bool(root, IrsdkVars.WeatherDeclaredWet);
        for (int i = 0; i < Corners.Length; i++)
        {
            TreadEnd[i] = PlayerStopWatch.Tread(root, Corners[i]) ?? TreadEnd[i];
            TreadEndStrips[i] = TreadStrips.Read(root, Corners[i]) ?? TreadEndStrips[i];
        }
        _drove |= inCar;
        _incidents = MyIncidents(root) ?? _incidents;
        if (inCar && RawJson.Double(root, IrsdkVars.FuelLevel) is > 0 and { } fuel)
        {
            FuelStartL ??= fuel;
            FuelEndL = fuel;
        }
        if (isRace && Grid.Count == 0 && RawJson.Int(root, IrsdkVars.SessionState) == (int)SessionState.Racing)
        {
            ReadGrid(root);
        }
    }

    private void ReadGrid(JsonElement root)
    {
        int cars = Math.Min(RawJson.Length(root, IrsdkVars.CarIdxPosition), IrsdkVars.CarSlots);
        for (int idx = 0; idx < cars; idx++)
        {
            if (RawJson.IntAt(root, IrsdkVars.CarIdxPosition, idx) is > 0 and { } position)
            {
                Grid[idx] = position;
            }
        }
    }

    /// <summary>His incident count this frame; null when iRacing sends none (or -1).</summary>
    public static int? MyIncidents(JsonElement root) =>
        RawJson.Int(root, IrsdkVars.PlayerCarMyIncidentCount) is >= 0 and { } count ? count : null;

    public static LapExtras Extras(JsonElement root, bool mine, int? incidents, IReadOnlyList<int> wetCompounds) => new(
        mine ? RawJson.Double(root, IrsdkVars.FuelLevel) : null, mine ? incidents : null,
        RawJson.Double(root, IrsdkVars.TrackTempCrew), RawJson.Double(root, IrsdkVars.AirTemp),
        RawJson.Int(root, IrsdkVars.TrackWetness) ?? 0, RawJson.Double(root, IrsdkVars.Precipitation),
        mine && RawJson.Int(root, IrsdkVars.PlayerTireCompound) is >= 0 and { } compound ? wetCompounds.Contains(compound) : null);
}
