namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

/// <summary>The names of the JSON members the panel's replies use. They are the panel's own spelling and are written only here.</summary>
internal static class CwpWireFields
{
    /// <summary>The result status of a reply.</summary>
    public const string Status = "status";

    /// <summary>The payload of a reply: the panel's sentence on a refusal, the data on a success.</summary>
    public const string Message = "msj";

    /// <summary>The primary domain of an account entry.</summary>
    public const string Domain = "domain";

    /// <summary>The sentence of an error reply that does not use <see cref="Message"/> or <see cref="Result"/>.</summary>
    public const string ErrorMessage = "message";

    /// <summary>The user name of an entry of the account list.</summary>
    public const string ListUser = "username";

    /// <summary>The hosting package name of an entry of the account list, of the package list and of an account detail's <c>account_info</c>.</summary>
    public const string PackageName = "package_name";

    /// <summary>The server address an entry of the account list is bound to.</summary>
    public const string ListIpAddress = "ip_address";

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

    /// <summary>The disk quota of a package, in megabytes.</summary>
    public const string PackageDiskQuota = "disk_quota";

    /// <summary>The number of databases a package allows.</summary>
    public const string PackageDatabases = "databases";

    /// <summary>The domains of an account detail: the list under <see cref="Result"/> that holds one entry per domain.</summary>
    public const string Domains = "domains";

    /// <summary>The limit of addon domains, a member of an account's <c>account_info</c> and of a package.</summary>
    public const string AddonDomains = "addons_domains";

    /// <summary>The number of mailboxes: the limit of a package and of an account's <c>account_info</c>.</summary>
    public const string EmailAccounts = "email_accounts";

    /// <summary>The number of mailboxes in use, a member of <c>account_info</c>.</summary>
    public const string EmailAccountsUsed = "email_accounts_used";

    /// <summary>The database limit of an account, a member of <c>account_info</c>.</summary>
    public const string DatabasesMax = "db_max";

    /// <summary>The number of databases in use, a member of <c>account_info</c>.</summary>
    public const string DatabasesUsed = "db_used";

    /// <summary>The monthly bandwidth limit, in megabytes: the limit of a package and of an account's <c>account_info</c>.</summary>
    public const string BandwidthQuota = "bandwidth";

    /// <summary>The bandwidth used this month, in megabytes.</summary>
    public const string BandwidthUsed = "bandwidth_used";
}
