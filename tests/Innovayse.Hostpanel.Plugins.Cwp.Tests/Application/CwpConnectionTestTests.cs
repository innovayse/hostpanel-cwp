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
    /// <summary>A panel that accepts the connection test call is connected; it reports no version and the number of accounts it lists.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelAcceptsTheKey_IsConnected()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountList));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.Version.Should().BeNull();
        result.AccountCount.Should().Be(2);
        harness.Panel.Requests.Select(request => request.Path).Should().Equal(CwpEndpoints.TestConnection, CwpEndpoints.Account);
        harness.Panel.Requests[0].Form.Should().NotContainKey("action");
    }

    /// <summary>
    /// A panel that holds no account and answers its documented sentence is connected with zero accounts, and nothing is logged
    /// as a warning: an empty server is normal.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelAnswersTheDocumentedEmptyReply_IsConnectedWithZeroAccountsWithoutAWarning()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.NoRecords));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().Be(0);
        harness.Log.Warnings.Should().BeEmpty();
    }

    /// <summary>
    /// A panel that holds no account and answers a sentence the panel does not document is connected with zero accounts, not an
    /// unknown count, and the sentence is logged with the key masked.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelHoldsNoAccounts_IsConnectedWithZeroAccounts()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.NoAccountsSentence));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().Be(0);
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("not a list") && message.Contains("No accounts on this server for key [key]"));
        harness.Log.Warnings.Should().ContainSingle(message => message.Contains("not a list"));
        harness.Log.Messages.Should().NotContain(message => message.Contains(CwpSamples.ApiKey));
    }

    /// <summary>A reply that cannot be read at all is logged once, with its size and no sentence, and the count is left out.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_AccountListIsAPage_LogsTheUnreadableReplyOnce()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Html(PanelBodies.ErrorPage));

        await harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        harness.Log.Messages.Should().ContainSingle(message => message.Contains("not a list") && message.Contains("body length"));
        harness.Log.Messages.Should().NotContain(message => message.Contains("Internal Server Error"));
    }

    /// <summary>A panel that refuses the account list is still connected, and the count is left out.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelRefusesTheAccountList_IsConnectedWithoutACount()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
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
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Html(PanelBodies.ErrorPage));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().BeNull();
    }

    /// <summary>A key that may not list packages or accounts is still connected: the test needs no permission on the key, and the count is left out.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_KeyHasNoPackagePermission_IsConnectedAndNeverAsksForPackages()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().BeNull();
        harness.Panel.Requests.Should().NotContain(request => request.Path == CwpEndpoints.Packages);
    }

    /// <summary>An address that is not the origin of the key is a failed authentication, and the log tells the operator why.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_AddressIsNotTheOriginOfTheKey_IsAuthenticationFailedAndLogsTheReason()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.UnauthorizedHost));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        harness.Panel.Requests.Should().ContainSingle();
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("unauthorized host"));
    }

    /// <summary>A key the panel does not know, with the sentence in <c>result</c>, is a failed authentication with the reason logged once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_KeyDoesNotExist_IsAuthenticationFailedAndLogsTheReasonOnce()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.UnknownKey));

        var result = await ProvisioningContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("key does not exist"));
    }

    /// <summary>A panel that refuses the key is an authentication failure, not an unreachable server.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelRefusesTheKey_IsAuthenticationFailed()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.Refused));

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
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Down());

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
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Html(PanelBodies.ErrorPage));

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
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Error(HttpStatusCode.BadGateway));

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
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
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
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Json(PanelBodies.ConnectionOk));
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var act = () => harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(CwpSamples.Server()), source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
