using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// A panel that refuses the API key, by HTTP 403 or by its own error reply, is answered with the reason
/// <see cref="PanelRefusalReason.AccessDenied"/> and a log line that names the panel's short message. It is not an account
/// state the plugin cannot establish, and no other kind of answer is read as one.
/// </summary>
public sealed class CwpAccessRefusalTests
{
    /// <summary>A suspend the panel refuses with HTTP 403 is an access refusal, and the account is not asked about.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_PanelAnswers403_IsRefusedWithAccessDeniedWithoutReadingTheAccount()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await Suspend(harness);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Panel.Requests.Should().ContainSingle().Which.Path.Should().Be(CwpEndpoints.Account);
        harness.Log.Messages.Should().Contain(message => message.Contains("API key required") && message.Contains("403"));
    }

    /// <summary>The panel's own error reply about the key, with HTTP 200, is the same refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_PanelAnswersTheKeyErrorWithStatus200_IsRefusedWithAccessDenied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.KeyRequired));

        var result = await Suspend(harness);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
    }

    /// <summary>A sign-in link the panel refuses with HTTP 403 is an access refusal, not an unknown state.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_PanelAnswers403_IsRefusedWithAccessDenied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Forbidden(PanelBodies.KeyRequired));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        result.Url.Should().BeNull();
        harness.Panel.Requests.Should().ContainSingle().Which.Path.Should().Be(CwpEndpoints.UserSession);
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("API key required"));
    }

    /// <summary>An account lookup the panel refuses with HTTP 403 is an access refusal for the login details.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetLoginDetails_PanelAnswers403_IsRefusedWithAccessDenied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.GetLoginDetailsAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
    }

    /// <summary>A usage read the panel refuses with HTTP 403 is an access refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetUsage_PanelAnswers403_IsRefusedWithAccessDenied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Forbidden(PanelBodies.KeyRequired));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.GetUsageAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Panel.Requests.Should().ContainSingle().Which.Path.Should().Be(CwpEndpoints.AccountDetail);
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("API key required"));
    }

    /// <summary>A create the panel refuses with HTTP 403 is an access refusal, and the account is not asked about.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_PanelAnswers403_IsRefusedWithAccessDenied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Panel.Requests.Should().ContainSingle();
    }

    /// <summary>A key the panel refuses with HTTP 403 is reported by the connection test as a failed authentication.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_PanelAnswers403_ReportsAnAuthenticationFailure()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
    }

    /// <summary>The panel's sentence that echoes the key is logged with the key masked.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_RefusalSentenceRepeatsTheKey_IsLoggedWithoutTheKey()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Forbidden($$"""{"status":"Error","msj":"Bad API key {{CwpSamples.ApiKey}}"}"""));

        await Suspend(harness);

        harness.Log.Messages.Should().Contain(message => message.Contains("Bad API key [key]"));
        harness.Log.Messages.Should().NotContain(message => message.Contains(CwpSamples.ApiKey));
    }

    /// <summary>An ordinary refusal, whose sentence is not about the key, still goes through the account read and its sentence is not logged.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_OrdinaryRefusalOfAnExistingActiveAccount_IsStillRefusedWithOtherAndNotLogged()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        var result = await Suspend(harness);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Log.Messages.Should().NotContain(message => message.Contains("Unauthorized"));
    }

    /// <summary>A refusal followed by an answer that is not the panel's JSON stays an unknown state and throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_RefusedAndTheLookupIsAnErrorPage_StillThrows()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Html(PanelBodies.ErrorPage));

        var act = () => Suspend(harness);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A server error status is still a fault, not a refusal of the key.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_PanelAnswers500_StillThrows()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Error(HttpStatusCode.InternalServerError));

        var act = () => Suspend(harness);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    /// <summary>Every account operation the panel refuses with HTTP 401 or 403 is an access refusal after one call and one log line.</summary>
    /// <param name="operation">The operation under test.</param>
    /// <param name="status">The HTTP status the panel refuses with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(CwpOperation.Suspend, HttpStatusCode.Unauthorized)]
    [InlineData(CwpOperation.Unsuspend, HttpStatusCode.Forbidden)]
    [InlineData(CwpOperation.Unsuspend, HttpStatusCode.Unauthorized)]
    [InlineData(CwpOperation.Terminate, HttpStatusCode.Forbidden)]
    [InlineData(CwpOperation.ChangePackage, HttpStatusCode.Forbidden)]
    [InlineData(CwpOperation.ChangePackage, HttpStatusCode.Unauthorized)]
    [InlineData(CwpOperation.ChangePassword, HttpStatusCode.Forbidden)]
    [InlineData(CwpOperation.ChangePassword, HttpStatusCode.Unauthorized)]
    public async Task Operation_PanelRefusesTheKey_IsRefusedWithAccessDeniedAfterOneCall(CwpOperation operation, HttpStatusCode status)
    {
        var harness = new CwpHarness();
        var refusal = new StubReply(status, PanelBodies.KeyRequired, "application/json", false);
        harness.Panel.Script(CwpEndpoints.Account, refusal);
        harness.Panel.Script(CwpEndpoints.ChangePassword, refusal);

        var result = await CwpOperationRunner.Run(harness, operation);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Panel.Requests.Should().ContainSingle();
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("API key required") && message.Contains(((int)status).ToString()));
    }

    /// <summary>The package list the panel refuses with HTTP 403 is an access refusal with one log line.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListPackages_PanelAnswers403_IsRefusedWithAccessDeniedAndLoggedOnce()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.ListPackagesAsync(new PanelListPackagesContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("API key required"));
        harness.Log.Messages.Should().NotContain(message => message.Contains("refused the package list"));
    }

    /// <summary>The account list the panel refuses with HTTP 403 is an access refusal, not another reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_PanelAnswers403_IsRefusedWithAccessDenied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.ListAccountsAsync(new PanelListAccountsContext(CwpSamples.Server(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Panel.Requests.Should().ContainSingle();
    }

    /// <summary>The account read the panel refuses with HTTP 403 is an access refusal, not another reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_PanelAnswers403_IsRefusedWithAccessDenied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Forbidden(PanelBodies.KeyRequired));

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Panel.Requests.Should().ContainSingle();
    }

    /// <summary>Suspends the sample account.</summary>
    /// <param name="harness">The harness holding the plugin.</param>
    /// <returns>The result of the suspend.</returns>
    private static Task<PanelActionResult> Suspend(CwpHarness harness)
    {
        return CwpOperationRunner.Run(harness, CwpOperation.Suspend);
    }
}
