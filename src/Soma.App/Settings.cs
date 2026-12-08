using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soma.App;

/// <summary>What Soma says, grouped for the settings page. One kind per fact type.</summary>
internal enum FactKind
{
    CaughtCall,
    GapAhead,
    Flags,
    SessionChanged,
}

/// <summary>Moments a fact can be said at. Today each built fact has one natural moment, so its
/// row is on/off; the other moments wait for the scheduler (backlog, 12-08).</summary>
internal enum Moment
{
    Joining,
    RaceStart,
    MyCrossing,
    OnChange,
    WhenAsked,
}

internal sealed record SomaSettings
{
    public string SpotterVoice { get; init; } = "bf_emma";
    public string EngineerVoice { get; init; } = "bf_emma";
    public double ClearHoldS { get; init; } = Spotter.DefaultClearHoldS;
    public double StillThereS { get; init; } = Spotter.DefaultStillThereIntervalS;
    /// <summary>0 = clean voice, 1 = full team radio (band-limited, drive, squelch).</summary>
    public double RadioEffect { get; init; } = 0.5;
    /// <summary>Squelch static at the start and end of each call: 0 none, 1 loud.</summary>
    public double Squelch { get; init; } = 0.5;
    /// <summary>Overall volume of both voices: 0 silent, 1 normal, 2 louder (soft-limited).</summary>
    public double Volume { get; init; } = 1;
    public Dictionary<FactKind, Moment[]> Facts { get; init; } = DefaultFacts();

    public static Dictionary<FactKind, Moment[]> DefaultFacts() => new()
    {
        [FactKind.CaughtCall] = [Moment.MyCrossing],
        [FactKind.GapAhead] = [Moment.MyCrossing],
        [FactKind.Flags] = [Moment.OnChange],
        [FactKind.SessionChanged] = [Moment.OnChange],
    };

    public bool IsOn(FactKind kind) => Facts.TryGetValue(kind, out Moment[]? moments) && moments.Length > 0;

    /// <summary>Rule 5: values from the page or a hand-edited file are clamped, never trusted.</summary>
    public SomaSettings Checked() => this with
    {
        ClearHoldS = Math.Clamp(double.IsFinite(ClearHoldS) ? ClearHoldS : Spotter.DefaultClearHoldS, 0, 2),
        StillThereS = Math.Clamp(double.IsFinite(StillThereS) ? StillThereS : Spotter.DefaultStillThereIntervalS, 0, 30),
        RadioEffect = Math.Clamp(double.IsFinite(RadioEffect) ? RadioEffect : 0.5, 0, 1),
        Squelch = Math.Clamp(double.IsFinite(Squelch) ? Squelch : 0.5, 0, 1),
        Volume = Math.Clamp(double.IsFinite(Volume) ? Volume : 1, 0, 2),
        Facts = Facts.Count > 16 ? DefaultFacts() : Facts,
    };
}

/// <summary>settings.json at the repo root (gitignored): loaded at startup, saved on every change
/// from the page. The current settings are one immutable record, swapped whole.</summary>
internal sealed class SettingsStore
{
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string _path;
    private SomaSettings _current;

    public SettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _current = Load(path);
    }

    public SomaSettings Current => Volatile.Read(ref _current);

    public event Action<SomaSettings, SomaSettings>? Changed;

    public void Update(SomaSettings next)
    {
        ArgumentNullException.ThrowIfNull(next);
        SomaSettings checkedNext = next.Checked();
        SomaSettings previous = Interlocked.Exchange(ref _current, checkedNext);
        string temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(checkedNext, Json));
        File.Move(temp, _path, overwrite: true);
        Changed?.Invoke(previous, checkedNext);
    }

    private static SomaSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new SomaSettings();
        }
        try
        {
            return (JsonSerializer.Deserialize<SomaSettings>(File.ReadAllText(path), Json) ?? new SomaSettings()).Checked();
        }
        catch (JsonException e)
        {
            Log.Error($"settings file unreadable, using defaults: {path}", e);
            return new SomaSettings();
        }
    }
}
