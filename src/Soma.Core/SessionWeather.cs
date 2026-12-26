using System.Text.Json;

namespace Soma;

/// <summary>The weather at one moment with him in the car. <paramref name="WindFromRad"/>: where the wind comes from, 0 = north,
/// clockwise, the same north as <paramref name="HeadingRad"/> and the track map (checked 12-25 against two Road America
/// qualifyings: at full throttle the car gains less speed heading toward it). <paramref name="Rolling"/>: driving the track,
/// not stopped or on pit road.</summary>
internal readonly record struct WeatherSample(int Lap, double LapPct, bool Rolling, double HeadingRad, double WindFromRad, double WindKmh,
    double TrackC, double AirC, int Sky, double HumidityPercent, double Rain);

/// <summary>The wind over a stretch of time. <paramref name="FromDeg"/>: where it came from, 0 to 360; <paramref name="Shifting"/>:
/// it blew from all over, so that direction says little.</summary>
internal sealed record WeatherWind(double FromDeg, double Kmh, double LowKmh, double HighKmh, bool Shifting);

internal sealed record WeatherLap(int Lap, double TrackC, WeatherWind Wind);

/// <summary>The wind as the car meets it in a section: along the car (+ headwind, − tailwind) and across it.</summary>
internal sealed record WeatherSection(double AlongKmh, double AcrossKmh);

/// <summary>A session's weather for the Debrief (12-25, his: "session debrief needs to have weather information throughout on that
/// page"), while he was in the car. <paramref name="Skies"/>: iRacing's (0 clear to 3 overcast), in the order they came;
/// <paramref name="RunTrackC"/> and <paramref name="Sections"/> line up with the Debrief's runs and sections, null where he
/// has no reading.</summary>
internal sealed record SessionWeather(double TrackStartC, double TrackEndC, double AirC, double HumidityPercent, bool Rain,
    List<int> Skies, WeatherWind Wind, List<WeatherLap> Laps, List<double?> RunTrackC, List<WeatherSection?> Sections)
{
    public const double KmhPerMs = 3.6;

    /// <summary>Wind whose average, direction and all, is under this share of its average speed blew from all over (Claude's
    /// pick; the 20 min race at Road America, 12-24, has 0.98).</summary>
    private const double SteadyShare = 0.5;

    /// <summary>One moment's (12-25, the briefing: "you're in preparation instead of after the fact").</summary>
    public static SessionWeather? Now(WeatherSample? sample) => sample is { } s ? Of([s], [], []) : null;

    /// <summary>Null when he never drove.</summary>
    public static SessionWeather? Of(IReadOnlyList<WeatherSample> samples, IReadOnlyList<DebriefRun> runs, IReadOnlyList<DebriefSection> sections)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(sections);
        if (samples.Count == 0)
        {
            return null;
        }
        List<WeatherLap> laps = [.. samples.GroupBy(s => s.Lap).OrderBy(g => g.Key).Take(Debrief.MaxLaps)
            .Select(g => new WeatherLap(g.Key, g.Average(s => s.TrackC), WindOf([.. g])))];
        return new SessionWeather(samples[0].TrackC, samples[^1].TrackC, samples.Average(s => s.AirC), samples.Average(s => s.HumidityPercent),
            samples.Any(s => s.Rain > 0), [.. samples.Select(s => s.Sky).Distinct()], WindOf(samples), laps,
            [.. runs.Take(Debrief.MaxLaps).Select(r => TrackC([.. samples.Where(s => s.Lap >= r.FirstLap && s.Lap <= r.LastLap)]))],
            [.. sections.Take(SectionFinder.MaxSections).Select(s => SectionOf(samples, s))]);
    }

    private static double? TrackC(List<WeatherSample> samples) => samples.Count > 0 ? samples.Average(s => s.TrackC) : null;

    /// <summary>Directions averaged as arrows, not numbers: 350° and 10° make north, not south.</summary>
    private static WeatherWind WindOf(IReadOnlyList<WeatherSample> samples)
    {
        double north = samples.Average(s => s.WindKmh * Math.Cos(s.WindFromRad)), east = samples.Average(s => s.WindKmh * Math.Sin(s.WindFromRad));
        double speed = samples.Average(s => s.WindKmh), degrees = Math.Atan2(east, north) * 180 / Math.PI;
        return new WeatherWind(degrees < 0 ? degrees + 360 : degrees, speed, samples.Min(s => s.WindKmh), samples.Max(s => s.WindKmh),
            Shifting: speed > 0 && Math.Sqrt((north * north) + (east * east)) < speed * SteadyShare);
    }

    private static WeatherSection? SectionOf(IReadOnlyList<WeatherSample> samples, DebriefSection section)
    {
        List<WeatherSample> inside = [.. samples.Where(s => s.Rolling && section.Holds(s.LapPct))];
        return inside.Count == 0 ? null : new WeatherSection(
            inside.Average(s => s.WindKmh * Math.Cos(s.HeadingRad - s.WindFromRad)),
            inside.Average(s => Math.Abs(s.WindKmh * Math.Sin(s.HeadingRad - s.WindFromRad))));
    }
}

/// <summary>Reads a session's weather from its recording: races.db has no wind.</summary>
internal static class WeatherReader
{
    /// <summary>Rule 3: a day of samples, one a second.</summary>
    private const int MaxSamples = 90_000;

    /// <summary>Slower than this (36 km/h) he's stopped, spinning or crawling: the way he points isn't the track's.</summary>
    private const double RollingMs = 10;

    /// <summary>Empty when he didn't drive in that session.</summary>
    public static List<WeatherSample> Read(string recordingDir, long subSessionId, int sessionNum)
    {
        var samples = new List<WeatherSample>();
        SessionFrames.Read(recordingDir, subSessionId, sessionNum, onYaml: null, frame =>
        {
            if (samples.Count < MaxSamples && SampleOf(frame) is { } sample)
            {
                samples.Add(sample);
            }
        });
        return samples;
    }

    /// <summary>Null when the frame lacks the wind, the track's temperature or where he is.</summary>
    public static WeatherSample? SampleOf(JsonElement frame) =>
        RawJson.Double(frame, IrsdkVars.WindDir) is { } from && RawJson.Double(frame, IrsdkVars.WindVel) is { } wind
            && RawJson.Double(frame, IrsdkVars.TrackTempCrew) is { } track && RawJson.Double(frame, IrsdkVars.AirTemp) is { } air
            && RawJson.Double(frame, IrsdkVars.YawNorth) is { } heading && RawJson.Double(frame, IrsdkVars.LapDistPct) is { } pct
            && RawJson.Int(frame, IrsdkVars.Lap) is { } lap
            ? new WeatherSample(lap, pct, RawJson.Double(frame, IrsdkVars.Speed) > RollingMs && !RawJson.Bool(frame, IrsdkVars.OnPitRoad),
                heading, from, wind * SessionWeather.KmhPerMs, track, air, RawJson.Int(frame, IrsdkVars.Skies) ?? 0,
                (RawJson.Double(frame, IrsdkVars.RelativeHumidity) ?? 0) * 100, RawJson.Double(frame, IrsdkVars.Precipitation) ?? 0)
            : null;
}
