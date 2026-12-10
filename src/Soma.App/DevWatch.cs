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
        // The dotnet processes above Soma, nearest first (dotnet run, dotnet-watch, dotnet watch).
        // .NET won't kill a tree containing the caller, so each is ended on its own, top first;
        // Soma then exits normally and the terminal's script finishes.
        var ancestors = new List<int>();
        int pid = Environment.ProcessId;
        for (int i = 0; i < MaxAncestors && ParentOf(pid) is { } parent && IsDotnet(parent); i++)
        {
            ancestors.Add(parent);
            pid = parent;
        }
        if (ancestors.Count == 0)
        {
            Log.Info("dev: no dotnet watch above Soma; the terminal stays");
            return;
        }
        Log.Info("dev: window closed, ending dotnet watch");
        for (int i = ancestors.Count - 1; i >= 0; i--)
        {
            try
            {
                using Process p = Process.GetProcessById(ancestors[i]);
                p.Kill(entireProcessTree: false);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Log.Error($"dev: could not end process {ancestors[i]}", e);
            }
        }
    }

    private static bool IsDotnet(int pid)
    {
        try
        {
            using Process p = Process.GetProcessById(pid);
            return string.Equals(p.ProcessName, "dotnet", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return false;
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
