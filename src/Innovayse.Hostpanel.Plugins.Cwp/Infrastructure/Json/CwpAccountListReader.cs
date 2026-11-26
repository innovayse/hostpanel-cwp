using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// Reads the reply to the account list call: a list of account entries under <c>msj</c>. An entry without a user name is
/// skipped, because an account the plugin cannot name is one the host cannot refer to. The server address is read only when
/// it is an IP address, so a placeholder word is never passed on as one. A server that holds no account answers an accepted
/// reply with a sentence, or nothing, where the list would be; that is an empty list, not an unreadable one. The panel
/// documents one such sentence, <c>no records exist</c>, which is the normal answer of an empty server; any other sentence
/// is read as an empty list too but is not recognised, so the caller can report it.
/// </summary>
internal static class CwpAccountListReader
{
    /// <summary>The state text the panel uses for a suspended account.</summary>
    private const string SuspendedState = "suspended";

    /// <summary>The sentence the panel documents for a server that holds no account, compared ignoring case.</summary>
    private const string NoRecordsSentence = "no records exist";

    /// <summary>The fixed phrase for a body that is not the panel's list; the body itself is never repeated.</summary>
    private const string NotAList = "The panel answered something that is not its account list.";

    /// <summary>Reads an account list body.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns>The accounts, empty when the panel accepted the call and sent no list, or <see langword="null"/> when the panel refused the call.</returns>
    /// <exception cref="InvalidOperationException">The body is not JSON, or an accepted reply holds something other than a list, a sentence or nothing where the list belongs.</exception>
    public static IReadOnlyList<CwpAccountDetail>? Read(string raw)
    {
        if (CwpReplyReader.ReadKind(raw) == CwpReplyKind.Refused)
        {
            return null;
        }

        using var document = JsonDocument.Parse(raw);

        // A server with no accounts answers its sentence in place of the list (the documented one is "no records exist"),
        // so any sentence is read as no accounts here; <see cref="IsRecognised"/> is what tells the
        // documented reply from the rest. Only a sentence, a null or no member at all is read as "no accounts": an object or a number is not something
        // the panel is known to send, and reading it as an empty list could let a terminate call count an account as gone.
        if (!document.RootElement.TryGetProperty(CwpWireFields.Message, out var payload) || payload.ValueKind is JsonValueKind.Null or JsonValueKind.String)
        {
            return [];
        }

        if (payload.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(NotAList);
        }

        var accounts = new List<CwpAccountDetail>();
        foreach (var entry in payload.EnumerateArray())
        {
            var user = entry.ValueKind == JsonValueKind.Object ? CwpJson.ReadString(entry, CwpWireFields.ListUser) : null;
            if (string.IsNullOrWhiteSpace(user))
            {
                continue;
            }

            var state = CwpJson.ReadString(entry, CwpWireFields.ListStatus);
            accounts.Add(new CwpAccountDetail(
                user,
                CwpJson.ReadString(entry, CwpWireFields.Domain) ?? string.Empty,
                string.Equals(state, SuspendedState, StringComparison.OrdinalIgnoreCase),
                CwpJson.ReadString(entry, CwpWireFields.PackageName))
            {
                IpAddress = ReadIpAddress(entry),
            });
        }

        return accounts;
    }

    /// <summary>
    /// Tells whether a reply is one the panel documents for the account list: the list itself, or the sentence of a server that
    /// holds no account. Any other reply is not recognised, so a caller can report it to an operator.
    /// </summary>
    /// <param name="raw">The response body.</param>
    /// <returns>
    /// <see langword="true"/> when the body is a JSON object with a list under <c>msj</c>, or with the documented
    /// <c>no records exist</c> sentence there.
    /// </returns>
    public static bool IsRecognised(string raw)
    {
        try
        {
            using var document = JsonDocument.Parse(raw);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(CwpWireFields.Message, out var payload)
                && (payload.ValueKind == JsonValueKind.Array
                    || (payload.ValueKind == JsonValueKind.String
                        && string.Equals(payload.GetString()?.Trim(), NoRecordsSentence, StringComparison.OrdinalIgnoreCase)));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Reads the server address of an entry.</summary>
    /// <param name="entry">The account entry.</param>
    /// <returns>The address as the panel wrote it, or <see langword="null"/> when it is absent, blank or not an IP address.</returns>
    private static string? ReadIpAddress(JsonElement entry)
    {
        var text = CwpJson.ReadString(entry, CwpWireFields.ListIpAddress)?.Trim();
        if (!IPAddress.TryParse(text, out var address))
        {
            return null;
        }

        // The parser also accepts a bare number or a short form such as "10" or "1.2" as an IPv4 address, which the panel
        // would never write for a server address, so only the four part spelling is taken.
        return address.AddressFamily == AddressFamily.InterNetwork && text!.Count(character => character == '.') != 3 ? null : text;
    }
}
