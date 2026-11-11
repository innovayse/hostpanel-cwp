using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>Reads the reply to a session call and picks the address of exactly the account that was asked for.</summary>
internal static class CwpSessionReader
{
    /// <summary>Reads a session body.</summary>
    /// <param name="raw">The response body.</param>
    /// <param name="username">The account the session was asked for.</param>
    /// <returns>
    /// The sign-in address, or <see langword="null"/> when the body is a refusal or an error page, or holds no session for
    /// this account. The entry must be the account that was asked about, not merely the first one the panel returned: a
    /// server that answered about somebody else must not hand this caller a session on their panel.
    /// </returns>
    public static string? ReadUrl(string raw, string username)
    {
        var session = TryDeserialize(raw);
        if (session is null || !CwpReplyReader.IsOk(session.Status))
        {
            return null;
        }

        var detail = session.Payload?.Details?
            .Find(entry => string.Equals(entry.User, username, StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(detail?.Url) ? null : detail.Url;
    }

    /// <summary>Deserializes a session body, answering nothing when it is not that shape.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns>The parsed reply, or <see langword="null"/> when it could not be read.</returns>
    private static CwpSessionWire? TryDeserialize(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<CwpSessionWire>(raw);
        }
        catch (JsonException)
        {
            // An error from this endpoint arrives as `msj: "<sentence>"`, which is this model's object member holding a
            // string. That is a refusal to report, not a fault to raise.
            return null;
        }
    }
}
