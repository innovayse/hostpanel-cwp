using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The login details of an account: how a client signs in on the panel's sign-in page. The panel never returns a password,
/// so the details carry none, and the read is checked against the SDK's own contract.
/// </summary>
public sealed class CwpLoginDetailsTests
{
    /// <summary>An account the panel holds is answered with the user name, domain, server address and sign-in page, and no password.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetLoginDetails_AccountExists_ReturnsTheDetailsWithoutAPassword()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        var result = await ProvisioningContract.AssertLoginDetailsAreReadableAsync(
            harness.Plugin, CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var details = result.Value!;
        details.Username.Should().Be(CwpSamples.Username);
        details.Password.Should().BeNull();
        details.Domain.Should().Be("existing.example.com");
        details.ServerIp.Should().Be(CwpSamples.IpAddress);
        details.LoginUrl.Should().Be("https://panel.example.test:2083");
        harness.Panel.Requests.Should().ContainSingle().Which.Form["action"].Should().Be("list");
    }

    /// <summary>The sign-in page of the details follows the saved sign-in page port setting.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetLoginDetails_SavedSignInPort_IsInTheLoginUrl()
    {
        var harness = new CwpHarness(userPanelPort: "2222");
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.GetLoginDetailsAsync(CwpSamples.Account(), CancellationToken.None);

        result.Value!.LoginUrl.Should().Be("https://panel.example.test:2222");
    }

    /// <summary>A server saved without an address and an account the panel reports no domain for leave both unknown.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetLoginDetails_NoDomainAndNoServerAddress_LeavesThemNull()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json("""{"status":"OK","msj":[{"username":"acme","status":"active"}]}"""));
        var context = new PanelAccountContext(CwpSamples.Server(ipAddress: null), CwpSamples.Service());

        var result = await harness.Plugin.GetLoginDetailsAsync(context, CancellationToken.None);

        result.Value!.Domain.Should().BeNull();
        result.Value.ServerIp.Should().BeNull();
    }

    /// <summary>A service with no reference and an account the panel does not hold are both not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetLoginDetails_NoReferenceOrNoAccount_IsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

        await ProvisioningContract.AssertUnknownAccountLoginIsNotFoundAsync(
            harness.Plugin, CwpSamples.Account("ghost"), CancellationToken.None);
        await ProvisioningContract.AssertUnknownAccountLoginIsNotFoundAsync(
            harness.Plugin, CwpSamples.Account(null), CancellationToken.None);

        harness.Panel.Requests.Should().ContainSingle("the service with no reference never reaches the panel");
    }

    /// <summary>A lookup the panel's answer cannot settle leaves the state unknown, so the call throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetLoginDetails_LookupIsUnreadable_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.Refused));

        var act = () => harness.Plugin.GetLoginDetailsAsync(CwpSamples.Account(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>Neither the API key nor the panel's own sentence is printed by the details or written to the log.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetLoginDetails_NeverPrintsTheKeyOrThePanelsSentence()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.GetLoginDetailsAsync(CwpSamples.Account(), CancellationToken.None);

        string?[] secrets = [CwpSamples.ApiKey, CwpSamples.Password, PanelBodies.RefusalSentence];
        ProvisioningContract.AssertHidesSecrets(result, secrets);
        harness.Log.Messages.Should().NotContain(message => secrets.Any(secret => secret != null && message.Contains(secret)));
    }
}
