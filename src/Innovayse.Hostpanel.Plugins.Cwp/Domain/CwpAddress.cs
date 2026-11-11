using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>Builds the addresses a panel answers on, so every call spells them the same way.</summary>
public static class CwpAddress
{
    /// <summary>The port of the panel's API when the server has none saved.</summary>
    public const int DefaultApiPort = 2304;

    /// <summary>The port of the account owners' sign-in page when the plugin setting names none.</summary>
    public const int DefaultUserPanelPort = 2083;

    /// <summary>The lowest port number.</summary>
    private const int MinPort = 1;

    /// <summary>The highest port number.</summary>
    private const int MaxPort = 65535;

    /// <summary>Builds the base URL of a panel endpoint, without a trailing slash.</summary>
    /// <param name="host">The host name or address of the server. A bare IPv6 address is written in brackets in the URL.</param>
    /// <param name="port">The port the endpoint answers on.</param>
    /// <param name="useSsl"><see langword="true"/> for an <c>https</c> address, <see langword="false"/> for <c>http</c>.</param>
    /// <returns>The URL, for example <c>https://panel.example.com:2304</c> or <c>https://[2001:db8::1]:2304</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="host"/> is empty or white space.</exception>
    public static string BaseUrl(string host, int port, bool useSsl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        // A bare IPv6 literal contains colons, which a URL would read as the start of the port; only a
        // literal that is not bracketed yet is wrapped, so a caller that already brackets it is unchanged.
        var needsBrackets = !host.StartsWith('[')
            && IPAddress.TryParse(host, out var address)
            && address.AddressFamily == AddressFamily.InterNetworkV6;
        var scheme = useSsl ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
        var authority = needsBrackets ? $"[{host}]" : host;
        return string.Create(CultureInfo.InvariantCulture, $"{scheme}://{authority}:{port}");
    }

    /// <summary>
    /// Tells whether a sign-in address the panel returned may be handed to a client: absolute, <c>https</c>, without user
    /// information, and on one of the server's own names. A panel that answered with an address on another host must not
    /// send a client there.
    /// </summary>
    /// <param name="url">The address the panel returned.</param>
    /// <param name="hostname">The host name of the server.</param>
    /// <param name="ipAddress">The primary address of the server, or <see langword="null"/> when only the host name is known.</param>
    /// <returns><see langword="true"/> when the address may be handed over.</returns>
    public static bool IsOwnSessionUrl(string url, string hostname, string? ipAddress)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        var host = Normalise(uri.IdnHost);
        return host == Normalise(hostname) || (ipAddress is not null && host == Normalise(ipAddress));
    }

    /// <summary>Reads the port of the sign-in page from the saved plugin setting.</summary>
    /// <param name="configured">The saved text, or <see langword="null"/> when the setting is empty.</param>
    /// <returns>The saved port when it is a whole number from 1 to 65535, otherwise <see cref="DefaultUserPanelPort"/>.</returns>
    public static int UserPanelPort(string? configured)
    {
        var valid = int.TryParse(configured, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            && port is >= MinPort and <= MaxPort;
        return valid ? port : DefaultUserPanelPort;
    }

    /// <summary>Writes a host in the form two names are compared in: ASCII (punycode), lower case, without IPv6 brackets.</summary>
    /// <param name="host">The host name or address.</param>
    /// <returns>The comparable form, or the lower case text itself when it cannot be converted.</returns>
    private static string Normalise(string host)
    {
        var bare = host.Trim().Trim('[', ']');
        try
        {
            return new IdnMapping().GetAscii(bare).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return bare.ToLowerInvariant();
        }
    }
}
