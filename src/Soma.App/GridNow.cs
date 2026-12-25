namespace Soma.App;

/// <summary>The loaded event's grid for the briefing (his, 12-25), worked out again only when iRacing's session info or the session
/// under way changes: the page asks every 2 s. Any thread.</summary>
internal sealed class GridNow(RaceHistoryStore? history)
{
    private sealed record Worked(SessionInfo Info, int SessionNum, StartingGrid? Grid);

    private Worked? _last;

    public StartingGrid? Of(SessionInfo? info, int sessionNum)
    {
        if (info is null)
        {
            return null;
        }
        if (Volatile.Read(ref _last) is { } last && ReferenceEquals(last.Info, info) && last.SessionNum == sessionNum)
        {
            return last.Grid;
        }
        StartingGrid? grid = StartingGrid.From(info, sessionNum, history is null ? [] : RaceHistory.Familiar(history.All(), info));
        Volatile.Write(ref _last, new Worked(info, sessionNum, grid));
        return grid;
    }
}
