namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The disk, bandwidth, mailbox, database and domain figures the panel reports for one account. Disk and bandwidth are in bytes.</summary>
/// <param name="DiskUsedBytes">The disk space in use, or <see langword="null"/> when the panel sent no figure.</param>
/// <param name="DiskLimitBytes">The disk quota, or <see langword="null"/> when the panel sent none or the account is unlimited.</param>
/// <param name="BandwidthUsedBytes">The bandwidth used this month, or <see langword="null"/> when the panel sent no figure.</param>
/// <param name="BandwidthLimitBytes">The monthly bandwidth limit, or <see langword="null"/> when the panel sent none or the account is unlimited.</param>
/// <param name="MailboxesUsed">The mailboxes in use, or <see langword="null"/> when the panel sent no figure.</param>
/// <param name="MailboxesLimit">The mailbox limit, or <see langword="null"/> when the panel sent none or the account is unlimited.</param>
/// <param name="DatabasesUsed">The databases in use, or <see langword="null"/> when the panel sent no figure.</param>
/// <param name="DatabasesLimit">The database limit, or <see langword="null"/> when the panel sent none or the account is unlimited.</param>
/// <param name="DomainsUsed">The domains the account holds, or <see langword="null"/> when the panel sent no list of them.</param>
/// <param name="DomainsLimit">The addon domain limit, or <see langword="null"/> when the panel sent none or the account is unlimited.</param>
public sealed record CwpUsage(
    long? DiskUsedBytes,
    long? DiskLimitBytes,
    long? BandwidthUsedBytes,
    long? BandwidthLimitBytes,
    int? MailboxesUsed,
    int? MailboxesLimit,
    int? DatabasesUsed,
    int? DatabasesLimit,
    int? DomainsUsed,
    int? DomainsLimit);
