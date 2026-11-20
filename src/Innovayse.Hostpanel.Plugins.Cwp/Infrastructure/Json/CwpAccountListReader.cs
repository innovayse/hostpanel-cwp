using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// Reads the reply to the account list call: a list of account entries under <c>msj</c>. An entry without a user name is
/// skipped, because an account the plugin cannot name is one the host cannot refer to.
/// </summary>
internal static class CwpAccountListReader
{
    /// <summary>The state text the panel uses for a suspended account.</summary>
    private const string SuspendedState = "suspended";

    /// <summary>The fixed phrase for a body that is not the panel's list; the body itself is never repeated.</summary>
    private const string NotAList = "The panel answered something that is not its account list.";

    /// <summary>Reads an account list body.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns>The accounts, or <see langword="null"/> when the panel refused the call.</returns>
    /// <exception cref="InvalidOperationException">The body is not JSON, or an accepted reply holds no list.</exception>
    public static IReadOnlyList<CwpAccountDetail>? Read(string raw)
    {
        if (CwpReplyReader.ReadKind(raw) == CwpReplyKind.Refused)
        {
            return null;
        }

        using var document = JsonDocument.Parse(raw);
        if (!document.RootElement.TryGetProperty(CwpWireFields.Message, out var payload) || payload.ValueKind != JsonValueKind.Array)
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
                CwpJson.ReadString(entry, CwpWireFields.PackageName)));
        }

        return accounts;
    }
}
