using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Soma.App;

/// <summary>
/// Dev runs (Soma dev key: dotnet watch in a terminal). Closing the Soma window stops Soma, but
/// dotnet watch would sit waiting for file changes with its terminal open (Chris, 12-08). So a
/// dev Soma stopped by its window ends the watch too, as the last thing before exiting: the
/// topmost dotnet.exe above Soma (dotnet watch -> dotnet-watch -> dotnet run -> Soma).
/// </summary>
internal static partial class DevWatch
{
    private const int MaxAncestors = 8;

    public static bool IsWatched => Environment.GetEnvironmentVariable("DOTNET_WATCH") == "1";

    public static void EndWatch()
    {
        if (!IsWatched)
        {
            return;
        }
        Process? watch = null;
        int pid = Environment.ProcessId;
        for (int i = 0; i < MaxAncestors && ParentOf(pid) is { } parent; i++)
        {
            using Process p = Process.GetProcessById(parent);
            if (!string.Equals(p.ProcessName, "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
            watch?.Dispose();
            watch = Process.GetProcessById(parent);
            pid = parent;
        }
        if (watch is null)
        {
            Log.Info("dev: no dotnet watch above Soma; the terminal stays");
            return;
        }
        using (watch)
        {
            Log.Info("dev: window closed, ending dotnet watch");
            Log.CloseFile();
            watch.Kill(entireProcessTree: true); // includes this Soma: everything is saved by now
        }
    }

    private static int? ParentOf(int pid)
    {
        try
        {
            using Process p = Process.GetProcessById(pid);
            var info = new ProcessBasicInformation();
            int status = NtQueryInformationProcess(p.Handle, 0, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _);
            return status == 0 && info.InheritedFromUniqueProcessId != 0 ? (int)info.InheritedFromUniqueProcessId : null;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null; // parent already gone
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public nint ExitStatus;
        public nint PebBaseAddress;
        public nint AffinityMask;
        public nint BasePriority;
        public nint UniqueProcessId;
        public nint InheritedFromUniqueProcessId;
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryInformationProcess(
        nint processHandle, int processInformationClass, ref ProcessBasicInformation processInformation,
        int processInformationLength, out int returnLength);
}
