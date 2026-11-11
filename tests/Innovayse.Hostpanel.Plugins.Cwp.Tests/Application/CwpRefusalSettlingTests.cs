using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The edges of settling a refusal and of trusting the panel's answers: which reference a repeated create keeps, when a
/// package change is already applied, when the state is unknown and the plugin throws, what an error status does, and which
/// sign-in addresses are handed over.
/// </summary>
public sealed class CwpRefusalSettlingTests
{
    /// <summary>An account the panel spells differently is still answered under the user name the host chose.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_RefusedButTheAccountExists_KeepsTheHostsUserNameAsTheReference()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.PremiumAccount));

        var result = await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.ProvisioningRef.Should().Be(CwpSamples.Username);
    }

    /// <summary>A package change the panel refuses for an account that is already on the package is already applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePackage_RefusedButAlreadyOnThePackage_ReturnsAlreadyApplied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePackage, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.PremiumAccount));

        var result = await harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(CwpSamples.Server(), CwpSamples.Service(), new PanelPackage("premium")), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>A refused package change stands when the account is on another package, or the panel reports no package.</summary>
    /// <param name="detail">The account detail the panel answers with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(PanelBodies.PremiumAccount)]
    [InlineData(PanelBodies.ActiveAccount)]
    public async Task ChangePackage_RefusedForAnotherPackage_ReturnsRefused(string detail)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePackage, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(detail));

        var result = await harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(CwpSamples.Server(), CwpSamples.Service(), new PanelPackage("business")), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
    }

    /// <summary>A refusal followed by a lookup that cannot be read leaves the state unknown, so the operation throws.</summary>
    /// <param name="operation">The operation under test.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(CwpOperation.Suspend)]
    [InlineData(CwpOperation.Unsuspend)]
    [InlineData(CwpOperation.ChangePackage)]
    [InlineData(CwpOperation.ChangePassword)]
    public async Task Operation_RefusedAndTheLookupIsUnusable_Throws(CwpOperation operation)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.ChangePackage, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Html(PanelBodies.ErrorPage));

        var act = Run(harness, operation);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A sign-in link that was not issued, with a lookup that cannot be read, throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_NoSessionAndTheLookupIsUnusable_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Html(PanelBodies.ErrorPage));

        var act = () => harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A session address on another host, without https, or with user information is never handed to a client.</summary>
    /// <param name="replacement">What the server's own address in the session body is replaced with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("https://elsewhere.example.net:2083")]
    [InlineData("http://panel.example.test:2083")]
    [InlineData("https://user:pass@panel.example.test:2083")]
    public async Task CreateSsoLink_AddressIsNotOnTheServersOwnHttpsHost_IsRefused(string replacement)
    {
        var harness = new CwpHarness();
        var body = PanelBodies.Session.Replace("https://panel.example.test:2083", replacement, StringComparison.Ordinal);
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(body));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Url.Should().BeNull();
    }

    /// <summary>An error status on a call propagates, because the outcome of the call is then unknown.</summary>
    /// <param name="operation">The operation under test.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(CwpOperation.Suspend)]
    [InlineData(CwpOperation.Unsuspend)]
    [InlineData(CwpOperation.Terminate)]
    [InlineData(CwpOperation.ChangePackage)]
    [InlineData(CwpOperation.ChangePassword)]
    public async Task Operation_PanelAnswersAnErrorStatus_Propagates(CwpOperation operation)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Error(HttpStatusCode.InternalServerError));
        harness.Panel.Script(CwpEndpoints.ChangePackage, StubReply.Error(HttpStatusCode.InternalServerError));
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Error(HttpStatusCode.InternalServerError));

        var act = Run(harness, operation);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    /// <summary>An error status on a create or a sign-in link propagates too.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccountAndSsoLink_PanelAnswersAnErrorStatus_Propagate()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Error(HttpStatusCode.BadGateway));
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Error(HttpStatusCode.BadGateway));

        var create = () => harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);
        var sso = () => harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        await create.Should().ThrowAsync<HttpRequestException>();
        await sso.Should().ThrowAsync<HttpRequestException>();
    }

    /// <summary>A refused connection test is logged with the server id and no panel text.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_Refused_IsLoggedWithTheServerIdOnly()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Refused));

        await harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        harness.Log.Messages.Should().Contain(message => message.Contains("refused the connection test for server 1"));
        harness.Log.Messages.Should().NotContain(message => message.Contains("Unauthorized") || message.Contains(CwpSamples.ApiKey));
    }

    /// <summary>Starts one operation of the plugin on the sample account.</summary>
    /// <param name="harness">The harness holding the plugin.</param>
    /// <param name="operation">The operation to run.</param>
    /// <returns>A function that runs the operation and ignores its answer.</returns>
    private static Func<Task> Run(CwpHarness harness, CwpOperation operation)
    {
        var server = CwpSamples.Server();
        var service = CwpSamples.Service();
        var plugin = harness.Plugin;

        return operation switch
        {
            CwpOperation.Suspend => () => plugin.SuspendAccountAsync(new PanelSuspendContext(server, service, "overdue"), CancellationToken.None),
            CwpOperation.Unsuspend => () => plugin.UnsuspendAccountAsync(new PanelAccountContext(server, service), CancellationToken.None),
            CwpOperation.Terminate => () => plugin.TerminateAccountAsync(new PanelTerminateContext(server, service, "cancelled"), CancellationToken.None),
            CwpOperation.ChangePackage => () => plugin.ChangePackageAsync(new PanelChangePackageContext(server, service, new PanelPackage("premium")), CancellationToken.None),
            CwpOperation.ChangePassword => () => plugin.ChangePasswordAsync(new PanelChangePasswordContext(server, service, "New-pass-0002"), CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "The operation has no run."),
        };
    }
}
