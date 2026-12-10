using Hostpanel.Sdk.Packaging.Agent;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests;

/// <summary>
/// Tests for the SSH key agent files the package carries in <c>agent/</c>, checked with the host's own
/// <see cref="PluginAgentPackageChecker"/> over the folder that ships beside the plugin assembly.
/// </summary>
public sealed class AgentPackageTests
{
    /// <summary>The helpers the CWP profile relies on, one file each directly in <c>agent/helpers</c>.</summary>
    private static readonly string[] ExpectedHelpers =
    [
        "account-check",
        "ensure-database",
        "ensure-website",
        "hp-common.sh",
        "jail-extras",
        "php-versions",
        "remove-database",
        "remove-website",
    ];

    /// <summary>Runs the host's check on the package folder, with the profile id the manifest names.</summary>
    /// <returns>The outcome of the check.</returns>
    private static PluginAgentCheck CheckPackage()
    {
        return PluginAgentPackageChecker.Check(AppContext.BaseDirectory, PluginManifestTests.ReadManifest().SshAgentProfile);
    }

    /// <summary>The profile and the helpers break none of the rules a host refuses a package for.</summary>
    [Fact]
    public void AgentFiles_BreakNoRuleOfTheHostCheck()
    {
        var check = CheckPackage();

        check.Violation.Should().BeNull();
        check.Files.Should().NotBeNull();
        check.Files!.ProfileId.Should().Be("cwp");
        check.Files.Profile.Should().NotBeEmpty();
    }

    /// <summary>The package carries exactly the helpers the profile points at, so none is forgotten or left over.</summary>
    [Fact]
    public void AgentFiles_CarryExactlyTheCwpHelpers()
    {
        CheckPackage().Files!.Helpers.Keys.Should().BeEquivalentTo(ExpectedHelpers);
    }

    /// <summary>The helpers run on Linux, where a carriage return after the interpreter name makes the kernel refuse them.</summary>
    [Fact]
    public void AgentFiles_UseLineFeedsOnly()
    {
        var files = CheckPackage().Files!;

        files.Profile.Should().NotContain((byte)'\r');
        foreach (var helper in files.Helpers)
        {
            helper.Value.Should().NotContain((byte)'\r', helper.Key);
        }
    }
}
