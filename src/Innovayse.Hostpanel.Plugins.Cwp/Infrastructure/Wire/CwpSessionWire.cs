using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

/// <summary>
/// The reply to the session call. It has its own shape because this call answers with an object under <c>msj</c> where
/// every other call answers with a sentence, so reading it as the common reply fails.
/// </summary>
internal sealed record CwpSessionWire
{
    /// <summary>Gets the result status: <c>OK</c> on success.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;

    /// <summary>Gets the payload carrying one entry per requested account.</summary>
    [JsonPropertyName("msj")]
    public CwpSessionPayloadWire? Payload { get; init; }
}
