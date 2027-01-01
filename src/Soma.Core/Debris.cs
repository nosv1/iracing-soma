namespace Soma;

/// <summary>"Debris" once per section (01-01, his: "there can be debris in multiple corners let's just do it once per section";
/// Motegi: "Debris" five times in two minutes). iRacing's debris flag has no place, but it's shown to him near the debris, so
/// where he is when it comes on says which part of the track: said once for a section (his sections on the Track tab, else
/// Soma's), again there only after the section has gone <see cref="ClearLaps"/> laps with no debris flag.</summary>
internal sealed class DebrisWatch
{
    /// <summary>A section's debris is gone once it's had no flag for this many laps (passing it each lap shows the flag again).</summary>
    public const double ClearLaps = 1.5;

    /// <summary>A lap when the session doesn't say (the debris memory only).</summary>
    public const double DefaultLapS = 120;

    /// <summary>Rule 3: sections remembered (as <c>SectionFinder.MaxSections</c>).</summary>
    public const int MaxSections = 64;

    /// <summary>Where the track's sections start, shares of the lap in order; none: the lap is one section.</summary>
    public IReadOnlyList<double> Cuts { get; set; } = [];

    /// <summary>When the debris flag was last on in each section, session time.</summary>
    private readonly Dictionary<int, double> _lastOnS = [];
    private string _session = "";

    /// <summary>The section a place on the lap is in: 0 before the first cut (it runs on from the last), else the cut it's past.</summary>
    public static int SectionOf(IReadOnlyList<double> cuts, double pct)
    {
        ArgumentNullException.ThrowIfNull(cuts);
        int past = 0;
        foreach (double cut in cuts.Take(MaxSections))
        {
            past += pct >= cut ? 1 : 0;
        }
        return past == 0 ? cuts.Count : past;
    }

    /// <summary>Each frame: notes the flag where he is; true when it has just come on in a section not warned of lately.</summary>
    public bool Update(Session session, bool cameOn)
    {
        ArgumentNullException.ThrowIfNull(session);
        string key = $"{session.SubSessionId}:{session.SessionNum}";
        if (key != _session)
        {
            _session = key;
            _lastOnS.Clear();
        }
        if (!session.Flags.HasFlag(SessionFlags.Debris) || session.PlayerCar is not { LapDist: >= 0 } me)
        {
            return false;
        }
        return Note(SectionOf(Cuts, me.LapDist), session.SessionTime, session.Info?.EstLapTimeS is > 0 and { } lap ? lap : DefaultLapS, cameOn);
    }

    /// <summary>The flag on in <paramref name="section"/> at <paramref name="nowS"/>: whether it's news (when it came on).</summary>
    public bool Note(int section, double nowS, double lapS, bool cameOn)
    {
        bool news = cameOn && (!_lastOnS.TryGetValue(section, out double last) || nowS - last < 0 || nowS - last > ClearLaps * lapS);
        if (_lastOnS.Count < MaxSections || _lastOnS.ContainsKey(section))
        {
            _lastOnS[section] = nowS;
        }
        return news;
    }
}
