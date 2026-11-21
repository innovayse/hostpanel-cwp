using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The account level of a create and of a list. The plugin serves ordinary accounts only, so a reseller is refused and never
/// replaced by a user account or an empty page.
/// </summary>
public sealed class CwpResellerLevelTests
{
    /// <summary>A reseller create is refused with the reason Other, no panel call is made and no user account is made in its place.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_ResellerLevel_IsRefusedWithoutCallingThePanel()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var context = CwpSamples.CreateContext() with { Level = PanelAccountLevel.Reseller };

        var result = await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A create that names the user level, or no level, makes an ordinary account.</summary>
    /// <param name="level">The level of the context, or <see langword="null"/> for the panel's default.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData(PanelAccountLevel.User)]
    public async Task CreateAccount_UserOrDefaultLevel_CreatesTheAccount(PanelAccountLevel? level)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var context = CwpSamples.CreateContext() with { Level = level };

        var result = await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Panel.Requests.Should().ContainSingle();
    }

    /// <summary>A list of resellers is refused with the reason Other, not answered with an empty page or with user accounts.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_ResellerLevel_IsRefusedWithoutCallingThePanel()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountList));
        var context = new PanelListAccountsContext(CwpSamples.Server(), null) { Level = PanelAccountLevel.Reseller };

        var result = await harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A list that names the user level is the ordinary list.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_UserLevel_ReturnsTheAccounts()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountList));
        var context = new PanelListAccountsContext(CwpSamples.Server(), null) { Level = PanelAccountLevel.User };

        var result = await harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Accounts.Should().HaveCount(2);
    }
}
