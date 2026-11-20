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

    /// <summary>The user name of an entry of the account list.</summary>
    public const string ListUser = "username";

    /// <summary>The hosting package name of an entry of the account list and of an account detail's <c>account_info</c>.</summary>
    public const string PackageName = "package_name";

    /// <summary>The state text of an entry of the account list.</summary>
    public const string ListStatus = "status";

    /// <summary>The object of an account detail reply that holds the account's quota and usage figures.</summary>
    public const string Result = "result";

    /// <summary>The member of <see cref="Result"/> that holds the account figures.</summary>
    public const string AccountInfo = "account_info";

    /// <summary>The disk quota of an account, in megabytes.</summary>
    public const string DiskQuota = "space_disk";

    /// <summary>The disk space in use, in megabytes.</summary>
    public const string DiskUsed = "space_usage";

    /// <summary>The monthly bandwidth limit, in megabytes.</summary>
    public const string BandwidthQuota = "bandwidth";

    /// <summary>The bandwidth used this month, in megabytes.</summary>
    public const string BandwidthUsed = "bandwidth_used";
}
