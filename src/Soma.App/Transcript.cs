using System.Globalization;

namespace Soma.App;

/// <summary>What Soma says over a recording, one line per call: session number, session time,
/// who, words. The replay prints it; the golden test compares it with tests/transcripts.
/// Default settings (every fact on), no audio.</summary>
internal static class Transcript
{
    /// <summary>Rule 3: a recording far longer than any session still ends.</summary>
    public const int MaxLines = 100_000;

    public static List<string> Of(string recordingDir, PlayerConstants constants, Func<int, double[]>? pitExitTurns = null,
        Func<int, IReadOnlyList<OvalPlace>>? ovalPlaces = null, RacePriors? priors = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingDir);
        return OfRun([recordingDir], constants, pitExitTurns, ovalPlaces, priors);
    }

    /// <summary>Most recordings one Soma run takes in, one after another (rule 2).</summary>
    public const int MaxRunRecordings = 10;

    /// <summary>Recordings one after another through one Soma, as live when he races one event and then joins another
    /// without closing it (12-20: Nashville, then Lime Rock); each starts with a "recording: name" line when there are
    /// more than one. <paramref name="pitExitTurns"/>: the turns of a track, for the pit exit call;
    /// <paramref name="ovalPlaces"/>: an oval's, for where the pace car is; <paramref name="priors"/>: what his
    /// earlier races said, as live.</summary>
    public static List<string> OfRun(IReadOnlyList<string> recordingDirs, PlayerConstants constants, Func<int, double[]>? pitExitTurns = null,
        Func<int, IReadOnlyList<OvalPlace>>? ovalPlaces = null, RacePriors? priors = null)
    {
        ArgumentNullException.ThrowIfNull(recordingDirs);
        ArgumentNullException.ThrowIfNull(constants);
        ArgumentOutOfRangeException.ThrowIfZero(recordingDirs.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(recordingDirs.Count, MaxRunRecordings);
        var lines = new List<string>();
        int sessionNum = 0;
        void Add(string who, string text, double t)
        {
            if (lines.Count >= MaxLines)
            {
                throw new InvalidOperationException($"transcript over {MaxLines} lines: {string.Join(", ", recordingDirs)}");
            }
            lines.Add(Line(sessionNum, t, who, text));
        }
        var pipeline = new Pipeline(
            new Player(constants),
            null,
            (call, t) => Add("spotter", Spotter.Phrase(call), t),
            (fact, t) => Add(Who(fact), fact.ToSpeech(), t))
        {
            PitExitTurns = pitExitTurns,
            OvalPlaces = ovalPlaces,
            NameDrivers = false,
            Priors = priors,
            PriorsAtOnce = true,
        };
        foreach (string dir in recordingDirs)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(dir);
            if (recordingDirs.Count > 1)
            {
                lines.Add($"recording: {Path.GetFileName(dir)}");
            }
            foreach (Frame frame in new RecordingLoader(dir).Frames())
            {
                sessionNum = frame.SessionNum;
                pipeline.Handle(frame);
            }
        }
        lines.Add($"frame errors: {pipeline.Errors}");
        return lines;
    }

    /// <summary>Who says a fact: the spotter's voice for the safety calls (rejoin, pit exit, leaving the pits), else the engineer.
    /// The pit wall's calls say it the same way (12-30).</summary>
    public static string Who(EventFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        return fact is RejoinFact or PitExitFact or PitOutFact ? "spotter" : "engineer";
    }

    public static string Line(int sessionNum, double t, string who, string text) =>
        string.Create(CultureInfo.InvariantCulture, $"S{sessionNum} {t,9:F2}  {who,-8}  {text.ReplaceLineEndings(" / ")}");
}
