namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The disk and bandwidth figures the panel reports for one account, in bytes.</summary>
/// <param name="DiskUsedBytes">The disk space in use, or <see langword="null"/> when the panel sent no figure.</param>
/// <param name="DiskLimitBytes">The disk quota, or <see langword="null"/> when the panel sent none or the account is unlimited.</param>
/// <param name="BandwidthUsedBytes">The bandwidth used this month, or <see langword="null"/> when the panel sent no figure.</param>
/// <param name="BandwidthLimitBytes">The monthly bandwidth limit, or <see langword="null"/> when the panel sent none or the account is unlimited.</param>
public sealed record CwpUsage(long? DiskUsedBytes, long? DiskLimitBytes, long? BandwidthUsedBytes, long? BandwidthLimitBytes);
