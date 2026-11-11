namespace Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

/// <summary>How the panel answered a call that changes or checks something: it did the work, or it said no.</summary>
public enum CwpReplyKind
{
    /// <summary>The panel answered with the status that means success.</summary>
    Accepted = 1,

    /// <summary>The panel answered with any other status: it refused. Its own sentence is never kept.</summary>
    Refused = 2,
}
