namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

/// <summary>The names of the JSON members the panel's replies use. They are the panel's own spelling and are written only here.</summary>
internal static class CwpWireFields
{
    /// <summary>The result status of a reply.</summary>
    public const string Status = "status";

    /// <summary>The payload of a reply: the panel's sentence on a refusal, the data on a success.</summary>
    public const string Message = "msj";

    /// <summary>The user name of an account entry.</summary>
    public const string User = "user";

    /// <summary>The primary domain of an account entry.</summary>
    public const string Domain = "domain";

    /// <summary>The suspension flag of an account entry.</summary>
    public const string Suspended = "suspended";

    /// <summary>The hosting package of an account entry.</summary>
    public const string Package = "package";
}
