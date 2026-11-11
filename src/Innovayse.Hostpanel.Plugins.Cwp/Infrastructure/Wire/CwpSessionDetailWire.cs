using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

/// <summary>One account's freshly issued control panel session.</summary>
internal sealed record CwpSessionDetailWire
{
    /// <summary>Gets the user name the session belongs to.</summary>
    [JsonPropertyName("user")]
    public string User { get; init; } = string.Empty;

    /// <summary>
    /// Gets the ready to open address with the session token in it. It is used as the panel sends it rather than
    /// rebuilt, because the panel composes it against its own host name and port, which need not be the address the API
    /// was called on.
    /// </summary>
    [JsonPropertyName("url")]
    public string Url { get; init; } = string.Empty;
}
