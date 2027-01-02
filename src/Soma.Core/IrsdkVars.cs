namespace Soma;

/// <summary>iRacing telemetry and session-info names Soma reads. One place, so a
/// fixture trim knows which vars to keep.</summary>
internal static class IrsdkVars
{
    // Telemetry
    public const string SessionTick = "SessionTick";
    public const string SessionTime = "SessionTime";
    public const string SessionNum = "SessionNum";
    public const string SessionUniqueId = "SessionUniqueID";
    public const string SessionFlags = "SessionFlags";
    public const string PlayerCarIdx = "PlayerCarIdx";
    public const string SessionTimeTotal = "SessionTimeTotal";
    public const string SessionTimeRemain = "SessionTimeRemain";
    public const string SessionLapsRemainEx = "SessionLapsRemainEx";
    public const string CarIdxPosition = "CarIdxPosition";
    public const string CarIdxLapCompleted = "CarIdxLapCompleted";
    public const string CarIdxLapDistPct = "CarIdxLapDistPct";
    public const string CarIdxTrackSurface = "CarIdxTrackSurface";
    public const string CarIdxOnPitRoad = "CarIdxOnPitRoad";
    public const string CarIdxEstTime = "CarIdxEstTime";
    public const string CarIdxSessionFlags = "CarIdxSessionFlags";
    public const string CarIdxLastLapTime = "CarIdxLastLapTime";
    public const string CarLeftRight = "CarLeftRight";
    public const string IsOnTrack = "IsOnTrack";
    public const string SessionState = "SessionState";
    public const string PlayerCarMyIncidentCount = "PlayerCarMyIncidentCount";
    public const string LapLastLapTime = "LapLastLapTime";
    public const string TrackWetness = "TrackWetness";
    public const string Precipitation = "Precipitation";
    public const string WeatherDeclaredWet = "WeatherDeclaredWet";
    public const string PlayerTireCompound = "PlayerTireCompound";
    public const string PlayerCarInPitStall = "PlayerCarInPitStall";
    /// <summary>The crew has him: from halting in his box to the end of the service, or of a penalty's hold.</summary>
    public const string PitstopActive = "PitstopActive";
    /// <summary>irsdk_PitSvStatus: 0 none, 1 in progress, 2 complete, 100 and up a parking error.</summary>
    public const string PlayerCarPitSvStatus = "PlayerCarPitSvStatus";
    public const string YawRate = "YawRate";
    public const string Brake = "Brake";
    public const string Throttle = "Throttle";
    public const string Speed = "Speed";
    /// <summary>The pit wall's inputs (12-30): radians, + = left; the lock; the gear; the ABS working.</summary>
    public const string SteeringWheelAngle = "SteeringWheelAngle";
    public const string SteeringWheelAngleMax = "SteeringWheelAngleMax";
    public const string Gear = "Gear";
    public const string BrakeAbsActive = "BrakeABSactive";
    public const string PitRepairLeft = "PitRepairLeft";
    public const string PitOptRepairLeft = "PitOptRepairLeft";
    /// <summary>irsdk_PitSvFlags: the services ticked for the next stop.</summary>
    public const string PitSvFlags = "PitSvFlags";
    /// <summary>Litres in the tank.</summary>
    public const string FuelLevel = "FuelLevel";
    /// <summary>True if pit stops are allowed (closed early in a caution).</summary>
    public const string PitsOpen = "PitsOpen";
    /// <summary>Dry tyre sets allowed (0 = no limit), sets left in the pit, sets used (the start counts).</summary>
    public const string PlayerCarDryTireSetLimit = "PlayerCarDryTireSetLimit";
    public const string TireSetsAvailable = "TireSetsAvailable";
    public const string TireSetsUsed = "TireSetsUsed";
    public const string DriverCarFuelMaxLtr = "DriverCarFuelMaxLtr";
    public const string DriverCarMaxFuelPct = "DriverCarMaxFuelPct";
    /// <summary>Fuel to add at the next stop (litres, kWh for electric cars).</summary>
    public const string PitSvFuel = "PitSvFuel";

