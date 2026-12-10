using System.Text.Json;

namespace Soma;

/// <summary>Reads any recorded var from a raw frame; null (or false) when the frame lacks it or it has
/// another type. The race database reads vars the calls don't, so nothing here is required.</summary>
internal static class RawJson
{
    public static double? Double(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : null;

    public static int? Int(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int v) ? v : null;

    public static long? Long(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out long v) ? v : null;

    public static bool Bool(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.True;

    public static double? DoubleAt(JsonElement root, string name, int idx) =>
        At(root, name, idx) is { ValueKind: JsonValueKind.Number } e ? e.GetDouble() : null;

    public static int? IntAt(JsonElement root, string name, int idx) =>
        At(root, name, idx) is { ValueKind: JsonValueKind.Number } e && e.TryGetInt32(out int v) ? v : null;

    public static long? LongAt(JsonElement root, string name, int idx) =>
        At(root, name, idx) is { ValueKind: JsonValueKind.Number } e && e.TryGetInt64(out long v) ? v : null;

    public static bool BoolAt(JsonElement root, string name, int idx) =>
        At(root, name, idx) is { ValueKind: JsonValueKind.True };

    /// <summary>The length of a per-car array; 0 when missing.</summary>
    public static int Length(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.Array ? e.GetArrayLength() : 0;

    private static JsonElement? At(JsonElement root, string name, int idx)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(idx);
        return root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.Array && idx < e.GetArrayLength()
            ? e[idx] : null;
    }
}
