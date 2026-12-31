using System.Text.Json;

namespace Soma;

/// <summary>Reads one recorded frame (a JSON object of telemetry vars).</summary>
internal static class FrameJson
{
    public static int ReadTick(JsonElement root) => ReadInt(root, IrsdkVars.SessionTick, -1);

    public static Frame Read(JsonElement root, SessionInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        int tick = ReadTick(root);
        int[] positions = ReadIntArray(root, IrsdkVars.CarIdxPosition, tick);
        int[] lapsCompleted = ReadIntArray(root, IrsdkVars.CarIdxLapCompleted, tick);
        double[] lapDist = ReadDoubleArray(root, IrsdkVars.CarIdxLapDistPct, tick);
        int[] surfaces = ReadIntArray(root, IrsdkVars.CarIdxTrackSurface, tick);
        if (positions.Length != lapsCompleted.Length
            || positions.Length != lapDist.Length
            || positions.Length != surfaces.Length)
        {
            throw new CorruptRecordingException($"tick {tick}: CarIdx arrays differ in length");
        }

        return WithInputs(root, new Frame
        {
            SessionTick = tick,
            SessionTime = ReadDouble(root, IrsdkVars.SessionTime, tick),
            SessionNum = ReadInt(root, IrsdkVars.SessionNum, tick),
            SessionUniqueId = ReadInt(root, IrsdkVars.SessionUniqueId, tick),
            // A bitfield: iRacing's int32 may arrive negative when the top bit (start_go) is set.
            SessionFlags = unchecked((uint)Required(root, IrsdkVars.SessionFlags, tick).GetInt64()),
            PlayerCarIdx = ReadInt(root, IrsdkVars.PlayerCarIdx, tick),
            SessionTimeTotal = ReadDouble(root, IrsdkVars.SessionTimeTotal, tick),
            SessionTimeRemain = ReadDouble(root, IrsdkVars.SessionTimeRemain, tick),
            SessionLapsRemainEx = ReadInt(root, IrsdkVars.SessionLapsRemainEx, tick),
            CarIdxPosition = positions,
            CarIdxLapCompleted = lapsCompleted,
            CarIdxLapDistPct = lapDist,
            CarIdxTrackSurface = surfaces,
            CarIdxOnPitRoad = ReadOptionalBoolArray(root, IrsdkVars.CarIdxOnPitRoad, tick),
            CarIdxEstTime = ReadOptionalDoubleArray(root, IrsdkVars.CarIdxEstTime, tick),
            CarIdxSessionFlags = [.. ReadOptionalDoubleArray(root, IrsdkVars.CarIdxSessionFlags, tick).Select(FlagBits)],
            CarLeftRight = ReadInt(root, IrsdkVars.CarLeftRight, tick),
            YawRateRadS = root.TryGetProperty(IrsdkVars.YawRate, out _) ? ReadOptionalDouble(root, IrsdkVars.YawRate) : double.NaN,
            Brake = ReadOptionalDouble(root, IrsdkVars.Brake),
            Throttle = ReadOptionalDouble(root, IrsdkVars.Throttle),
            SpeedMs = ReadOptionalDouble(root, IrsdkVars.Speed),
            IsOnTrack = Required(root, IrsdkVars.IsOnTrack, tick).GetBoolean(),
            SessionState = (SessionState)ReadOptionalInt(root, IrsdkVars.SessionState, (int)SessionState.Invalid),
            PlayerIncidents = ReadOptionalInt(root, IrsdkVars.PlayerCarMyIncidentCount, -1),
            PlayerLastLapS = root.TryGetProperty(IrsdkVars.LapLastLapTime, out _) ? ReadOptionalDouble(root, IrsdkVars.LapLastLapTime) : null,
            TrackWetness = ReadOptionalInt(root, IrsdkVars.TrackWetness, 0),
            Precipitation = root.TryGetProperty(IrsdkVars.Precipitation, out _) ? ReadOptionalDouble(root, IrsdkVars.Precipitation) : -1,
            Weather = WeatherReader.SampleOf(root),
            PlayerTireCompound = ReadOptionalInt(root, IrsdkVars.PlayerTireCompound, -1),
            InPitStall = root.TryGetProperty(IrsdkVars.PlayerCarInPitStall, out JsonElement stall) && stall.ValueKind == JsonValueKind.True,
            PitStopActive = root.TryGetProperty(IrsdkVars.PitstopActive, out JsonElement active) && active.ValueKind == JsonValueKind.True,
            PitServiceStatus = ReadOptionalInt(root, IrsdkVars.PlayerCarPitSvStatus, 0),
            PitRepairLeftS = ReadOptionalDouble(root, IrsdkVars.PitRepairLeft),
            PitOptRepairLeftS = ReadOptionalDouble(root, IrsdkVars.PitOptRepairLeft),
            PitService = (PitService)unchecked((uint)ReadOptionalInt(root, IrsdkVars.PitSvFlags, 0)),
            PitFuelL = ReadOptionalDouble(root, IrsdkVars.PitSvFuel),
            FuelLevelL = root.TryGetProperty(IrsdkVars.FuelLevel, out _) ? ReadOptionalDouble(root, IrsdkVars.FuelLevel) : -1,
            TireSetLimit = ReadOptionalInt(root, IrsdkVars.PlayerCarDryTireSetLimit, 0),
            TireSetsAvailable = ReadOptionalInt(root, IrsdkVars.TireSetsAvailable, 0),
            TireSetsUsed = ReadOptionalInt(root, IrsdkVars.TireSetsUsed, 0),
            PitsOpen = !root.TryGetProperty(IrsdkVars.PitsOpen, out JsonElement pitsOpen) || pitsOpen.ValueKind != JsonValueKind.False,
            Info = info,
        });
    }

