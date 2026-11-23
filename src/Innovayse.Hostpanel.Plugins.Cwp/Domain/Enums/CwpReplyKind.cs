namespace Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

/// <summary>How the panel answered a call that changes or checks something: it did the work, or it said no.</summary>
public enum CwpReplyKind
{
    /// <summary>The panel answered with the status that means success.</summary>
    Accepted = 1,

    /// <summary>The panel answered with any other status: it refused. Its own sentence is never kept.</summary>
    Refused = 2,

    /// <summary>
    /// The panel refused the API key itself: the key is missing, wrong or not allowed from this address. Every other call
    /// would be refused the same way, so no read of the account can settle it.
    /// </summary>
    AccessDenied = 3,
}
