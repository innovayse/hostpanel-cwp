using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>Invented servers, services and contexts the tests hand to the plugin. Nothing here works anywhere.</summary>
public static class CwpSamples
{
    /// <summary>The API key of the sample server.</summary>
    public const string ApiKey = "test-api-key-0001";

    /// <summary>The password of the sample account.</summary>
    public const string Password = "Sample-pass-0001";

    /// <summary>The user name of the sample account, also its reference.</summary>
    public const string Username = "acme";

    /// <summary>The domain of the sample account.</summary>
    public const string DomainName = "example.com";

    /// <summary>The host name of the sample server.</summary>
    public const string Hostname = "panel.example.test";

    /// <summary>The primary address of the sample server.</summary>
    public const string IpAddress = "203.0.113.10";

    /// <summary>Builds the sample server.</summary>
    /// <param name="port">The saved API port, or <see langword="null"/> for the plugin's default.</param>
    /// <param name="useSsl">Whether the panel's API is reached over HTTPS.</param>
    /// <param name="accessHash">The saved API key, or <see langword="null"/> for a server with none.</param>
    /// <param name="apiToken">The saved API token, or <see langword="null"/> for a server with none.</param>
    /// <param name="ipAddress">The saved primary address, or <see langword="null"/> for a server with only a host name.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(
        int? port = null,
        bool useSsl = true,
        string? accessHash = ApiKey,
        string? apiToken = null,
        string? ipAddress = IpAddress)
    {
        return new PanelServerConnection(1, "sample-cwp", Hostname, ipAddress, port, useSsl, null, accessHash, apiToken);
    }

    /// <summary>Builds the sample service.</summary>
    /// <param name="reference">The reference the host keeps, or <see langword="null"/> when the service has no account.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference = Username)
    {
        return new PanelService(7, reference);
    }

    /// <summary>Builds the context of an operation on the sample account.</summary>
    /// <param name="reference">The reference the host keeps, or <see langword="null"/> when the service has no account.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext Account(string? reference = Username)
    {
        return new PanelAccountContext(Server(), Service(reference));
    }

    /// <summary>Builds the context of a create.</summary>
    /// <param name="clientEmail">The client's address, or <see langword="null"/> when the host has none.</param>
    /// <returns>The context.</returns>
    public static PanelCreateAccountContext CreateContext(string? clientEmail = "owner@example.com")
    {
        return new PanelCreateAccountContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", clientEmail, "Sample Client"),
            new PanelPackage("default"),
            DomainName,
            Username,
            Password);
    }
}
