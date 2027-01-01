using IRSDKSharper;

namespace Soma.App;

/// <summary>iRacing's shared memory, 60 Hz, as <see cref="Frame"/>s. IRSDKSharper waits
/// for the sim and reconnects on its own.</summary>
internal sealed class LiveSource : IDisposable
{
    private readonly IRacingSdk _sdk = new();
    private readonly Action<Frame> _onFrame;
    private readonly Action<string> _say;
    private readonly Recorder? _recorder;
    private int _recorderErrors;
    private volatile bool _stopping;
    private SessionInfo? _info; // written on session-info updates, read every frame: Volatile.Read/Write

    public LiveSource(Action<Frame> onFrame, Action<string> say, Recorder? recorder)
    {
        _recorder = recorder;
        _onFrame = onFrame ?? throw new ArgumentNullException(nameof(onFrame));
        _say = say ?? throw new ArgumentNullException(nameof(say));
        _sdk.UpdateInterval = 1; // every frame: the spotter can't wait
        _sdk.OnConnected += () => { Log.Info("connected to iRacing"); _recorder?.Connected(); _say(CountdownPhrases.Connected); };
        _sdk.OnDisconnected += OnDisconnected;
        _sdk.OnException += e => Log.Error("iRacing SDK", e);
        _sdk.OnSessionInfo += OnSessionInfo;
        _sdk.OnTelemetryData += OnTelemetryData;
    }

    public bool IsConnected => _sdk.IsConnected;

    public void Start() => _sdk.Start();

    public void Dispose()
    {
        _stopping = true;
        _sdk.Stop();
    }

    /// <summary>Out of the session: the recording ends now, not when Soma closes (12-16, his). Not while stopping: the
    /// recorder finishes its own file then.</summary>
    private void OnDisconnected()
    {
        Log.Info("iRacing disconnected");
        Volatile.Write(ref _info, null);
        if (!_stopping)
        {
            _recorder?.End();
        }
    }

    private void OnSessionInfo()
    {
        try
        {
            Volatile.Write(ref _info, SessionInfoYaml.Parse(_sdk.Data.SessionInfoYaml));
        }
        catch (Exception e) when (e is CorruptRecordingException or YamlDotNet.Core.YamlException)
        {
            Log.Error("session YAML not read; keeping the previous one", e);
        }
    }

    private void OnTelemetryData()
    {
        try
        {
            _recorder?.OnTick(_sdk.Data);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (_recorderErrors++ == 0)
            {
                Log.Error("recorder failed; Soma keeps running without it", e);
            }
        }
        if (Volatile.Read(ref _info) is not { } info)
        {
            return; // no session YAML yet
        }
        _onFrame(ReadFrame(info));
    }

