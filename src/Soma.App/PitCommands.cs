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
    private const int ClearAll = 0;
    private const int Tearoff = 1;
    private const int Fuel = 2;
    private const int LeftFront = 3;
    private const int RightRear = 6;
    private const int ClearTyres = 7;
    private const int FastRepair = 8;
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

    /// <summary>Ticks exactly these services, everything else off (a black flag, 12-24). False when Windows refused a message.</summary>
    public static bool Tick(PitTicks ticks)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        if (!double.IsFinite(ticks.FuelL) || ticks.FuelL is < 0 or > MaxLitres)
        {
            throw new ArgumentOutOfRangeException(nameof(ticks), ticks.FuelL, "litres out of range");
        }
        uint message = RegisterWindowMessageW(BroadcastName);
        if (message == 0)
        {
            return false;
        }
        bool sent = Send(message, ClearAll, 0);
        (PitService Service, int Mode, int Value)[] each =
        [
            (PitService.LeftFront, LeftFront, 0), (PitService.RightFront, LeftFront + 1, 0), (PitService.LeftRear, LeftFront + 2, 0),
            (PitService.RightRear, RightRear, 0), (PitService.Fuel, Fuel, (int)Math.Ceiling(ticks.FuelL)),
            (PitService.Tearoff, Tearoff, 0), (PitService.FastRepair, FastRepair, 0),
        ];
        foreach ((PitService service, int mode, int value) in each)
        {
            sent = (!ticks.Service.HasFlag(service) || Send(message, mode, value)) && sent;
        }
        return sent;
    }

    /// <summary>The SDK's chat command (8): mode 0 launches a chat macro, counted from 0 (01-01, tried live: 0 ran his macro 1,
    /// "Pitting in"; 14 his macro 15, the fuel one; 15 nothing), so one less than iRacing's options number it.</summary>
    private const int ChatCommand = 8;

    /// <summary>Fires iRacing's chat macro <paramref name="slot"/> (01-01, his admin command: "throw caution" with !yellow$ in it).
    /// False when Windows refused the message.</summary>
    public static bool ChatMacro(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, AdminCommands.FirstMacro);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slot, AdminCommands.LastMacro);
        uint message = RegisterWindowMessageW(BroadcastName);
        return message != 0 && SendNotifyMessageW(Broadcast, message, ChatCommand, slot - 1);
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
