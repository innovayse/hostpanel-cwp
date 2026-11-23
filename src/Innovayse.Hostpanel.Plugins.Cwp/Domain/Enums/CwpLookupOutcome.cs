namespace Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

/// <summary>What asking the panel about one account established.</summary>
public enum CwpLookupOutcome
{
    /// <summary>The account exists; its details are available.</summary>
    Found = 1,

    /// <summary>The panel answered successfully and holds no such account.</summary>
    NotFound = 2,

    /// <summary>
    /// The answer could not be used: a refusal or an unrecognised shape. Nothing is known about the account, so no
    /// caller may read this as "absent".
    /// </summary>
    Unknown = 3,

    /// <summary>The panel refused the API key itself, so it said nothing about the account.</summary>
    AccessDenied = 4,
}
