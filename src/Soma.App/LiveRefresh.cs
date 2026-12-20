namespace Soma.App;

/// <summary>The page's Refresh (12-19, his: "I just need that data to be available on demand rather than switching tabs or
/// leaving a session or restarting the app"): the recording being written goes into races.db now, in any session, then any
/// finished recording not read yet. Every page redraws from races.db when it changes. One at a time, off the page's thread.</summary>
internal sealed class LiveRefresh(PracticeWatch watch, Action importFinished)
{
    private int _running;
    private int _last = -1;
    private int _done;

    /// <summary>Refreshes finished so far: the page knows its own is done when this passes the count it pressed at.</summary>
    public int Done => Volatile.Read(ref _done);

    /// <summary>A Refresh is under way.</summary>
    public bool Running => Volatile.Read(ref _running) == 1;

    /// <summary>How the last Refresh went; null before the first.</summary>
    public LiveRead? Last => Volatile.Read(ref _last) is var last and >= 0 ? (LiveRead)last : null;

    /// <summary>Starts one in the background; false when one is already running.</summary>
    public bool Start()
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            return false;
        }
        _ = Task.Run(Run); // Run logs its own failures (ReadNow and the import catch theirs) and always clears Running
        return true;
    }

    private void Run()
    {
        try
        {
            LiveRead read = watch.ReadNow(); // the live one first: it's what he's waiting on
            Volatile.Write(ref _last, (int)read);
            importFinished();
        }
        finally
        {
            Interlocked.Increment(ref _done);
            Volatile.Write(ref _running, 0);
        }
    }
}
