using System.Globalization;

namespace Soma;

/// <summary>Where a replay starts playing in real time (his, 12-27: "test this by loading a recording or a session at a certain
/// time"): <c>--from 2655</c> is the first frame at 2655 s of session time in any session; <c>--from 2:2655</c> only in
/// session 2 (session time starts again in each session). Frames before it run through at full speed.</summary>
internal sealed record ReplayStart(int? Session, double Seconds)
{
    /// <summary>"[session:]seconds", or null when it isn't one.</summary>
    public static ReplayStart? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        string[] parts = text.Split(':');
        if (parts.Length > 2 || !double.TryParse(parts[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
            || !double.IsFinite(seconds) || seconds < 0)
        {
            return null;
        }
        if (parts.Length == 1)
        {
            return new ReplayStart(null, seconds);
        }
        return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int session) ? new ReplayStart(session, seconds) : null;
    }

    /// <summary>True from the start point on; a later session counts as past it.</summary>
    public bool Reached(int sessionNum, double sessionTimeS)
    {
        if (Session is { } wanted && sessionNum != wanted)
        {
            return sessionNum > wanted;
        }
        return sessionTimeS >= Seconds;
    }

    public override string ToString() => Session is { } s
        ? string.Create(CultureInfo.InvariantCulture, $"session {s} at {Seconds:0} s")
        : string.Create(CultureInfo.InvariantCulture, $"{Seconds:0} s");
}
