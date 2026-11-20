using System.Globalization;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>Reads members of the panel's JSON objects, tolerating the panel's habit of sending numbers as text.</summary>
internal static class CwpJson
{
    /// <summary>Reads a string member, tolerating a missing or non text value.</summary>
    /// <param name="entry">The JSON object holding the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is absent or not text.</returns>
    public static string? ReadString(JsonElement entry, string name)
    {
        return entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    /// <summary>Reads a whole number member the panel spells as a number or as text.</summary>
    /// <param name="entry">The JSON object holding the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The number, or <see langword="null"/> when the member is absent, negative or not a whole number.</returns>
    public static long? ReadWholeNumber(JsonElement entry, string name)
    {
        if (!entry.TryGetProperty(name, out var value))
        {
            return null;
        }

        var number = value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt64(out var direct) ? direct : (long?)null,
            JsonValueKind.String => long.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : (long?)null,
            _ => null,
        };
        return number is >= 0 ? number : null;
    }
}