    /// <summary>His wheel, gear and ABS (the pit wall's inputs, 12-30); NaN and null where the recording lacks them.</summary>
    private static Frame WithInputs(JsonElement root, Frame frame) => frame with
    {
        SteeringRad = root.TryGetProperty(IrsdkVars.SteeringWheelAngle, out _) ? ReadOptionalDouble(root, IrsdkVars.SteeringWheelAngle) : double.NaN,
        SteeringMaxRad = root.TryGetProperty(IrsdkVars.SteeringWheelAngleMax, out _) ? ReadOptionalDouble(root, IrsdkVars.SteeringWheelAngleMax) : double.NaN,
        Gear = root.TryGetProperty(IrsdkVars.Gear, out JsonElement gear) && gear.ValueKind == JsonValueKind.Number ? gear.GetInt32() : null,
        AbsActive = root.TryGetProperty(IrsdkVars.BrakeAbsActive, out JsonElement abs) && abs.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? abs.ValueKind == JsonValueKind.True : null,
    };

    private static JsonElement Required(JsonElement root, string name, int tick)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out JsonElement value))
        {
            throw new CorruptRecordingException($"frame at tick {tick} lacks {name}");
        }
        return value;
    }

    /// <summary>A var older trimmed fixtures may lack: <paramref name="missing"/> when absent.</summary>
    private static int ReadOptionalInt(JsonElement root, string name, int missing) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : missing;

    /// <summary>A number older trimmed fixtures may lack: 0 when absent.</summary>
    private static double ReadOptionalDouble(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : 0;

    private static int ReadInt(JsonElement root, string name, int tick) =>
        Required(root, name, tick).GetInt32();

    private static double ReadDouble(JsonElement root, string name, int tick) =>
        Required(root, name, tick).GetDouble();

    private static int[] ReadIntArray(JsonElement root, string name, int tick)
    {
        JsonElement array = Required(root, name, tick);
        int length = array.GetArrayLength();
        if (length > IrsdkVars.CarSlots)
        {
            throw new CorruptRecordingException($"tick {tick}: {name} has {length} slots");
        }
        int[] values = new int[length];
        for (int i = 0; i < length; i++)
        {
            values[i] = array[i].GetInt32();
        }
        return values;
    }

    /// <summary>Empty when the recording predates the var (not an error: added 12-08).</summary>
    private static double[] ReadOptionalDoubleArray(JsonElement root, string name, int tick)
    {
        if (!root.TryGetProperty(name, out JsonElement array))
        {
            return [];
        }
        int length = array.GetArrayLength();
        if (length > IrsdkVars.CarSlots)
        {
            throw new CorruptRecordingException($"tick {tick}: {name} has {length} slots");
        }
        double[] values = new double[length];
        for (int i = 0; i < length; i++)
        {
            values[i] = array[i].GetDouble();
        }
        return values;
    }

    /// <summary>A bit field read as a number; anything outside 32 bits is no flags.</summary>
    private static uint FlagBits(double value) => value is >= 0 and <= uint.MaxValue ? (uint)value : 0;

    private static bool[] ReadOptionalBoolArray(JsonElement root, string name, int tick)
    {
        if (!root.TryGetProperty(name, out JsonElement array))
        {
            return [];
        }
        int length = array.GetArrayLength();
        if (length > IrsdkVars.CarSlots)
        {
            throw new CorruptRecordingException($"tick {tick}: {name} has {length} slots");
        }
        bool[] values = new bool[length];
        for (int i = 0; i < length; i++)
        {
            values[i] = array[i].GetBoolean();
        }
        return values;
    }

    private static double[] ReadDoubleArray(JsonElement root, string name, int tick)
    {
        JsonElement array = Required(root, name, tick);
        int length = array.GetArrayLength();
        if (length > IrsdkVars.CarSlots)
        {
            throw new CorruptRecordingException($"tick {tick}: {name} has {length} slots");
        }
        double[] values = new double[length];
        for (int i = 0; i < length; i++)
        {
            values[i] = array[i].GetDouble();
        }
        return values;
    }
}
