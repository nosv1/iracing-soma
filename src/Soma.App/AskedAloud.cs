using System.Globalization;

namespace Soma.App;

/// <summary>What a question clip needs once saved: the settings (his requests, the note word), the pipeline that answers, What
/// Soma said, the engineer for an answer with no session, and the speakers for the blip.</summary>
internal sealed record AskedAloudInputs(SettingsStore Settings, Pipeline Pipeline, CallLog Said, Engineer Engineer, AudioOut Audio);

/// <summary>His questions on the key, from clip to answer (his design, 12-30): a blip as it's saved, Whisper hears it, the
/// words go into What Soma said as his and the session log, and into a .txt beside the WAV for the debrief; a note stops
/// there, a question is answered through the pipeline (when its row says: at once, or at the next call window), from the
/// race as it's said. Live and in a replay played from <c>--from</c> alike.</summary>
internal sealed class AskedAloud(AskedAloudInputs inputs)
{
    /// <summary>Said to a question asked with no session (Soma open, iRacing not, or between sessions).</summary>
    public const string NoSession = "No session yet.";

    private readonly byte[] _blip = AudioOut.QuestionSavedClip();

    /// <summary>The hearing thread; null when this run has none.</summary>
    public Transcriber? Ears { get; set; }

    /// <summary>On the mic's thread as a clip is saved: the blip (not over a call: the log has the clip either way), then heard.</summary>
    public void Saved(QuestionClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        _ = inputs.Audio.TryPlaySpotter(_blip);
        if (Ears?.Hear(clip) == true)
        {
            return;
        }
        string why = Ears?.Status ?? "no hearing in this run";
        inputs.Said.Add(CallLog.You, $"(asked aloud, {clip.Seconds.ToString("0.0", CultureInfo.InvariantCulture)} s; not heard: {why})", null, inputs.Pipeline.Clock);
    }

    /// <summary>Whisper's prompt for the session loaded now: his phrases first (<see cref="WhisperPrompt"/>).</summary>
    public string Prompt()
    {
        SomaSettings now = inputs.Settings.Current;
        return WhisperPrompt.Build(now.Asks, now.NoteWord, inputs.Pipeline.Info?.Drivers ?? []);
    }

    /// <summary>On the hearing thread: a clip's words, <paramref name="ms"/> after it was saved.</summary>
    public void Heard(QuestionClip clip, string text, long ms)
    {
        ArgumentNullException.ThrowIfNull(clip);
        SomaSettings now = inputs.Settings.Current;
        Heard heard = Hearing.Read(text, now.Asks, now.NoteWord);
        string line = Hearing.Line(heard);
        Log.Info($"heard in {ms} ms: {line} ({Path.GetFileName(clip.WavPath)})");
        inputs.Said.Add(CallLog.You, line, null, inputs.Pipeline.Clock);
        inputs.Said.Heard.Add(heard, clip.WavPath, inputs.Pipeline.Clock);
        SaveText(clip.WavPath, heard, line);
        if (heard.Kind is HeardKind.Note or HeardKind.Nothing)
        {
            return;
        }
        if (inputs.Pipeline.InSession)
        {
            _ = inputs.Pipeline.Ask(heard); // a full queue logs itself
            return;
        }
        FactKind kind = heard.Kind == HeardKind.Request ? FactKind.Answer : FactKind.SayAgain;
        if (now.MomentsOf(kind).Count > 0)
        {
            string answer = heard.Kind == HeardKind.Request ? NoSession : AnswerFact.SayAgain;
            inputs.Said.Add("engineer", answer, null, inputs.Pipeline.Clock);
            inputs.Engineer.Say(answer, asked: true);
        }
    }

    /// <summary>The words beside the clip (same name, .txt), for the debrief: what Whisper heard, then what Soma made of it.</summary>
    public static void SaveText(string wavPath, Heard heard, string line)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wavPath);
        ArgumentNullException.ThrowIfNull(heard);
        string path = Path.ChangeExtension(wavPath, ".txt");
        try
        {
            File.WriteAllText(path, $"{heard.Text}\n{line}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"heard words not saved: {path}", e);
        }
    }
}
