namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The values the panel's API demands for an account that the host does not choose.</summary>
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

    /// <summary>Builds the placeholder address the panel's API demands but never mails. The host sends the same form for a new account, so the client's own address never reaches the panel.</summary>
    /// <param name="user">The account user name, used as the local part.</param>
    /// <param name="domain">The reserved placeholder domain.</param>
    /// <returns>The address.</returns>
    public static string PlaceholderEmail(string user, string domain)
    {
        return $"{user}@{domain}";
    }
}
