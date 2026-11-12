using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Domain;

/// <summary>The records that carry a secret print it masked, so a log line or an exception message cannot reveal it.</summary>
public sealed class CwpSecretPrintingTests
{
    /// <summary>The connection prints its addresses but not its key.</summary>
    [Fact]
    public void Connection_ToString_MasksTheKey()
    {
        var connection = new CwpConnection(
            "https://panel.example.test:2304",
            "key-value-0001",
            "https://panel.example.test:2083",
            CwpSamples.Server());

        var printed = connection.ToString();

        printed.Should().Contain("https://panel.example.test:2304").And.NotContain("key-value-0001");
    }

    /// <summary>The new account prints its details but not its password.</summary>
    [Fact]
    public void NewAccount_ToString_MasksThePassword()
    {
        var account = new CwpNewAccount(
            "example.com", "acme", "pass-value-0001", "default", "owner@example.com", 0, 40, 150, "203.0.113.10");

        var printed = account.ToString();

        printed.Should().Contain("acme").And.NotContain("pass-value-0001");
    }

    /// <summary>The placeholder address is the user name at the reserved domain.</summary>
    [Fact]
    public void PlaceholderEmail_IsTheUserAtTheReservedDomain()
    {
        CwpAccountDefaults.PlaceholderEmail("acme", CwpAccountDefaults.TerminatedEmailDomain).Should().Be("acme@terminated.local");
    }
}
