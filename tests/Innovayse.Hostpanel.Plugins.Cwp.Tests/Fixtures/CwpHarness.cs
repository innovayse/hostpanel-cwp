using Innovayse.Hostpanel.Plugins.Cwp.Application;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>
/// The real plugin wired to the real panel client, with the host's transport replaced by the stand-in panel: the only thing
/// faked is the HTTP boundary. It also holds the recorded log so a test can prove what never reaches it.
/// </summary>
public sealed class CwpHarness
{
    /// <summary>Initializes a new instance of the <see cref="CwpHarness"/> class.</summary>
    /// <param name="userPanelPort">The saved <c>user_panel_port</c> setting, or <see langword="null"/> when none is saved.</param>
    /// <param name="processLimit">The saved <c>process_limit</c> setting, or <see langword="null"/> when none is saved.</param>
    /// <param name="openFileLimit">The saved <c>open_file_limit</c> setting, or <see langword="null"/> when none is saved.</param>
    /// <param name="inodeLimit">The saved <c>inode_limit</c> setting, or <see langword="null"/> when none is saved.</param>
    /// <param name="autoSslOnCreate">The saved <c>autossl_on_create</c> setting, or <see langword="null"/> when none is saved.</param>
    /// <param name="backupOnCreate">The saved <c>backup_on_create</c> setting, or <see langword="null"/> when none is saved.</param>
    public CwpHarness(
        string? userPanelPort = null,
        string? processLimit = null,
        string? openFileLimit = null,
        string? inodeLimit = null,
        string? autoSslOnCreate = null,
        string? backupOnCreate = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key("user_panel_port")] = userPanelPort,
            [Key("process_limit")] = processLimit,
            [Key("open_file_limit")] = openFileLimit,
            [Key("inode_limit")] = inodeLimit,
            [Key("autossl_on_create")] = autoSslOnCreate,
            [Key("backup_on_create")] = backupOnCreate,
        };

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Plugin = new CwpProvisioningPlugin(configuration, new TypedLogger(Log), new StubPanelTransport(Panel));
    }

    /// <summary>Gets the stand-in panel: script its replies and read the requests it received.</summary>
    public StubPanelHandler Panel { get; } = new();

    /// <summary>Gets the log the plugin wrote.</summary>
    public CapturingLogger Log { get; } = new();

    /// <summary>Gets the plugin under test.</summary>
    public CwpProvisioningPlugin Plugin { get; }

    /// <summary>Builds the configuration key the host stores a plugin setting under.</summary>
    /// <param name="setting">The setting key from the manifest.</param>
    /// <returns>The configuration key.</returns>
    private static string Key(string setting)
    {
        return $"integration:{CwpProvisioningPlugin.PluginId}:{setting}";
    }
}
