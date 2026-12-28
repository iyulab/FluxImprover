namespace FluxImprover.Utilities;

using System.Globalization;
using System.Text.Json;

/// <summary>
/// Reads the fields of a judging model's JSON reply. A field that is absent or unreadable is <c>null</c>, so that a reply
/// without a verdict is never mistaken for a bad one.
/// </summary>
internal static class JudgeReply
{
    /// <summary>A number, or a string holding one (<c>"0.8"</c>).</summary>
    public static double? Number(JsonElement owner, string name)
    {
        if (owner.ValueKind != JsonValueKind.Object || !owner.TryGetProperty(name, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && double.IsFinite(number) => number,
            _ => null
        };
    }

    /// <summary><c>true</c> / <c>false</c>, or a string holding one of them.</summary>
    public static bool? Boolean(JsonElement owner, string name)
    {
        if (owner.ValueKind != JsonValueKind.Object || !owner.TryGetProperty(name, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.GetString(), out var flag) => flag,
            _ => null
        };
    }

    public static string? Text(JsonElement owner, string name)
        => owner.ValueKind == JsonValueKind.Object && owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
