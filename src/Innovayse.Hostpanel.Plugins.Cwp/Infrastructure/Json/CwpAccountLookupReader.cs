using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// Reads the reply to an account detail call. The account is under <c>msj</c>, as one object or as a list of objects. Only
/// the success status with a readable payload is trusted: a refusal or an error page is
/// <see cref="CwpAccountLookup.Unknown"/>, never "not found", so a failed lookup cannot make a caller believe an account is gone.
/// </summary>
internal static class CwpAccountLookupReader
{
    /// <summary>Reads an account detail body.</summary>
    /// <param name="raw">The response body.</param>
    /// <param name="username">The account that was asked about.</param>
    /// <returns>The lookup answer.</returns>
    public static CwpAccountLookup Read(string raw, string username)
    {
        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(CwpWireFields.Status, out var status)
                || status.ValueKind != JsonValueKind.String
                || !CwpReplyReader.IsOk(status.GetString())
                || !root.TryGetProperty(CwpWireFields.Message, out var payload))
            {
                return CwpAccountLookup.Unknown;
            }

            return payload.ValueKind switch
            {
                JsonValueKind.Object => Match(payload, username),
                JsonValueKind.Array => MatchAny(payload, username),
                _ => CwpAccountLookup.Unknown,
            };
        }
        catch (JsonException)
        {
            return CwpAccountLookup.Unknown;
        }
    }

    /// <summary>Matches one payload object against the asked user name.</summary>
    /// <param name="entry">The payload object.</param>
    /// <param name="username">The account that was asked about.</param>
    /// <returns>Found when the entry is that account, otherwise not found.</returns>
    private static CwpAccountLookup Match(JsonElement entry, string username)
    {
        var user = ReadString(entry, CwpWireFields.User);
        if (user is null || !string.Equals(user, username, StringComparison.OrdinalIgnoreCase))
        {
            return CwpAccountLookup.NotFound;
        }

        var suspended = entry.TryGetProperty(CwpWireFields.Suspended, out var flag) && IsFlagSet(flag);
        var detail = new CwpAccountDetail(
            user,
            ReadString(entry, CwpWireFields.Domain) ?? string.Empty,
            suspended,
            ReadString(entry, CwpWireFields.Package));
        return CwpAccountLookup.Found(detail);
    }

    /// <summary>Matches a list payload against the asked user name.</summary>
    /// <param name="entries">The payload list.</param>
    /// <param name="username">The account that was asked about.</param>
    /// <returns>Found when any entry is that account, otherwise not found.</returns>
    private static CwpAccountLookup MatchAny(JsonElement entries, string username)
    {
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var match = Match(entry, username);
            if (match.Outcome == CwpLookupOutcome.Found)
            {
                return match;
            }
        }

        return CwpAccountLookup.NotFound;
    }

    /// <summary>Reads a string member, tolerating a missing or non text value.</summary>
    /// <param name="entry">The JSON object holding the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is absent or not text.</returns>
    private static string? ReadString(JsonElement entry, string name)
    {
        return entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    /// <summary>Reads a flag the panel spells as a number, a string or a boolean.</summary>
    /// <param name="value">The JSON value holding the flag.</param>
    /// <returns>
    /// <see langword="true"/> for <c>1</c>, <c>"1"</c>, <c>"yes"</c>, <c>"true"</c> and <c>true</c>; anything else,
    /// an absent value included, is <see langword="false"/>.
    /// </returns>
    private static bool IsFlagSet(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt32(out var number) && number == 1,
            JsonValueKind.String => value.GetString() is { } text
                && (text == "1"
                    || text.Equals("yes", StringComparison.OrdinalIgnoreCase)
                    || text.Equals("true", StringComparison.OrdinalIgnoreCase)),
            JsonValueKind.True => true,
            _ => false,
        };
    }
}
