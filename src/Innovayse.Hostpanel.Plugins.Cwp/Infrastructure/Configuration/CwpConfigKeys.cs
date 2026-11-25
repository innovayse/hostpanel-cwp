namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;

/// <summary>The plugin settings the plugin reads, as <c>plugin.json</c> declares them. They are stored under these keys.</summary>
public static class CwpConfigKeys
{
    /// <summary>The port of the account owners' sign-in page, shown to a client as the panel's login address.</summary>
    public const string UserPanelPort = "user_panel_port";

    /// <summary>The most processes a new account may run at once.</summary>
    public const string ProcessLimit = "process_limit";

    /// <summary>The most files a new account may hold open at once.</summary>
    public const string OpenFileLimit = "open_file_limit";

    /// <summary>The inode limit of a new account; 0 means unlimited.</summary>
    public const string InodeLimit = "inode_limit";

    /// <summary>Whether a new account asks the panel for a free SSL certificate.</summary>
    public const string AutoSslOnCreate = "autossl_on_create";

    /// <summary>Whether backup is switched on for a new account.</summary>
    public const string BackupOnCreate = "backup_on_create";
}
