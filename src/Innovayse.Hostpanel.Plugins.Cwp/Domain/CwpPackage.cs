namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>One hosting package the panel offers, with the limits it reports for it.</summary>
/// <param name="Name">The package name as the panel spells it. Not empty.</param>
/// <param name="DiskLimitBytes">The disk quota in bytes, or <see langword="null"/> when the package has none or the panel sent none.</param>
/// <param name="BandwidthLimitBytes">The monthly bandwidth limit in bytes, or <see langword="null"/> when the package has none or the panel sent none.</param>
/// <param name="MailboxesLimit">The number of mailboxes the package allows, or <see langword="null"/> when it has no limit or the panel sent none.</param>
/// <param name="DatabasesLimit">The number of databases the package allows, or <see langword="null"/> when it has no limit or the panel sent none.</param>
/// <param name="DomainsLimit">The number of addon domains the package allows, or <see langword="null"/> when it has no limit or the panel sent none.</param>
public sealed record CwpPackage(
    string Name,
    long? DiskLimitBytes,
    long? BandwidthLimitBytes,
    int? MailboxesLimit,
    int? DatabasesLimit,
    int? DomainsLimit);
