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
