namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>What the panel reports about one existing account.</summary>
/// <param name="User">The account user name.</param>
/// <param name="Domain">The primary domain of the account; empty when the panel did not send one.</param>
/// <param name="Suspended">Whether the account is currently suspended.</param>
public sealed record CwpAccountDetail(string User, string Domain, bool Suspended);
