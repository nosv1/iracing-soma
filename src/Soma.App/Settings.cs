using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soma.App;

internal sealed record SomaSettings
{
    public string SpotterVoice { get; init; } = "bf_emma";
    public string EngineerVoice { get; init; } = "bf_emma";
    public double ClearHoldS { get; init; } = Spotter.DefaultClearHoldS;
    public double StillThereS { get; init; } = Spotter.DefaultStillThereIntervalS;
    public double CountDropHoldS { get; init; } = Spotter.DefaultCountDropHoldS;
    /// <summary>0 = clean voice, 1 = full team radio (band-limited, drive, squelch).</summary>
    public double RadioEffect { get; init; } = 0.5;
    /// <summary>Squelch static at the start and end of each call: 0 none, 1 loud.</summary>
    public double Squelch { get; init; } = 0.5;
    /// <summary>Overall volume of both voices: 0 silent, 1 normal, 2 louder (soft-limited).</summary>
    public double Volume { get; init; } = 1;
    public Dictionary<FactKind, Moment[]> Facts { get; init; } = DefaultFacts();
    /// <summary>Each track's two spots, by iRacing TrackID (Chris, 12-08). A track not listed
    /// uses the defaults: spot 1 at the line, spot 2 halfway.</summary>
    public Dictionary<int, TrackSpots> TrackSpots { get; init; } = [];

    /// <summary>Rule 3: tracks remembered (iRacing has a few hundred configurations).</summary>
    public const int MaxTracks = 1000;

    public static Dictionary<FactKind, Moment[]> DefaultFacts() => new()
    {
        [FactKind.CaughtCall] = [Moment.Spot1],
        [FactKind.SlowestAhead] = [Moment.Spot1],
        [FactKind.GapAhead] = [Moment.Spot1],
        [FactKind.RaceMilestone] = [Moment.Spot1],
        [FactKind.Flags] = [Moment.OnChange],
        [FactKind.SessionChanged] = [Moment.OnChange],
        [FactKind.PaceCar] = [Moment.OnChange],
        [FactKind.FamiliarDrivers] = [Moment.Joining],
        [FactKind.SomaReady] = [Moment.OnChange],
        [FactKind.Connected] = [Moment.OnChange],
    };

    /// <summary>A fact added after the settings file was saved starts at its default, not off.</summary>
    private static Dictionary<FactKind, Moment[]> WithNewKinds(Dictionary<FactKind, Moment[]> facts)
    {
        var merged = new Dictionary<FactKind, Moment[]>(facts);
        foreach ((FactKind kind, Moment[] moments) in DefaultFacts())
        {
            merged.TryAdd(kind, moments);
        }
        return merged;
    }

    public IReadOnlyCollection<Moment> MomentsOf(FactKind kind) =>
        Facts.TryGetValue(kind, out Moment[]? moments) ? moments : [];

    public TrackSpots SpotsFor(int trackId) =>
        TrackSpots.TryGetValue(trackId, out TrackSpots? spots) ? spots : new TrackSpots();

    /// <summary>Rule 5: values from the page or a hand-edited file are clamped, never trusted.</summary>
    public SomaSettings Checked() => this with
    {
        ClearHoldS = Math.Clamp(double.IsFinite(ClearHoldS) ? ClearHoldS : Spotter.DefaultClearHoldS, 0, 2),
        StillThereS = Math.Clamp(double.IsFinite(StillThereS) ? StillThereS : Spotter.DefaultStillThereIntervalS, 0, 30),
        CountDropHoldS = Math.Clamp(double.IsFinite(CountDropHoldS) ? CountDropHoldS : Spotter.DefaultCountDropHoldS, 0, 2),
        RadioEffect = Math.Clamp(double.IsFinite(RadioEffect) ? RadioEffect : 0.5, 0, 1),
        Squelch = Math.Clamp(double.IsFinite(Squelch) ? Squelch : 0.5, 0, 1),
        Volume = Math.Clamp(double.IsFinite(Volume) ? Volume : 1, 0, 2),
        Facts = Facts.Count > 16 ? DefaultFacts() : WithNewKinds(Facts),
        TrackSpots = TrackSpots.Count > MaxTracks
            ? []
            : TrackSpots.ToDictionary(pair => pair.Key, pair => pair.Value.Checked()),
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
            // 12-08: "myCrossing" became spot 1 when the two track spots came in.
            string text = File.ReadAllText(path).Replace("\"myCrossing\"", "\"spot1\"", StringComparison.Ordinal);
            return (JsonSerializer.Deserialize<SomaSettings>(text, Json) ?? new SomaSettings()).Checked();
        }
        catch (JsonException e)
        {
            Log.Error($"settings file unreadable, using defaults: {path}", e);
            return new SomaSettings();
        }
    }
}
