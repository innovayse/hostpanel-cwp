using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How the reply to the package list call is read: a refusal is not an empty list, and an unreadable body is not a refusal.</summary>
public sealed class CwpPackageListReaderTests
{
    /// <summary>Each named package is read once with its limits in bytes and counts; a zero limit is no limit.</summary>
    [Fact]
    public void Read_List_ReturnsTheNamedPackagesOnce()
    {
        var packages = CwpPackageListReader.Read(PanelBodies.PackageList)!;

        packages.Select(package => package.Name).Should().Equal("default", "unlimited");
        packages[0].DiskLimitBytes.Should().Be(20000L * 1024 * 1024);
        packages[0].BandwidthLimitBytes.Should().Be(100000L * 1024 * 1024);
        packages[0].MailboxesLimit.Should().Be(10);
        packages[0].DatabasesLimit.Should().Be(5);
        packages[0].DomainsLimit.Should().Be(3);
        packages[1].DomainsLimit.Should().BeNull("zero is no limit");
        packages[1].DiskLimitBytes.Should().BeNull();
        packages[1].BandwidthLimitBytes.Should().BeNull();
        packages[1].MailboxesLimit.Should().BeNull();
        packages[1].DatabasesLimit.Should().BeNull();
    }

    /// <summary>A package whose limits are missing, not numeric or too large to hold has no such limit and does not overflow.</summary>
    [Fact]
    public void Read_MissingWordAndHugeLimits_AreNull()
    {
        const string body =
            """{"status":"OK","msj":[{"package_name":"odd","disk_quota":"unlimited","bandwidth":"99999999999999999","email_accounts":"99999999999","databases":"-1"}]}""";

        var package = CwpPackageListReader.Read(body)!.Should().ContainSingle().Which;

        package.DiskLimitBytes.Should().BeNull();
        package.BandwidthLimitBytes.Should().BeNull("a figure too large for bytes is dropped, not wrapped");
        package.MailboxesLimit.Should().BeNull("a count too large for the host's type is dropped");
        package.DatabasesLimit.Should().BeNull();
    }

    /// <summary>A panel with no packages answers an empty list, which is not a refusal.</summary>
    [Fact]
    public void Read_EmptyList_IsEmptyNotNull()
    {
        CwpPackageListReader.Read(PanelBodies.NoAccount).Should().BeEmpty();
    }

    /// <summary>A refusal is null, so a caller cannot read it as "no packages".</summary>
    [Fact]
    public void Read_Refusal_IsNull()
    {
        CwpPackageListReader.Read(PanelBodies.Refused).Should().BeNull();
    }

    /// <summary>An accepted reply without a list, and a body that is not the panel's JSON, are errors, not answers.</summary>
    /// <param name="body">The response body.</param>
    [Theory]
    [InlineData("""{"status":"OK","msj":"Done."}""")]
    [InlineData("""{"status":"OK"}""")]
    [InlineData("<html>not json</html>")]
    public void Read_NotAList_Throws(string body)
    {
        var act = () => CwpPackageListReader.Read(body);

        act.Should().Throw<InvalidOperationException>();
    }
}
