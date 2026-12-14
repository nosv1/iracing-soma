using System.Runtime.InteropServices;

namespace Soma;

/// <summary>
/// iRacing's pit commands (12-13, his: Soma sets the stop's fuel and tyres when it calls it, once he's confirmed the
/// strategy). The SDK's broadcast message, as DRE and pyirsdk send it: <c>pit_command</c> (9) with a mode in the high
/// word and the value as the second argument. Only works with him in the car; he can change or clear them after.
/// </summary>
internal static partial class PitCommands
{
    private const string BroadcastName = "IRSDK_BROADCASTMSG";
    private const int PitCommand = 9;
    private const int Fuel = 2;
    private const int LeftFront = 3;
    private const int RightRear = 6;
    private const int ClearTyres = 7;
    private const nint Broadcast = 0xFFFF;

    /// <summary>Rule 5: no tank holds more.</summary>
    public const double MaxLitres = 500;

    /// <summary>Sets the fuel to add and the four tyres (pressures kept), or clears the tyres. False when Windows
    /// refused a message.</summary>
    public static bool Set(PitPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!double.IsFinite(plan.Litres) || plan.Litres is < 0 or > MaxLitres)
        {
            throw new ArgumentOutOfRangeException(nameof(plan), plan.Litres, "litres out of range");
        }
        uint message = RegisterWindowMessageW(BroadcastName);
        if (message == 0)
        {
            return false;
        }
        bool sent = Send(message, Fuel, (int)Math.Ceiling(plan.Litres));
        if (!plan.Tyres)
        {
            return Send(message, ClearTyres, 0) && sent;
        }
        for (int tyre = LeftFront; tyre <= RightRear; tyre++)
        {
            sent = Send(message, tyre, 0) && sent; // 0: keep the pressure
        }
        return sent;
    }

    private static bool Send(uint message, int mode, int value) =>
        SendNotifyMessageW(Broadcast, message, (nuint)(PitCommand | (mode << 16)), value);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint RegisterWindowMessageW(string name);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SendNotifyMessageW(nint window, uint message, nuint wParam, nint lParam);
}
