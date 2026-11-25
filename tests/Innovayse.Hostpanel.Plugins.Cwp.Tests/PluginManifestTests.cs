using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Application;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests;

/// <summary>
/// Tests for <c>plugin.json</c>, read the way the host reads it: the SDK's <see cref="PluginManifest"/> with
/// case-insensitive names and camel case enum names. They pin what an installation relies on: the plugin id, the server
/// module it serves, the capability it declares and the setting keys its stored settings refer to.
/// </summary>
public sealed partial class PluginManifestTests
{
    /// <summary>The JSON options the host deserialises manifests with.</summary>
    private static readonly JsonSerializerOptions HostJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The locales every manifest text must exist in.</summary>
    private static readonly string[] RequiredLocales = ["en", "ru", "hy"];

    /// <summary>Matches a text key: dot separated words with no spaces, such as <c>setting.userPanelPort</c>.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"\A[a-zA-Z][a-zA-Z0-9]*(\.[a-zA-Z][a-zA-Z0-9]*)+\z")]
    private static partial Regex TextKeyPattern();

    /// <summary>Reads the manifest that ships with the plugin.</summary>
    /// <returns>The parsed manifest.</returns>
    internal static PluginManifest ReadManifest()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));
        return JsonSerializer.Deserialize<PluginManifest>(json, HostJsonOptions)!;
    }

    /// <summary>The id, the type, the owner and the manifest version are the ones the installation is built on.</summary>
    [Fact]
    public void Manifest_IsAVersion2ProvisioningPluginOwnedByInnovayse()
    {
        var manifest = ReadManifest();

        manifest.ManifestVersion.Should().Be(2);
        manifest.Id.Should().Be("cwp", "stored settings refer to this id");
        manifest.Id.Should().Be(CwpProvisioningPlugin.PluginId);
        manifest.Type.Should().Be(PluginType.Provisioning);
        manifest.Author.Should().Be("Innovayse");
        manifest.SdkVersion.Should().Be("1.0", "the host accepts exactly this manifest level today");
    }

    /// <summary>The manifest version is the assembly version, so a release cannot ship one without the other.</summary>
    [Fact]
    public void Manifest_VersionEqualsTheAssemblyVersion()
    {
        var manifest = ReadManifest();
        var assemblyVersion = typeof(CwpProvisioningPlugin).Assembly.GetName().Version!;

        manifest.Version.Should().Be($"{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}");
    }

    /// <summary>The entry point names a public type of the plugin assembly that implements the panel contract.</summary>
    [Fact]
    public void Manifest_EntryPointIsAProvisioningPanelPluginInThePluginAssembly()
    {
        var manifest = ReadManifest();

        var entry = typeof(CwpProvisioningPlugin).Assembly.GetType(manifest.EntryPoint, throwOnError: false);

        entry.Should().NotBeNull();
        entry!.IsPublic.Should().BeTrue();
        typeof(IProvisioningPanelPlugin).IsAssignableFrom(entry).Should().BeTrue();
        typeof(IProvisioningPlugin).IsAssignableFrom(entry).Should().BeTrue();
    }

    /// <summary>The capability list agrees with the code: the plugin implements the panel, login details, package listing and account read contracts and says so.</summary>
    [Fact]
    public void Manifest_DeclaresTheProvisioningPanelCapabilities()
    {
        ReadManifest().Capabilities.Should().Equal(
            PluginCapabilities.ProvisioningPanel,
            PluginCapabilities.ProvisioningPanelLogin,
            PluginCapabilities.ProvisioningPanelPackages,
            PluginCapabilities.ProvisioningPanelAccount);
    }

    /// <summary>The entry point implements the interface behind each optional capability the manifest lists.</summary>
    [Fact]
    public void EntryPoint_ImplementsTheInterfaceOfEachOptionalCapability()
    {
        typeof(IProvisioningPanelLoginPlugin).IsAssignableFrom(typeof(CwpProvisioningPlugin)).Should().BeTrue();
        typeof(IProvisioningPanelPackagesPlugin).IsAssignableFrom(typeof(CwpProvisioningPlugin)).Should().BeTrue();
        typeof(IProvisioningPanelAccountPlugin).IsAssignableFrom(typeof(CwpProvisioningPlugin)).Should().BeTrue();
    }

    /// <summary>
    /// The manifest names the <c>cwp</c> SSH key agent profile, a well formed id that is not the host's reserved one, and
    /// declares the panel capability the host requires of a plugin that names a profile.
    /// </summary>
    [Fact]
    public void Manifest_NamesTheCwpSshAgentProfile()
    {
        var manifest = ReadManifest();

        manifest.SshAgentProfile.Should().Be("cwp");
        PluginSshAgentLayout.IsValidProfileId(manifest.SshAgentProfile).Should().BeTrue();
        manifest.SshAgentProfile.Should().NotBe(PluginSshAgentLayout.ReservedProfile);
        manifest.Capabilities.Should().Contain(PluginCapabilities.ProvisioningPanel);
    }

    /// <summary>The plugin serves the CWP7 server module and the list passes the SDK's own rules for module ids.</summary>
    [Fact]
    public void Manifest_ServesTheCwp7ServerModule()
    {
        var modules = ReadManifest().ServerModules;

        modules.Should().Equal("cwp7");
        PluginServerModules.Validate(modules).Should().BeEmpty();
    }

    /// <summary>The setting keys read in code are the ones the manifest declares, and only those.</summary>
    [Fact]
    public void ConfigKeys_AreExactlyTheManifestKeys()
    {
        var codeKeys = typeof(CwpConfigKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (string)field.GetRawConstantValue()!);

        codeKeys.Should().BeEquivalentTo(ReadManifest().GetSettings().Select(setting => setting.Key));
    }

    /// <summary>The manifest declares its settings typed, not through the legacy field list, and none is required or secret.</summary>
    [Fact]
    public void Settings_AreTypedAndOptional()
    {
        var manifest = ReadManifest();

        manifest.Fields.Should().BeEmpty();
        manifest.Settings.Should().HaveCount(6);
        manifest.Settings.Should().OnlyContain(setting => !setting.Required);
        manifest.Settings.Where(setting => setting.Type == PluginSettingType.Number).Select(setting => setting.Key)
            .Should().BeEquivalentTo("user_panel_port", "process_limit", "open_file_limit", "inode_limit");
        manifest.Settings.Where(setting => setting.Type == PluginSettingType.Boolean).Select(setting => setting.Key)
            .Should().BeEquivalentTo("autossl_on_create", "backup_on_create");
        var port = manifest.Settings.Single(setting => setting.Key == "user_panel_port");
        port.Default.Should().Be("2083");
        port.Min.Should().Be(1);
        port.Max.Should().Be(65535);
        manifest.Settings.Single(setting => setting.Key == "process_limit").Default.Should().Be("40");
        manifest.Settings.Single(setting => setting.Key == "open_file_limit").Default.Should().Be("150");
        manifest.Settings.Single(setting => setting.Key == "inode_limit").Default.Should().Be("0");
        manifest.Settings.Single(setting => setting.Key == "autossl_on_create").Default.Should().Be("false");
        manifest.Settings.Single(setting => setting.Key == "backup_on_create").Default.Should().Be("false");
    }

    /// <summary>English, Russian and Armenian define the same keys.</summary>
    [Fact]
    public void Locales_DefineTheSameKeysInEveryLanguage()
    {
        var locales = ReadManifest().Locales;

        locales.Keys.Should().BeEquivalentTo(RequiredLocales);
        foreach (var locale in RequiredLocales)
        {
            locales[locale].Keys.Should().BeEquivalentTo(locales["en"].Keys, $"{locale} must mirror en");
            locales[locale].Values.Should().OnlyContain(text => !string.IsNullOrWhiteSpace(text));
        }
    }

    /// <summary>Every label and description that is written as a key exists in the English locale.</summary>
    [Fact]
    public void Settings_TextKeysExistInTheEnglishLocale()
    {
        var manifest = ReadManifest();
        var english = manifest.Locales["en"];

        foreach (var setting in manifest.GetSettings())
        {
            foreach (var text in new[] { setting.Label, setting.Description })
            {
                if (text is not null && TextKeyPattern().IsMatch(text))
                {
                    english.Should().ContainKey(text);
                }
            }
        }
    }

    /// <summary>
    /// The manifest names an icon inside the package and a hex colour for the fallback block, and the icon file
    /// ships beside the manifest and is a PNG (the PNG signature) of at most 256 KiB.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPngInsideThePackage()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        icon.Should().Be("assets/icon.png");
        manifest.RootElement.GetProperty("color").GetString().Should().MatchRegex("^#[0-9a-fA-F]{6}$");

        var path = Path.Combine(AppContext.BaseDirectory, icon!);
        File.Exists(path).Should().BeTrue("The icon named by plugin.json must ship beside the manifest.");

        var bytes = File.ReadAllBytes(path);
        bytes.Should().StartWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "The icon must be a PNG.");
        bytes.Length.Should().BeLessThanOrEqualTo(256 * 1024, "The icon may be at most 256 KiB.");
    }
}
