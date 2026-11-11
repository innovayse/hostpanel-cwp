namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The fixed values the panel's API demands for an account: limits, and the address form it needs on a few calls.</summary>
public static class CwpAccountDefaults
{
    /// <summary>The inode limit given to every new account; 0 means unlimited.</summary>
    public const int InodeLimit = 0;

    /// <summary>The most processes a new account may run at once.</summary>
    public const int ProcessLimit = 40;

    /// <summary>The most files a new account may hold open at once.</summary>
    public const int OpenFileLimit = 150;

    /// <summary>The domain of the placeholder address the panel requires when an account is terminated.</summary>
    public const string TerminatedEmailDomain = "terminated.local";

    /// <summary>The domain of the placeholder address the panel requires when a package is changed.</summary>
    public const string ChangeEmailDomain = "change.local";

    /// <summary>
    /// Builds the address <c>user@domain</c> the panel's API demands on a create, a delete and a package change. A new
    /// account gets its own user name and domain, so the client's real address never reaches the panel; a delete and a
    /// package change use the reserved domains above. The panel does not mail it.
    /// </summary>
    /// <param name="user">The account user name, used as the local part.</param>
    /// <param name="domain">The part after the at sign: the account's own domain on a create, a reserved domain otherwise.</param>
    /// <returns>The address.</returns>
    public static string PlaceholderEmail(string user, string domain)
    {
        return $"{user}@{domain}";
    }
}
