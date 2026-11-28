namespace Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

/// <summary>How the panel answered a call that changes or checks something: it did the work, or it said no, or it said nothing the plugin can read.</summary>
public enum CwpReplyKind
{
    /// <summary>The panel answered with the status that means success.</summary>
    Accepted = 1,

    /// <summary>The panel answered with any other status: it refused. Its own sentence is only logged, shortened.</summary>
    Refused = 2,

    /// <summary>
    /// The panel refused the API key itself: the key is missing, wrong or not allowed from this address. Every other call
    /// would be refused the same way, so no read of the account can settle it.
    /// </summary>
    AccessDenied = 3,

    /// <summary>
    /// The panel answered that the user does not exist: the account the call named is not on the panel. It is an answer about
    /// the account, not a fault, so no read of the account list is needed to settle it.
    /// </summary>
    AccountMissing = 4,

    /// <summary>
    /// The panel answered with nothing the plugin can read as a verdict: an empty body, text that is not JSON or JSON without a
    /// status. The panel may still have done the work, so the caller settles it against the account the panel holds.
    /// </summary>
    Unreadable = 5,
}
