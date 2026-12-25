using System.Globalization;

namespace Soma.App;

/// <summary>One session he drove, as races.db and the page name it.</summary>
internal sealed record SessionKey(string Recording, long SubsessionId, int SessionNum)
{
    /// <summary>A recording's name is its start time, 15 characters; anything longer isn't one.</summary>
    private const int MaxName = 64;

    /// <summary>Checked before it reaches the disk: the recording is digits and dashes only.</summary>
    public static SessionKey Of(string? recording, string? subsession, string? sessionNum)
    {
        if (recording is not { Length: > 0 and < MaxName } || !recording.All(c => char.IsAsciiDigit(c) || c == '-'))
        {
            throw new ArgumentException("a recording's name is needed");
        }
        return long.TryParse(subsession, NumberStyles.None, CultureInfo.InvariantCulture, out long sub)
            && int.TryParse(sessionNum, NumberStyles.None, CultureInfo.InvariantCulture, out int num)
            ? new SessionKey(recording, sub, num)
            : throw new ArgumentException("a subsession and a session number are needed");
    }

    /// <summary>"recording|subsession|session", as the page's pickers hold it.</summary>
    public static SessionKey Parse(string? text) =>
        text?.Split('|') is [string recording, string sub, string num] ? Of(recording, sub, num)
            : throw new ArgumentException("a session is recording|subsession|session");

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Recording}|{SubsessionId}|{SessionNum}");
}

internal sealed record SetupSide(string Name, bool Fixed);

/// <summary>Two sessions' setups; a side is null when its recording has no setup he drove.</summary>
internal sealed record SetupsReport(SetupSide? A, SetupSide? B, List<SetupRow> Garage, List<SetupRow> InCar, List<SetupRow> Weather);

/// <summary>The Setups tab's data (12-24, his: "need a way to compare iracing setups"), read from the recordings
/// themselves when he picks a session, about a second each; races.db doesn't hold setups.</summary>
internal sealed class SetupsSource(Func<string, string?> folderOf)
{
    /// <summary>Rule 3: sessions kept once read.</summary>
    private const int MaxKept = 32;

    /// <summary>Archived recordings don't change, so theirs are read once. Only the page's one request loop uses this.</summary>
    private readonly Dictionary<SessionKey, SetupDrive?> _kept = [];

    public SetupsReport Report(SessionKey a, SessionKey b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        SetupDrive? da = Drive(a), db = Drive(b);
        return new SetupsReport(Side(da), Side(db),
            SetupCompare.Rows(da?.Setup.Values ?? [], db?.Setup.Values ?? []),
            SetupCompare.Rows(da?.InCar ?? [], db?.InCar ?? []),
            SetupCompare.Rows(da?.Weather ?? [], db?.Weather ?? []));
    }

    private static SetupSide? Side(SetupDrive? drive) => drive is null ? null : new SetupSide(drive.Setup.Name, drive.Setup.Fixed);

    private SetupDrive? Drive(SessionKey key)
    {
        if (_kept.TryGetValue(key, out SetupDrive? kept))
        {
            return kept;
        }
        string dir = folderOf(key.Recording) ?? throw new ArgumentException($"recording {key.Recording} isn't on this PC");
        SetupDrive? drive = SetupReader.Read(dir, key.SubsessionId, key.SessionNum);
        if (RecordingFiles.IsArchived(dir))
        {
            if (_kept.Count >= MaxKept)
            {
                _kept.Clear();
            }
            _kept[key] = drive;
        }
        return drive;
    }
}
