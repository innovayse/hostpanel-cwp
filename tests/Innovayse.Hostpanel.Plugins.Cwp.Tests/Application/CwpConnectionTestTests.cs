using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The connection test: the one operation where a panel that cannot be reached is an answer rather than an exception. The
/// shape of every answer is checked by the SDK's own contract check against the stand-in panel.
/// </summary>
public sealed class CwpConnectionTestTests
{
    /// <summary>A panel that lists its packages is connected; it reports no version and the number of accounts it lists.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelAcceptsTheKey_IsConnected()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Packages));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountList));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.Version.Should().BeNull();
        result.AccountCount.Should().Be(2);
        harness.Panel.Requests.Should().OnlyContain(request => request.Form["action"] == "list");
    }

    /// <summary>A panel that refuses the account list is still connected, and the count is left out.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelRefusesTheAccountList_IsConnectedWithoutACount()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Packages));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().BeNull();
    }

    /// <summary>A panel that answers the account list with a page that is not a list is still connected, without a count.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_AccountListIsMalformed_IsConnectedWithoutACount()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Packages));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Html(PanelBodies.ErrorPage));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().BeNull();
    }

    /// <summary>A panel that accepts the key but answers the package call with something that is not a list is unreachable.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PackageAnswerIsNotAList_IsUnreachable()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Ok));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
    }

    /// <summary>A panel that refuses the key is an authentication failure, not an unreachable server.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelRefusesTheKey_IsAuthenticationFailed()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Refused));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
    }

    /// <summary>A server that is down is unreachable, and the test answers instead of throwing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_ServerIsDown_IsUnreachable()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Down());

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
    }

    /// <summary>An address that answers something that is not the panel's API is unreachable.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_AnswerIsAnHtmlPage_IsUnreachable()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Html(PanelBodies.ErrorPage));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
    }

    /// <summary>An error status is unreachable.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_ErrorStatus_IsUnreachable()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Error(HttpStatusCode.BadGateway));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
    }

    /// <summary>A server with no API key is not configured, and nothing is sent to it.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_ServerHasNoApiKey_IsNotConfiguredAndSendsNothing()
    {
        var harness = new CwpHarness();

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server(accessHash: null)), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.NotConfigured);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A legacy server with only an API token is tested with that token, not reported as not configured.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_ServerHasOnlyAnApiToken_TestsWithTheToken()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Packages));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountList));
        var server = CwpSamples.Server(accessHash: null, apiToken: "legacy-token-0001");

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(server), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        harness.Panel.Requests.Should().HaveCount(2).And.OnlyContain(request => request.Form["key"] == "legacy-token-0001");
    }

    /// <summary>A cancelled test is cancelled, not reported as an unreachable server.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_Cancelled_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Packages));
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var act = () => harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(CwpSamples.Server()), source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
