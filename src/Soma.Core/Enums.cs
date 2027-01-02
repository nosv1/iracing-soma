namespace Soma;

/// <summary>iRacing irsdk_Flags (global flags) that Soma speaks. Values from irsdk.</summary>
[Flags]
internal enum SessionFlags : uint
{
    None = 0,
    Checkered = 0x0001,
    White = 0x0002,
    Green = 0x0004,
    Yellow = 0x0008, // assumed full course (10-31)
    Red = 0x0010,
    Blue = 0x0020,
    Debris = 0x0040, // surface warning (12-08: never spoken before)
    Black = 0x10000, // a penalty to serve (driver flag, his car)
    Meatball = 0x100000, // irsdk "repair": damage to fix (driver flag, his car)
    YellowWaving = 0x0100, // assumed local (10-31)
}

internal static class SessionFlagsExtensions
{
    /// <summary>Every flag Soma knows, in the order they are spoken.</summary>
    public static readonly IReadOnlyList<SessionFlags> Known =
    [
        SessionFlags.Checkered,
        SessionFlags.White,
        SessionFlags.Green,
        SessionFlags.Red,
        SessionFlags.Black,
        SessionFlags.Meatball,
        SessionFlags.Yellow,
        SessionFlags.YellowWaving,
        SessionFlags.Debris,
        SessionFlags.Blue,
    ];

    private const SessionFlags KnownMask = SessionFlags.Checkered | SessionFlags.White
        | SessionFlags.Green | SessionFlags.Yellow | SessionFlags.YellowWaving | SessionFlags.Blue
        | SessionFlags.Red | SessionFlags.Debris | SessionFlags.Black | SessionFlags.Meatball;

    /// <summary>Keeps only the flags Soma knows; iRacing's other bits are dropped.</summary>
    public static SessionFlags FromRaw(uint raw) => (SessionFlags)raw & KnownMask;
}

/// <summary>irsdk_SessionState. In a race, GetInCar is gridding (12-09, recordings).</summary>
internal enum SessionState
{
    Invalid = 0,
    GetInCar = 1,
    Warmup = 2,
    ParadeLaps = 3,
    Racing = 4,
    Checkered = 5,
    CoolDown = 6,
}

internal enum SessionType
{
    Unknown,
    Practice,
    LoneQualify,
    OpenQualify,
    Race,

    /// <summary>A test drive: iRacing's "Offline Testing" (12-28, the Motegi test drive read Unknown, so no PB was said).</summary>
    Testing,
}

internal static class SessionTypes
{
    /// <summary>Maps the YAML SessionType text; anything unexpected is Unknown.</summary>
    public static SessionType Parse(string text) => text switch
    {
        "Practice" => SessionType.Practice,
        "Lone Qualify" => SessionType.LoneQualify,
        "Open Qualify" => SessionType.OpenQualify,
        "Race" => SessionType.Race,
        "Offline Testing" => SessionType.Testing,
        _ => SessionType.Unknown,
    };

    public static bool IsRace(this SessionType type) => type == SessionType.Race;

    /// <summary>Practice or a test drive: every practice call's gate (his voice notes, 12-28: "No new PB call?" in a test drive).</summary>
    public static bool IsPractice(this SessionType type) => type is SessionType.Practice or SessionType.Testing;

    public static bool IsQualifying(this SessionType type) =>
        type is SessionType.LoneQualify or SessionType.OpenQualify;
}

internal enum DurationType
{
    Unknown,
    Timed,
    Laps,
}

internal static class DurationTypes
{
    /// <summary>YAML SessionLaps: "unlimited" = timed, a whole number = laps.</summary>
    public static DurationType Parse(string sessionLaps)
    {
        if (sessionLaps == "unlimited")
        {
            return DurationType.Timed;
        }
        return int.TryParse(sessionLaps, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out _)
            ? DurationType.Laps
            : DurationType.Unknown;
    }
}

/// <summary>iRacing irsdk_TrkLoc.</summary>
/// <summary>iRacing irsdk_PitSvFlags (checked in his 12-08 / 12-09 stops: 0x3f, 0x6f, 0x5f, 0xf).</summary>
[Flags]
internal enum PitService : uint
{
    None = 0,
    LeftFront = 0x01,
    RightFront = 0x02,
    LeftRear = 0x04,
    RightRear = 0x08,
    Fuel = 0x10,
    Tearoff = 0x20,
    FastRepair = 0x40,
    Tyres = LeftFront | RightFront | LeftRear | RightRear,
}

internal enum TrackSurface
{
    NotInWorld = -1,
    OffTrack = 0,
    InPitStall = 1,
    ApproachingPits = 2,
    OnTrack = 3,
}

/// <summary>iRacing irsdk_CarLeftRight: who is alongside the player.</summary>
internal enum CarLeftRight
{
    Off = 0,
    Clear = 1,
    CarLeft = 2,
    CarRight = 3,
    CarLeftRight = 4,
    TwoCarsLeft = 5,
    TwoCarsRight = 6,
    /// <summary>Soma's own, never from iRacing: a car level with him, side unknown (Proximity).</summary>
    CarAlongside = 100,
}
