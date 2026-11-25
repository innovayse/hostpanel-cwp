namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>What the panel reports about one existing account.</summary>
/// <param name="User">The account user name.</param>
/// <param name="Domain">The primary domain of the account; empty when the panel did not send one.</param>
/// <param name="Suspended">Whether the account is currently suspended.</param>
/// <param name="Package">
/// The hosting package the account is on, or <see langword="null"/> when the panel did not send one: the
/// <c>package_name</c> of the account list entry.
/// </param>
public sealed record CwpAccountDetail(string User, string Domain, bool Suspended, string? Package)
{
    /// <summary>
    /// Gets the server address the account is bound to, or <see langword="null"/> when the panel sent none or sent text that
    /// is not an IP address. Only the account list carries it.
    /// </summary>
    public string? IpAddress { get; init; }

    /// <summary>Gets the primary domain as the host expects it: <see langword="null"/> when the panel sent none.</summary>
    public string? ReportedDomain => string.IsNullOrEmpty(Domain) ? null : Domain;
}
