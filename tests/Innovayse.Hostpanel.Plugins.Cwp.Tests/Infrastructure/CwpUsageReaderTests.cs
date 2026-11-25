using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How the quota and usage figures of an account detail reply are read. Anything that is not the figures is no figures.</summary>
public sealed class CwpUsageReaderTests
{
    /// <summary>Figures sent as text are read as megabytes and returned as bytes, counts are read as counts, and a zero limit is no limit.</summary>
    [Fact]
    public void Read_Figures_AreConvertedToBytes()
    {
        var usage = CwpUsageReader.Read(PanelBodies.UsageDetail);

        usage.Should().NotBeNull();
        usage!.DiskUsedBytes.Should().Be(250L * 1024 * 1024);
        usage.DiskLimitBytes.Should().Be(1000L * 1024 * 1024);
        usage.BandwidthUsedBytes.Should().Be(12L * 1024 * 1024);
        usage.BandwidthLimitBytes.Should().BeNull();
        usage.MailboxesUsed.Should().Be(3);
        usage.MailboxesLimit.Should().Be(10);
        usage.DatabasesUsed.Should().Be(2);
        usage.DatabasesLimit.Should().Be(5);
        usage.DomainsUsed.Should().Be(2);
        usage.DomainsLimit.Should().Be(4);
    }

    /// <summary>A quota that is a word is no limit, a number sent as a JSON number is read as well, and members the reply lacks stay unknown.</summary>
    [Fact]
    public void Read_WordQuotaAndNumericUsage_IsUnlimitedAndRead()
    {
        var usage = CwpUsageReader.Read(PanelBodies.UnlimitedUsageDetail);

        usage!.DiskLimitBytes.Should().BeNull();
        usage.DiskUsedBytes.Should().Be(3L * 1024 * 1024);
        usage.BandwidthUsedBytes.Should().BeNull();
        usage.MailboxesUsed.Should().BeNull();
        usage.MailboxesLimit.Should().BeNull();
        usage.DatabasesUsed.Should().BeNull();
        usage.DatabasesLimit.Should().BeNull();
        usage.DomainsUsed.Should().BeNull("the reply holds no domain list");
        usage.DomainsLimit.Should().BeNull();
    }

    /// <summary>A refusal, an error page, a body without the figures and an account of another shape give none.</summary>
    /// <param name="body">The response body.</param>
    [Theory]
    [InlineData("""{"status":"Error","msj":"user does not exist"}""")]
    [InlineData("""{"status":"OK","msj":[]}""")]
    [InlineData("""{"status":"OK","result":"text"}""")]
    [InlineData("""{"status":"OK","result":{"account_info":[]}}""")]
    [InlineData("<html>not json</html>")]
    [InlineData("")]
    public void Read_NoFigures_IsNull(string body)
    {
        CwpUsageReader.Read(body).Should().BeNull();
    }
}
