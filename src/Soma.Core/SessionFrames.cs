using System.Globalization;
using System.Text.Json;

namespace Soma;

/// <summary>A recording's frames from one session with him in the car, one a second, for the pages that read a recording when he
/// picks a session (the Setups tab, the Debrief's weather) instead of races.db.</summary>
internal static class SessionFrames
{
    /// <summary>A frame a second is read whole; the rest only for their tick (a full race is about 700 MB of frames).</summary>
    private const int TicksBetweenReads = 60;

    /// <summary>Rule 2: frames in one recording (10 a second: 24 hours is under 900,000).</summary>
    private const int MaxFrames = 2_000_000;

    /// <param name="onYaml">Each session YAML of the event, as it takes effect.</param>
    /// <param name="onFrame">Each frame read; it's gone once this returns.</param>
    public static void Read(string recordingDir, long subSessionId, int sessionNum, Action<string>? onYaml, Action<JsonElement> onFrame)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recordingDir);
        ArgumentOutOfRangeException.ThrowIfNegative(sessionNum);
        ArgumentNullException.ThrowIfNull(onFrame);
        using var yamlFiles = new YamlFiles(recordingDir);
        Dictionary<int, string> pending = yamlFiles.ReadIndex();
        using StreamReader reader = RecordingFiles.OpenFrames(recordingDir);
        bool haveYaml = false, thisEvent = false;
        int lastRead = int.MinValue;
        for (int i = 0; i < MaxFrames && reader.ReadLine() is { } line; i++)
        {
            int tick = TickOf(line);
            if (RecordingLoader.NewYamlFile(tick, pending, haveYaml) is { } fileName)
            {
                string yaml = yamlFiles.Read(fileName);
                haveYaml = true;
                thisEvent = SubSessionOf(yaml) == subSessionId;
                if (thisEvent)
                {
                    onYaml?.Invoke(yaml);
                }
            }
            // A tick that goes back is another event in the same recording.
            if (!thisEvent || (tick >= lastRead && tick - (long)lastRead < TicksBetweenReads))
            {
                continue;
            }
            lastRead = tick;
            if (RecordingLoader.Parse(line, live: true) is not { } frame)
            {
                break; // the last line of a recording still being written
            }
            using (frame)
            {
                if (RawJson.Int(frame.RootElement, IrsdkVars.SessionNum) == sessionNum && RawJson.Bool(frame.RootElement, IrsdkVars.IsOnTrack))
                {
                    onFrame(frame.RootElement);
                }
            }
        }
    }

    /// <summary>The event a session YAML is from; 0 for a test drive, which has no server.</summary>
    public static long SubSessionOf(string yaml) =>
        long.TryParse(SessionInfoYaml.ScalarOf(yaml, IrsdkVars.SubSessionId), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;

    /// <summary>A frame's tick without reading the frame; 0, as iRacing's empty frames have, when it isn't there.</summary>
    private static int TickOf(string line)
    {
        const string Key = $"\"{IrsdkVars.SessionTick}\":";
        int at = line.IndexOf(Key, StringComparison.Ordinal);
        if (at < 0)
        {
            return 0;
        }
        ReadOnlySpan<char> rest = line.AsSpan(at + Key.Length).TrimStart();
        int end = rest.IndexOfAnyExceptInRange('0', '9');
        return int.TryParse(end < 0 ? rest : rest[..end], NumberStyles.None, CultureInfo.InvariantCulture, out int tick) ? tick : 0;
    }
}
