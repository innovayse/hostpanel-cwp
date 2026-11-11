using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

/// <summary>The <c>msj</c> object of a session reply.</summary>
internal sealed record CwpSessionPayloadWire
{
    /// <summary>Gets one session entry per matched account.</summary>
    [JsonPropertyName("details")]
    public List<CwpSessionDetailWire>? Details { get; init; }
}
