using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How the panel's quota figures become the host's units: megabytes to bytes, zero as no limit, nothing wrapped.</summary>
public sealed class CwpQuotaTests
{
    /// <summary>Megabytes become bytes, a missing figure stays missing and a figure too large for bytes is dropped.</summary>
    [Fact]
    public void Bytes_ConvertsMegabytesAndDropsWhatDoesNotFit()
    {
        CwpQuota.Bytes(3).Should().Be(3L * 1024 * 1024);
        CwpQuota.Bytes(0).Should().Be(0);
        CwpQuota.Bytes(null).Should().BeNull();
        CwpQuota.Bytes(long.MaxValue).Should().BeNull();
    }

    /// <summary>A size limit of zero is no limit.</summary>
    [Fact]
    public void ByteLimit_ZeroIsNoLimit()
    {
        CwpQuota.ByteLimit(0).Should().BeNull();
        CwpQuota.ByteLimit(null).Should().BeNull();
        CwpQuota.ByteLimit(2).Should().Be(2L * 1024 * 1024);
    }

    /// <summary>A count is kept when it fits the host's type, so a used figure of zero is a real zero.</summary>
    [Fact]
    public void Count_KeepsZeroAndDropsWhatDoesNotFit()
    {
        CwpQuota.Count(0).Should().Be(0);
        CwpQuota.Count(int.MaxValue).Should().Be(int.MaxValue);
        CwpQuota.Count(int.MaxValue + 1L).Should().BeNull();
        CwpQuota.Count(null).Should().BeNull();
    }

    /// <summary>A count limit of zero is no limit.</summary>
    [Fact]
    public void CountLimit_ZeroIsNoLimit()
    {
        CwpQuota.CountLimit(0).Should().BeNull();
        CwpQuota.CountLimit(null).Should().BeNull();
        CwpQuota.CountLimit(7).Should().Be(7);
        CwpQuota.CountLimit(int.MaxValue + 1L).Should().BeNull();
    }
}