    private Frame ReadFrame(SessionInfo info)
    {
        IRacingSdkData data = _sdk.Data;
        return new Frame
        {
            SessionTick = data.GetInt(IrsdkVars.SessionTick),
            SessionTime = data.GetDouble(IrsdkVars.SessionTime),
            SessionNum = data.GetInt(IrsdkVars.SessionNum),
            SessionUniqueId = data.GetInt(IrsdkVars.SessionUniqueId),
            SessionFlags = data.GetBitField(IrsdkVars.SessionFlags),
            PlayerCarIdx = data.GetInt(IrsdkVars.PlayerCarIdx),
            SessionTimeTotal = data.GetDouble(IrsdkVars.SessionTimeTotal),
            SessionTimeRemain = data.GetDouble(IrsdkVars.SessionTimeRemain),
            SessionLapsRemainEx = data.GetInt(IrsdkVars.SessionLapsRemainEx),
            CarIdxPosition = IntArray(data, IrsdkVars.CarIdxPosition),
            CarIdxLapCompleted = IntArray(data, IrsdkVars.CarIdxLapCompleted),
            CarIdxLapDistPct = FloatArray(data, IrsdkVars.CarIdxLapDistPct),
            CarIdxTrackSurface = IntArray(data, IrsdkVars.CarIdxTrackSurface),
            CarIdxOnPitRoad = BoolArray(data, IrsdkVars.CarIdxOnPitRoad),
            CarIdxEstTime = FloatArray(data, IrsdkVars.CarIdxEstTime),
            CarIdxSessionFlags = BitFieldArray(data, IrsdkVars.CarIdxSessionFlags),
            CarLeftRight = data.GetInt(IrsdkVars.CarLeftRight),
            YawRateRadS = data.GetFloat(IrsdkVars.YawRate),
            Brake = data.GetFloat(IrsdkVars.Brake),
            Throttle = data.GetFloat(IrsdkVars.Throttle),
            SpeedMs = data.GetFloat(IrsdkVars.Speed),
            SteeringRad = Has(data, IrsdkVars.SteeringWheelAngle) ? data.GetFloat(IrsdkVars.SteeringWheelAngle) : double.NaN,
            SteeringMaxRad = Has(data, IrsdkVars.SteeringWheelAngleMax) ? data.GetFloat(IrsdkVars.SteeringWheelAngleMax) : double.NaN,
            Gear = Has(data, IrsdkVars.Gear) ? data.GetInt(IrsdkVars.Gear) : null,
            AbsActive = Has(data, IrsdkVars.BrakeAbsActive) ? data.GetBool(IrsdkVars.BrakeAbsActive) : null,
            IsOnTrack = data.GetBool(IrsdkVars.IsOnTrack),
            SessionState = (SessionState)data.GetInt(IrsdkVars.SessionState),
            PlayerIncidents = data.GetInt(IrsdkVars.PlayerCarMyIncidentCount),
            PlayerLastLapS = data.GetFloat(IrsdkVars.LapLastLapTime),
            TrackWetness = data.GetInt(IrsdkVars.TrackWetness),
            Precipitation = data.GetFloat(IrsdkVars.Precipitation),
            Weather = new WeatherSample(data.GetInt(IrsdkVars.Lap), data.GetFloat(IrsdkVars.LapDistPct), Rolling: false,
                data.GetFloat(IrsdkVars.YawNorth), data.GetFloat(IrsdkVars.WindDir), data.GetFloat(IrsdkVars.WindVel) * SessionWeather.KmhPerMs,
                data.GetFloat(IrsdkVars.TrackTempCrew), data.GetFloat(IrsdkVars.AirTemp), data.GetInt(IrsdkVars.Skies),
                data.GetFloat(IrsdkVars.RelativeHumidity) * 100, data.GetFloat(IrsdkVars.Precipitation)),
            PlayerTireCompound = data.GetInt(IrsdkVars.PlayerTireCompound),
            InPitStall = data.GetBool(IrsdkVars.PlayerCarInPitStall),
            PitStopActive = data.GetBool(IrsdkVars.PitstopActive),
            PitServiceStatus = data.GetInt(IrsdkVars.PlayerCarPitSvStatus),
            PitRepairLeftS = data.GetFloat(IrsdkVars.PitRepairLeft),
            PitOptRepairLeftS = data.GetFloat(IrsdkVars.PitOptRepairLeft),
            PitService = (PitService)data.GetBitField(IrsdkVars.PitSvFlags),
            PitFuelL = data.GetFloat(IrsdkVars.PitSvFuel),
            FuelLevelL = data.GetFloat(IrsdkVars.FuelLevel),
            PitsOpen = data.GetBool(IrsdkVars.PitsOpen),
            TireSetLimit = data.GetInt(IrsdkVars.PlayerCarDryTireSetLimit),
            TireSetsAvailable = data.GetInt(IrsdkVars.TireSetsAvailable),
            TireSetsUsed = data.GetInt(IrsdkVars.TireSetsUsed),
            Info = info,
        };
    }

    /// <summary>iRacing sends this var (the inputs read by name; every car has them today, said in case one doesn't).</summary>
    private static bool Has(IRacingSdkData data, string name) => data.TelemetryDataProperties.ContainsKey(name);

    private static int SlotCount(IRacingSdkData data, string name) =>
        Math.Min(data.TelemetryDataProperties[name].Count, IrsdkVars.CarSlots);

    private static int[] IntArray(IRacingSdkData data, string name)
    {
        int[] values = new int[SlotCount(data, name)];
        data.GetIntArray(name, values, 0, values.Length);
        return values;
    }

    private static bool[] BoolArray(IRacingSdkData data, string name)
    {
        bool[] values = new bool[SlotCount(data, name)];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = data.GetBool(name, i);
        }
        return values;
    }

    private static uint[] BitFieldArray(IRacingSdkData data, string name)
    {
        uint[] values = new uint[SlotCount(data, name)];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = data.GetBitField(name, i);
        }
        return values;
    }

    private static double[] FloatArray(IRacingSdkData data, string name)
    {
        float[] values = new float[SlotCount(data, name)];
        data.GetFloatArray(name, values, 0, values.Length);
        return Array.ConvertAll(values, v => (double)v);
    }
}
