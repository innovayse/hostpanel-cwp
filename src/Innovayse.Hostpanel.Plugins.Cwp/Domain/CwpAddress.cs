using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The panel addresses the plugin judges itself: the sign-in links it may hand over and the port of the sign-in page. The API address is built by the SDK's <c>PanelServerAddress</c>.</summary>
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
