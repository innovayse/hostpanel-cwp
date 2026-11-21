using Innovayse.Hostpanel.Plugins.Cwp.Domain;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Domain;

/// <summary>How an account the panel reported is shown to the host.</summary>
public sealed class CwpAccountDetailTests
{
    /// <summary>A domain the panel sent is passed on as it is.</summary>
    [Fact]
    public void ReportedDomain_DomainSent_IsTheDomain()
    {
        new CwpAccountDetail("acme", "acme.example.com", false, null).ReportedDomain.Should().Be("acme.example.com");
    }

    /// <summary>A domain the panel did not send is unknown, not an empty text.</summary>
    [Fact]
    public void ReportedDomain_NoDomain_IsNull()
    {
        new CwpAccountDetail("acme", string.Empty, false, null).ReportedDomain.Should().BeNull();
    }
}
