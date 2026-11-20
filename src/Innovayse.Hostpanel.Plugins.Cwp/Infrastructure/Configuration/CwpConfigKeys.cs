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
}
