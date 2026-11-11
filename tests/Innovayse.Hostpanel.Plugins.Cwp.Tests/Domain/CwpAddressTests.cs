using Innovayse.Hostpanel.Plugins.Cwp.Domain;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Domain;

/// <summary>How the addresses of a panel are spelled and how the sign-in page port is read.</summary>
public sealed class CwpAddressTests
{
    /// <summary>A host name and a port make an https address without a trailing slash.</summary>
    [Fact]
    public void BaseUrl_HostName_IsAnHttpsAddress()
    {
        CwpAddress.BaseUrl("panel.example.test", 2304, useSsl: true).Should().Be("https://panel.example.test:2304");
    }

    /// <summary>A server saved without SSL gets an http address.</summary>
    [Fact]
    public void BaseUrl_WithoutSsl_IsAnHttpAddress()
    {
        CwpAddress.BaseUrl("panel.example.test", 2304, useSsl: false).Should().Be("http://panel.example.test:2304");
    }

    /// <summary>A bare IPv6 address is bracketed, because its colons would otherwise read as the start of the port.</summary>
    [Fact]
    public void BaseUrl_BareIpv6Address_IsBracketed()
    {
        CwpAddress.BaseUrl("2001:db8::1", 2304, useSsl: true).Should().Be("https://[2001:db8::1]:2304");
    }

    /// <summary>An IPv6 address that is already bracketed is left as it is.</summary>
    [Fact]
    public void BaseUrl_BracketedIpv6Address_IsUnchanged()
    {
        CwpAddress.BaseUrl("[2001:db8::1]", 2304, useSsl: true).Should().Be("https://[2001:db8::1]:2304");
    }

    /// <summary>An empty host is refused instead of producing an address that points nowhere.</summary>
    /// <param name="host">The host.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BaseUrl_BlankHost_Throws(string host)
    {
        var act = () => CwpAddress.BaseUrl(host, 2304, useSsl: true);

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>A sign-in address is handed over only when it is https, has no user information and is on the server's own name or address.</summary>
    /// <param name="url">The address the panel returned.</param>
    /// <param name="expected">Whether it may be handed over.</param>
    [Theory]
    [InlineData("https://panel.example.test:2083/acme/?user_session=abc", true)]
    [InlineData("https://PANEL.example.test:2083/acme", true)]
    [InlineData("https://203.0.113.10:2083/acme", true)]
    [InlineData("http://panel.example.test:2083/acme", false)]
    [InlineData("https://elsewhere.example.net:2083/acme", false)]
    [InlineData("https://panel.example.test.evil.example.net/acme", false)]
    [InlineData("https://user:pass@panel.example.test:2083/acme", false)]
    [InlineData("/acme/?user_session=abc", false)]
    [InlineData("not an address", false)]
    public void IsOwnSessionUrl_OnlyHttpsOnTheServersOwnHost(string url, bool expected)
    {
        CwpAddress.IsOwnSessionUrl(url, "panel.example.test", "203.0.113.10").Should().Be(expected);
    }

    /// <summary>Internationalised host names are compared in their punycode form and IPv6 addresses without brackets.</summary>
    /// <param name="url">The address the panel returned.</param>
    /// <param name="hostname">The host name of the server.</param>
    /// <param name="ipAddress">The primary address of the server.</param>
    /// <param name="expected">Whether it may be handed over.</param>
    [Theory]
    [InlineData("https://xn--bcher-kva.example:2083/acme", "bücher.example", null, true)]
    [InlineData("https://bücher.example:2083/acme", "xn--bcher-kva.example", null, true)]
    [InlineData("https://xn--bcher-kva.example:2083/acme", "buecher.example", null, false)]
    [InlineData("https://[2001:db8::1]:2083/acme", "panel.example.test", "2001:db8::1", true)]
    [InlineData("https://[2001:db8::1]:2083/acme", "panel.example.test", "[2001:db8::1]", true)]
    [InlineData("https://[2001:db8::2]:2083/acme", "panel.example.test", "2001:db8::1", false)]
    public void IsOwnSessionUrl_ComparesInternationalisedNamesAndIpv6Addresses(string url, string hostname, string? ipAddress, bool expected)
    {
        CwpAddress.IsOwnSessionUrl(url, hostname, ipAddress).Should().Be(expected);
    }

    /// <summary>A saved whole number from 1 to 65535 is the sign-in page port.</summary>
    /// <param name="configured">The saved text.</param>
    /// <param name="expected">The port read.</param>
    [Theory]
    [InlineData("2222", 2222)]
    [InlineData("1", 1)]
    [InlineData("65535", 65535)]
    public void UserPanelPort_ValidNumber_IsUsed(string configured, int expected)
    {
        CwpAddress.UserPanelPort(configured).Should().Be(expected);
    }

    /// <summary>Anything that is not a port number falls back to the panel's default.</summary>
    /// <param name="configured">The saved text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("-5")]
    [InlineData("22.5")]
    public void UserPanelPort_NotAPort_IsTheDefault(string? configured)
    {
        CwpAddress.UserPanelPort(configured).Should().Be(CwpAddress.DefaultUserPanelPort);
    }
}
