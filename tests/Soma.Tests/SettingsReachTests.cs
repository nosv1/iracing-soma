using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Soma.App;

namespace Soma.Tests;

/// <summary>A setting the page shows and settings.json keeps, but no line in <see cref="Pipeline.ApplyTuning"/>
/// copies to what uses it, fails quietly: the call keeps its default (12-18, his "anything gross?"). Each setting is
/// changed alone, as the page would send it, and something in the player, the call queue or the spotter must
/// move. The ones read somewhere else say where.</summary>
public class SettingsReachTests
{
    /// <summary>Settings not copied by ApplyTuning, and who reads them. A name here that isn't a setting fails.</summary>
    private static readonly Dictionary<string, string> ReadElsewhere = new()
    {
        ["spotterVoice"] = "Program.OnSettingsChanged (the voices)",
        ["engineerVoice"] = "Program.OnSettingsChanged (the voices)",
        ["spotterSpeed"] = "Program.OnSettingsChanged (the voices)",
        ["engineerSpeed"] = "Program.OnSettingsChanged (the voices)",
        ["voiceThreads"] = "Program.LoadVoice (Kokoro's threads, when Soma starts; A3, 12-23)",
        ["questionThreads"] = "Program.StartHearing (Whisper's threads, when Soma starts; his, 01-01)",
        ["radioEffect"] = "Program.ApplySound",
        ["squelch"] = "Program.ApplySound",
        ["volume"] = "Program.ApplySound",
        ["facts"] = "the scheduler, each frame (MomentsOf)",
        ["lapPriority"] = "the scheduler, each frame",
        ["trackSpots"] = "the scheduler, each frame (SpotsFor)",
        ["straightFlatDegS"] = "the call windows, each frame",
        ["trafficS"] = "Pipeline.WatchTraffic, each frame (short lap calls, 12-25)",
        ["strategy"] = "the briefing (its strategy rows); live, only a saved plan sets the fill (12-19)",
        ["strategyConfirmed"] = "Pipeline, the strategy reminder (the briefing's)",
        ["strategyCosted"] = "the briefing (its costed rows, 12-29); live, only a saved costed plan prices the tyres",
        ["racePlans"] = "Pipeline.Handle, each frame (the briefing's)",
        ["trackTurns"] = "the Track tab and the Debrief map",
        ["trackSections"] = "the Track tab and the Debrief's Sections table",
        ["questionButtons"] = "QuestionMic, every 20 ms of the mic (the question key, 12-27)",
        ["questionMicName"] = "QuestionMic, every 5 s (which mic, 12-27)",
        ["asks"] = "the Ask tab, and Pipeline's answers now (AskRequests, 12-28)",
        ["noteWord"] = "AskedAloud, each clip heard (Hearing.Read), and Whisper's prompt (12-30)",
        ["unknown"] = "nobody: settings from a newer Soma, saved back as they were",
        ["qualiExitBufferS"] = "the briefing's sums (BriefingSource)",
        ["fuelCostSPerKg"] = "the Debrief tab, and the briefing's tyre plan until the fuel plan measures it",
        ["savingLapPercent"] = "the briefing's pace and burn, and the live priors from them (12-29)",
        ["fastestClassRacePercent"] = "the briefing's Fastest class lap from qualifying (BriefingSource, 01-01)",
        ["debriefSlowPercent"] = "the Debrief tab, and the briefing's run plans (one definition of a run)",
        ["runMinLaps"] = "the briefing's run plans (BriefingSource)",
        ["fuelPlanGapKg"] = "the briefing's run plans (BriefingSource)",
        ["tyrePlanMinLaps"] = "the briefing's run plans (BriefingSource)",
        ["runPlanKnown"] = "the briefing's run plans (BriefingSource)",
    };

    [Fact]
    public void ReadElsewhereNamesRealSettings()
    {
        List<string> stale = [.. ReadElsewhere.Keys.Where(k => !SettingKeys().Contains(k))];
        Assert.True(stale.Count == 0, $"not settings: {string.Join(", ", stale)}");
    }

    [Fact]
    public void TheSameSettingsReachTheSameState() =>
        Assert.Equal(Reached(new SomaSettings()), Reached(new SomaSettings()));

