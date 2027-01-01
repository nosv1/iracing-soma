using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Soma.App;

/// <summary>The CPU's last cores, where Soma's heavy work runs (A3, 12-23): Windows puts iRacing's main thread on the first ones,
/// and a render or a transcription on every core took frames from it. Kokoro's workers (<see cref="VoiceBank.OptionsFor"/>, one
/// logical processor each) and Whisper's (<see cref="Transcriber.CoresFor"/>, a whole core each) both go here, as many as the voice
/// and question threads settings say.</summary>
internal static partial class LastCores
{
    /// <summary>The last <paramref name="count"/> logical processors, 0-based, the very last first; at least one, at most every core.</summary>
    public static int[] Of(int count)
    {
        int cores = Environment.ProcessorCount;
        int n = Math.Clamp(count, 1, Math.Min(VoiceBank.MaxThreads, cores));
        return [.. Enumerable.Range(0, n).Select(i => cores - 1 - i)];
    }

    /// <summary>The same cores as an affinity mask (a desktop's 64 cores at most, one processor group).</summary>
    public static nint Mask(int count) => (nint)Of(count).Where(c => c < 64).Aggregate(0L, (mask, core) => mask | (1L << core));

    /// <summary>The calling thread kept on those cores; false (logged) when Windows refuses.</summary>
    public static bool PinThisThread(int count)
    {
        bool pinned = SetThreadAffinityMask(GetCurrentThread(), Mask(count)) != 0;
        if (!pinned)
        {
            Log.Info($"thread not kept on the last cores (Windows error {Marshal.GetLastPInvokeError()})");
        }
        return pinned;
    }

    /// <summary>Rule 3: threads of Soma's looked at (it runs about 60).</summary>
    public const int MaxThreadsLooked = 1024;

    /// <summary>This process's threads that <paramref name="which"/> picks (a native library's workers, which it can't place
    /// itself), kept on the last cores at <paramref name="priority"/>; how many were moved.</summary>
    public static int PinThreads(int count, ThreadPriorityLevel priority, Func<ProcessThread, bool> which)
    {
        ArgumentNullException.ThrowIfNull(which);
        if (priority is not (ThreadPriorityLevel.Lowest or ThreadPriorityLevel.BelowNormal))
        {
            throw new ArgumentOutOfRangeException(nameof(priority), priority, "Soma's workers run below normal or lower");
        }
        using Process me = Process.GetCurrentProcess();
        int moved = 0;
        foreach (ProcessThread thread in me.Threads.Cast<ProcessThread>().Take(MaxThreadsLooked))
        {
            using (thread)
            {
                moved += Picked(thread, which) && Pin(thread, count, priority) ? 1 : 0;
            }
        }
        return moved;
    }

    /// <summary>A thread that ended while being looked at is not picked.</summary>
    private static bool Picked(ProcessThread thread, Func<ProcessThread, bool> which)
    {
        try
        {
            return which(thread);
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool Pin(ProcessThread thread, int count, ThreadPriorityLevel priority)
    {
        try
        {
            thread.ProcessorAffinity = Mask(count);
            thread.PriorityLevel = priority;
            return true;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            Log.Info($"thread {thread.Id} not moved to the last cores: {e.Message}"); // it ended meanwhile, or Windows refused
            return false;
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SetThreadAffinityMask(nint thread, nint mask);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentThread();
}
