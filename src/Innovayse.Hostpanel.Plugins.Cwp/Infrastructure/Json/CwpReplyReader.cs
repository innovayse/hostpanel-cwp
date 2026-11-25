using System.Net;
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

    /// <summary>The most characters of the panel's sentence that are kept for a log line.</summary>
    private const int MaxExcerptLength = 120;

    /// <summary>The most characters of the panel's sentence that are read for masking, so a huge body costs nothing.</summary>
    private const int MaxScanLength = 1024;

    /// <summary>
    /// The panel's wording for a refused key, compared ignoring case. The first group is the wording the plugin has met in
    /// practice, the second group the sentences the panel's documentation gives for an unknown key, an address that is not the
    /// key's origin and a disabled key. The phrases name the key or the address, so a sentence about an action or an account,
    /// "unauthorized action" and "access denied" included, stays an ordinary refusal.
    /// </summary>
    private static readonly string[] AccessMarkers =
    [
        "api key required", "invalid api key", "wrong api key", "missing api key", "api key is not valid", "api key not valid",
        "api_key required", "invalid api_key", "missing api_key", "ip not allowed", "ip is not allowed",
        "key does not exist", "unauthorized host", "key off",
    ];

    /// <summary>The panel's sentence for a call that names a user the panel does not hold, compared ignoring case.</summary>
    private const string AccountMissingMarker = "user does not exist";

    /// <summary>The members of an error reply that can hold the panel's sentence, in the order they are tried.</summary>
    private static readonly string[] ErrorMessageMembers = [CwpWireFields.Message, CwpWireFields.Result, CwpWireFields.ErrorMessage];

    /// <summary>Tells whether an HTTP status is the panel refusing the caller: unauthorized or forbidden.</summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <returns><see langword="true"/> for 401 and 403.</returns>
    public static bool IsAccessStatus(HttpStatusCode status)
    {
        return status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
    }

    /// <summary>
    /// Tells whether an answer is the panel refusing the API key, which it does with HTTP 401 or 403, or with its error
    /// status and a sentence about the key.
    /// </summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <param name="raw">The response body.</param>
    /// <param name="apiKey">The API key that was sent; it is masked if the panel's sentence repeats it.</param>
    /// <param name="excerpt">
    /// The panel's sentence for a log line when the answer is a refusal of the key: short, on one line and without the key,
    /// empty when the panel sent none. Empty otherwise.
    /// </param>
    /// <returns><see langword="true"/> when the panel refused the key.</returns>
    public static bool TryReadAccessRefusal(HttpStatusCode status, string raw, string apiKey, out string excerpt)
    {
        var message = ReadErrorMessage(raw);
        var refused = IsAccessStatus(status)
            || (message is not null && AccessMarkers.Any(marker => message.Contains(marker, StringComparison.OrdinalIgnoreCase)));

        excerpt = refused ? Excerpt(message ?? string.Empty, apiKey) : string.Empty;
        return refused;
    }

    /// <summary>
    /// Reads the sentence of an error reply for a log line, for a call whose failure is not a refused key but must still be
    /// explainable to an operator.
    /// </summary>
    /// <param name="raw">The response body.</param>
    /// <param name="apiKey">The API key that was sent; it is masked if the panel's sentence repeats it.</param>
    /// <returns>The sentence, short, on one line and without the key, or an empty text when the body is not an error reply with one.</returns>
    public static string ReadErrorExcerpt(string raw, string apiKey)
    {
        var message = ReadErrorMessage(raw);
        return message is null ? string.Empty : Excerpt(message, apiKey);
    }

    /// <summary>
    /// Reads the sentence of a reply for a log line whatever its status, for a call whose answer is neither the data it was
    /// asked for nor an error the plugin knows, so an operator can see what the panel sent instead.
    /// </summary>
    /// <param name="raw">The response body.</param>
    /// <param name="apiKey">The API key that was sent; it is masked if the panel's sentence repeats it.</param>
    /// <returns>The sentence, short, on one line and without the key, or an empty text when the body is not JSON or holds none.</returns>
    public static string ReadSentenceExcerpt(string raw, string apiKey)
    {
        using var document = Parse(raw);
        var message = document is null ? null : ReadSentence(document.RootElement);
        return message is null ? string.Empty : Excerpt(message, apiKey);
    }

    /// <summary>
    /// Tells whether an answer is the panel saying that the user the call named does not exist. That is an answer about the
    /// account, so it is settled without reading the account list, and it is never a refusal of the key.
    /// </summary>
    /// <param name="raw">The response body.</param>
    /// <returns><see langword="true"/> for an error reply whose sentence is "user does not exist", ignoring case.</returns>
    public static bool IsAccountMissing(string raw)
    {
        return ReadErrorMessage(raw)?.Contains(AccountMissingMarker, StringComparison.OrdinalIgnoreCase) == true;
    }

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

    /// <summary>Reads the sentence of an error reply: a status other than success next to a text in <c>msj</c>.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns>The sentence, or <see langword="null"/> when the body is not an error reply with one.</returns>
    private static string? ReadErrorMessage(string raw)
    {
        using var document = Parse(raw);
        if (document is null || document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var root = document.RootElement;
        if (!root.TryGetProperty(CwpWireFields.Status, out var status) || status.ValueKind != JsonValueKind.String || IsOk(status.GetString()))
        {
            return null;
        }

        return ReadSentence(root);
    }

    /// <summary>Reads the sentence of a reply, whatever its status.</summary>
    /// <param name="root">The root of the reply.</param>
    /// <returns>The first of <c>msj</c>, <c>result</c> and <c>message</c> that holds text, or <see langword="null"/> when the root is not an object or none does.</returns>
    private static string? ReadSentence(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // The documentation puts the sentence of an error in msj, result or message, depending on the call.
        foreach (var member in ErrorMessageMembers)
        {
            if (root.TryGetProperty(member, out var message) && message.ValueKind == JsonValueKind.String)
            {
                return message.GetString();
            }
        }

        return null;
    }

    /// <summary>Shortens the panel's sentence for a log line: the key masked in every form, control characters turned to spaces, and a length cap.</summary>
    /// <param name="message">The panel's sentence.</param>
    /// <param name="apiKey">The API key that was sent.</param>
    /// <returns>The excerpt.</returns>
    private static string Excerpt(string message, string apiKey)
    {
        var scanned = message.Length <= MaxScanLength ? message : message[..MaxScanLength];
        var masked = CwpSecretMask.Apply(scanned, apiKey);
        var line = new string(masked.Select(character => char.IsControl(character) ? ' ' : character).ToArray()).Trim();
        return line.Length <= MaxExcerptLength ? line : line[..MaxExcerptLength];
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
