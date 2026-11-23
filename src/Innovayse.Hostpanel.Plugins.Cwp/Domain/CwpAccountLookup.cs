using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The answer to "does this account exist, and in what state".</summary>
/// <param name="Outcome">Whether the account was found, is known to be absent, or is not known.</param>
/// <param name="Account">The details when <paramref name="Outcome"/> is <see cref="CwpLookupOutcome.Found"/>; otherwise <see langword="null"/>.</param>
public sealed record CwpAccountLookup(CwpLookupOutcome Outcome, CwpAccountDetail? Account)
{
    /// <summary>Gets the answer for a reply that said nothing usable about the account.</summary>
    public static CwpAccountLookup Unknown { get; } = new(CwpLookupOutcome.Unknown, null);

    /// <summary>Gets the answer for a successful reply that holds no such account.</summary>
    public static CwpAccountLookup NotFound { get; } = new(CwpLookupOutcome.NotFound, null);

    /// <summary>Gets the answer for a reply in which the panel refused the API key.</summary>
    public static CwpAccountLookup AccessDenied { get; } = new(CwpLookupOutcome.AccessDenied, null);

    /// <summary>Builds the answer for an account the panel reported.</summary>
    /// <param name="account">The account's details.</param>
    /// <returns>A found answer carrying the details.</returns>
    public static CwpAccountLookup Found(CwpAccountDetail account)
    {
        return new CwpAccountLookup(CwpLookupOutcome.Found, account);
    }
}