    // What he can change while driving (12-24, the Setups tab); a car without one lacks the var
    public const string DcBrakeBias = "dcBrakeBias";
    public const string DcAbs = "dcABS";
    public const string DcTractionControl = "dcTractionControl";
    public const string DcTractionControl2 = "dcTractionControl2";
    public const string DcAntiRollFront = "dcAntiRollFront";
    public const string DcAntiRollRear = "dcAntiRollRear";
    public const string DcWeightJackerRight = "dcWeightJackerRight";
    public const string DcDiffEntry = "dcDiffEntry";
    public const string DcDiffMiddle = "dcDiffMiddle";
    public const string DcDiffExit = "dcDiffExit";
    public const string DcThrottleShape = "dcThrottleShape";
    public const string DcFuelMixture = "dcFuelMixture";
    public const string TrackTempCrew = "TrackTempCrew";
    public const string AirTemp = "AirTemp";
    public const string WindVel = "WindVel";
    public const string WindDir = "WindDir";
    public const string Skies = "Skies";
    public const string RelativeHumidity = "RelativeHumidity";
    public const string YawNorth = "YawNorth";
    public const string Lap = "Lap";
    public const string LapDistPct = "LapDistPct";
    public const string OnPitRoad = "OnPitRoad";

    // Session info (YAML)
    public const string WeekendInfo = "WeekendInfo";
    public const string SessionId = "SessionID";
    public const string SubSessionId = "SubSessionID";
    public const string TrackId = "TrackID";
    public const string CarIsPaceCar = "CarIsPaceCar";
    public const string TrackDisplayName = "TrackDisplayName";
    public const string TrackConfigName = "TrackConfigName";
    public const string TrackLength = "TrackLength";
    public const string Category = "Category";
    public const string TrackType = "TrackType";
    public const string EventType = "EventType";
    public const string SessionInfo = "SessionInfo";
    public const string Sessions = "Sessions";
    public const string SessionType = "SessionType";
    public const string SessionLaps = "SessionLaps";
    public const string DriverInfo = "DriverInfo";
    public const string Drivers = "Drivers";
    public const string CarIdx = "CarIdx";
    public const string UserName = "UserName";
    public const string UserId = "UserID";
    public const string IRating = "IRating";
    public const string LicString = "LicString";
    public const string TrackNumTurns = "TrackNumTurns";
    public const string Official = "Official";
    public const string CarClassId = "CarClassID";
    public const string IsSpectator = "IsSpectator";
    public const string DriverCarIdx = "DriverCarIdx";
    public const string DriverSetupName = "DriverSetupName";
    public const string IsFixedSetup = "IsFixedSetup";
    public const string SeriesId = "SeriesID";
    public const string WeekendOptions = "WeekendOptions";
    public const string DriverTires = "DriverTires";
    public const string DriverCarEstLapTime = "DriverCarEstLapTime";
    /// <summary>His pit stall, as a fraction of the lap (same scale as CarIdxLapDistPct).</summary>
    public const string DriverPitTrkPct = "DriverPitTrkPct";
    /// <summary>"60.00 kph".</summary>
    public const string TrackPitSpeedLimit = "TrackPitSpeedLimit";
    public const string TireIndex = "TireIndex";
    public const string TireCompoundType = "TireCompoundType";
    public const string IncidentLimit = "IncidentLimit";
    public const string IncidentWarningInitialLimit = "IncidentWarningInitialLimit";
    public const string IncidentWarningSubsequentLimit = "IncidentWarningSubsequentLimit";
    public const string ResultsPositions = "ResultsPositions";
    public const string QualifyResultsInfo = "QualifyResultsInfo";
    public const string Results = "Results";
    public const string Position = "Position";
    public const string ClassPosition = "ClassPosition";
    public const string FastestTime = "FastestTime";

    /// <summary>Width of every CarIdx array (slots 64-71 unused; 64 is the pace car).</summary>
    public const int CarSlots = 72;
}
