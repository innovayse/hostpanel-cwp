using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>Reads the panel API key out of the server record the host saved.</summary>
public static class CwpApiKey
{
    /// <summary>
    /// Picks the API key of a server. A server of the CWP7 module keeps it as the access key. A server saved under the
    /// legacy CentOS Web Panel module may hold it as the API token instead, so the token is used when no access key is saved.
    /// </summary>
    /// <param name="server">The server the host saved.</param>
    /// <returns>The access key, else the API token, or <see langword="null"/> when neither is saved or both are blank.</returns>
    public static string? Of(PanelServerConnection server)
    {
        if (!string.IsNullOrWhiteSpace(server.AccessHash))
        {
            return server.AccessHash;
        }

        return string.IsNullOrWhiteSpace(server.ApiToken) ? null : server.ApiToken;
    }
}
