using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// The one place a reply of the panel is turned into a <see cref="CwpReplyKind"/>. The panel answers errors with HTTP 200
/// and sometimes with an HTML page, so a body that is not the panel's JSON is not a refusal: it says nothing about the
/// account, and reading it raises an exception instead of a verdict.
/// </summary>
internal static class CwpReplyReader
{
    /// <summary>The status a successful reply carries.</summary>
    private const string OkStatus = "OK";

    /// <summary>The fixed phrase for an empty body; the body itself is never repeated.</summary>
    private const string EmptyBody = "The panel answered an empty body.";

    /// <summary>The fixed phrase for a body that is not the panel's JSON; the body itself is never repeated.</summary>
    private const string NotPanelApi = "The panel answered something that is not its API.";

    /// <summary>Tells whether a status is the one that means success, ignoring case.</summary>
    /// <param name="status">The status of a reply.</param>
    /// <returns><see langword="true"/> for <c>OK</c>.</returns>
    public static bool IsOk(string? status)
    {
        return string.Equals(status, OkStatus, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads the verdict of a reply.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns><see cref="CwpReplyKind.Accepted"/> for the success status, otherwise <see cref="CwpReplyKind.Refused"/>.</returns>
    /// <exception cref="InvalidOperationException">The body is empty, is not JSON, or has no status.</exception>
    public static CwpReplyKind ReadKind(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(EmptyBody);
        }

        using var document = Parse(raw) ?? throw new InvalidOperationException(NotPanelApi);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(CwpWireFields.Status, out var status)
            || status.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException(NotPanelApi);
        }

        return IsOk(status.GetString()) ? CwpReplyKind.Accepted : CwpReplyKind.Refused;
    }

    /// <summary>Parses a body, answering nothing for text that is not JSON.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns>The document, or <see langword="null"/> when the body is not JSON.</returns>
    private static JsonDocument? Parse(string raw)
    {
        try
        {
            return JsonDocument.Parse(raw);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
