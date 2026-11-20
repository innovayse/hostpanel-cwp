using Innovayse.Hostpanel.Plugins.Cwp.Domain;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Domain;

/// <summary>How a saved limit setting overrides the documented default of a new account.</summary>
public sealed class CwpAccountDefaultsTests
{
    /// <summary>A positive whole number is used as saved.</summary>
    [Fact]
    public void Limit_PositiveWholeNumber_IsUsed()
    {
        CwpAccountDefaults.Limit("80", CwpAccountDefaults.DefaultProcessLimit).Should().Be(80);
    }

    /// <summary>An empty, zero, negative, fractional or non numeric setting falls back to the default.</summary>
    /// <param name="configured">The saved text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("1.5")]
    [InlineData("many")]
    [InlineData("99999999999")]
    public void Limit_AnythingElse_FallsBackToTheDefault(string? configured)
    {
        CwpAccountDefaults.Limit(configured, CwpAccountDefaults.DefaultOpenFileLimit).Should().Be(150);
    }

    /// <summary>The documented defaults are the ones the manifest announces.</summary>
    [Fact]
    public void Defaults_AreTheDocumentedOnes()
    {
        CwpAccountDefaults.DefaultProcessLimit.Should().Be(40);
        CwpAccountDefaults.DefaultOpenFileLimit.Should().Be(150);
        CwpAccountDefaults.InodeLimit.Should().Be(0);
    }
}