    [Fact]
    public void EverySettingReachesWhatUsesIt()
    {
        SomaSettings defaults = new SomaSettings().Checked();
        string before = Reached(defaults);
        List<string> unreached = [];
        foreach (string key in SettingKeys().Where(k => !ReadElsewhere.ContainsKey(k)))
        {
            SomaSettings changed = Changed(defaults, key);
            if (Reached(changed) == before)
            {
                unreached.Add(key);
            }
        }
        Assert.True(unreached.Count == 0, $"no line in Pipeline.ApplyTuning uses: {string.Join(", ", unreached)}");
    }

    private static HashSet<string> SettingKeys() =>
        [.. typeof(SomaSettings).GetProperties().Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name))];

    /// <summary>One setting moved off its default, through JSON and <see cref="SomaSettings.Checked"/> as the
    /// page's save goes: the first nudge the clamps keep.</summary>
    private static SomaSettings Changed(SomaSettings from, string key)
    {
        JsonObject json = JsonSerializer.SerializeToNode(from, SettingsStore.Json)!.AsObject();
        string was = json[key]!.ToJsonString();
        foreach (JsonNode nudge in Nudges(json[key]!))
        {
            json[key] = nudge;
            SomaSettings next = JsonSerializer.Deserialize<SomaSettings>(json, SettingsStore.Json)!.Checked();
            JsonNode kept = JsonSerializer.SerializeToNode(next, SettingsStore.Json)!.AsObject()[key]!;
            if (kept.ToJsonString() != was)
            {
                return next;
            }
        }
        throw new InvalidOperationException($"no nudge moves {key} off {was}: add one to Nudges, or list it in ReadElsewhere");
    }

    private static IEnumerable<JsonNode> Nudges(JsonNode value)
    {
        if (value is JsonArray marks)
        {
            int[] now = [.. marks.Select(m => m!.GetValue<int>())];
            return [new JsonArray([.. now.Skip(1).Select(m => (JsonNode)m)]), new JsonArray(7), new JsonArray(7, 3)];
        }
        if (value.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
        {
            return [JsonValue.Create(!value.GetValue<bool>())];
        }
        if (value.GetValueKind() != JsonValueKind.Number)
        {
            return [];
        }
        // Whole steps first: an int setting takes only those (a range of one value has no nudge and fails above).
        double d = value.GetValue<double>();
        double[] steps = [1, -1, 0.5, -0.5, 0.05, -0.05];
        return steps.Select(s => (JsonNode)JsonValue.Create(Math.Round(d + s, 4)));
    }

    /// <summary>Everything a fresh player, call queue and spotter show after these settings, on a road course and
    /// an oval, with the milestones armed (they wait for the next session).</summary>
    private static string Reached(SomaSettings settings)
    {
        var text = new StringBuilder();
        foreach (bool oval in new[] { false, true })
        {
            var player = new Player(new SomaSettings().Milestones());
            var queue = new WindowQueue();
            var spotter = new Spotter();
            Pipeline.ApplyTuning(settings, player, queue, spotter);
            Pipeline.ApplyRanges(settings, oval, player);
            player.HandleSessionChange();
            text.Append(Shown(player)).Append(Shown(queue)).Append(Shown(spotter));
            foreach (PropertyInfo part in typeof(Player).GetProperties().Where(IsPart))
            {
                if (part.GetValue(player) is { } value)
                {
                    text.Append(Shown(value));
                }
            }
        }
        return text.ToString();
    }

    private static bool IsPart(PropertyInfo p) =>
        p.PropertyType.Assembly == typeof(Player).Assembly && p.PropertyType.IsClass && p.GetIndexParameters().Length == 0;

    private static string Shown(object part)
    {
        var text = new StringBuilder();
        foreach (PropertyInfo p in part.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && !IsPart(p)))
        {
            text.Append(part.GetType().Name).Append('.').Append(p.Name).Append('=').Append(Value(p.GetValue(part))).Append('\n');
        }
        return text.ToString();
    }

    private static string Value(object? value) => value switch
    {
        null => "null",
        string s => s,
        IEnumerable items => "[" + string.Join(",", items.Cast<object?>().Take(100).Select(i => i is IEnumerable and not string ? "[..]" : Value(i))) + "]",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };
}
