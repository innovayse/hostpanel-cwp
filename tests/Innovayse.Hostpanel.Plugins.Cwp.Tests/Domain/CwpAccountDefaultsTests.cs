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
        CwpAccountDefaults.DefaultInodeLimit.Should().Be(0);
    }

    /// <summary>The inode limit is a whole number of zero or more, and zero is a value.</summary>
    /// <param name="configured">The saved text.</param>
    /// <param name="expected">The limit read.</param>
    [Theory]
    [InlineData("250000", 250000)]
    [InlineData("0", 0)]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("-1", 0)]
    [InlineData("1.5", 0)]
    [InlineData("lots", 0)]
    public void InodeLimit_IsAWholeNumberOrTheDefault(string? configured, int expected)
    {
        CwpAccountDefaults.InodeLimit(configured).Should().Be(expected);
    }

    /// <summary>A switch is on only for the text true, in any case.</summary>
    /// <param name="configured">The saved text.</param>
    /// <param name="expected">Whether the switch is on.</param>
    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("false", false)]
    [InlineData("yes", false)]
    [InlineData("1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Switch_IsOnOnlyForTrue(string? configured, bool expected)
    {
        CwpAccountDefaults.Switch(configured).Should().Be(expected);
    }
}
