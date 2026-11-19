using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The account operations of the plugin against a stand-in panel: what is sent, what is answered, and how a refusal is
/// settled by asking the panel about the account. The plugin and its panel client are the real code; only the HTTP boundary
/// is replaced.
/// </summary>
public sealed class CwpAccountOperationTests
{
    /// <summary>A create the panel accepts is answered with the user name as the reference and the sign-in page.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_PanelAccepts_ReturnsCreatedWithTheLoginPage()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.ProvisioningRef.Should().Be(CwpSamples.Username);
        result.ControlPanelUrl.Should().Be("https://panel.example.test:2083");
        result.Reason.Should().BeNull();
    }

    /// <summary>A create sends the account, the limits as invariant numbers and the key to the account route.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_SendsTheAccountAndTheLimits()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var request = harness.Panel.Requests.Should().ContainSingle().Which;
        request.Url.Should().Be("https://panel.example.test:2304/v1/account");
        request.Form["key"].Should().Be(CwpSamples.ApiKey);
        request.Form["action"].Should().Be("add");
        request.Form["domain"].Should().Be(CwpSamples.DomainName);
        request.Form["user"].Should().Be(CwpSamples.Username);
        request.Form["pass"].Should().Be(CwpSamples.Password);
        request.Form["package"].Should().Be("default");
        request.Form["email"].Should().Be("acme@example.com", "the address is made from the user name and the domain, as the built in provider did");
        request.Body.Should().NotContain("owner", "the client's own address never reaches the panel");
        request.Form["inode"].Should().Be("0");
        request.Form["limit_nproc"].Should().Be("40");
        request.Form["limit_nofile"].Should().Be("150");
        request.Form["server_ips"].Should().Be(CwpSamples.IpAddress);
    }

    /// <summary>The saved port and the saved SSL switch of the server decide the address of the API.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_UsesThePortAndSchemeOfTheServer()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server(port: 2400, useSsl: false) };

        await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        harness.Panel.Requests.Should().ContainSingle().Which.Url.Should().Be("http://panel.example.test:2400/v1/account");
    }

    /// <summary>A server saved under the legacy CentOS Web Panel module keeps its key as the API token, and that key is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_ServerHasOnlyAnApiToken_SendsTheTokenAsTheKey()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var server = CwpSamples.Server(accessHash: null, apiToken: "legacy-token-0001");
        var context = CwpSamples.CreateContext() with { Server = server };

        await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        harness.Panel.Requests.Should().ContainSingle().Which.Form["key"].Should().Be("legacy-token-0001");
    }

    /// <summary>A server that has both keeps using its access key.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_ServerHasBothKeys_SendsTheAccessKey()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server(apiToken: "legacy-token-0001") };

        await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        harness.Panel.Requests.Should().ContainSingle().Which.Form["key"].Should().Be(CwpSamples.ApiKey);
    }

    /// <summary>The saved sign-in page port shows in the address handed back to the client.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_UsesTheSavedSignInPagePort()
    {
        var harness = new CwpHarness(userPanelPort: "2222");
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        result.ControlPanelUrl.Should().Be("https://panel.example.test:2222");
    }

    /// <summary>A create the panel refuses because the account is already there is answered as already applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_RefusedButTheAccountExists_ReturnsAlreadyApplied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.ProvisioningRef.Should().Be(CwpSamples.Username);
        result.ExistingDomain.Should().Be("existing.example.com");
    }

    /// <summary>A create the panel refuses for an account it does not hold is a refusal with a reason and no panel text.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_RefusedAndNoAccount_ReturnsRefusedWithoutThePanelsText()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        result.ProvisioningRef.Should().BeNull();
        result.ToString().Should().NotContain("Unauthorized");
    }

    /// <summary>An HTML error page is not the panel's API, so the plugin throws instead of guessing a verdict.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_AnswerIsAnHtmlPage_ThrowsWithoutThePage()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Html(PanelBodies.ErrorPage));

        var act = () => harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Message.Should().NotContain("Internal Server Error").And.NotContain("not authorized");
    }

    /// <summary>A refusal followed by a lookup that cannot be read leaves the state unknown, so the plugin throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_RefusedAndTheLookupIsUnusable_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Html(PanelBodies.ErrorPage));

        var act = () => harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A server saved without an API key cannot be called, and nothing is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_ServerHasNoApiKey_ThrowsAndSendsNothing()
    {
        var harness = new CwpHarness();
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server(accessHash: " ") };

        var act = () => harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A suspend the panel accepts is a success.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SuspendAccount_PanelAccepts_Succeeds()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(CwpSamples.Server(), CwpSamples.Service(), "overdue"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["action"].Should().Be("susp");
        form["user"].Should().Be(CwpSamples.Username);
    }

    /// <summary>A suspend the panel refuses for an account that is already suspended is already applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SuspendAccount_RefusedAndAlreadySuspended_ReturnsAlreadyApplied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.SuspendedAccount));

        var result = await harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(CwpSamples.Server(), CwpSamples.Service(), "overdue"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>A suspend the panel refuses for an active account is a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SuspendAccount_RefusedAndStillActive_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(CwpSamples.Server(), CwpSamples.Service(), "overdue"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
    }

    /// <summary>A suspend of an account the panel does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SuspendAccount_RefusedAndNoAccount_ReturnsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(CwpSamples.Server(), CwpSamples.Service(), "overdue"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A service with no reference has no account, so nothing is sent and the answer is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SuspendAccount_ServiceHasNoReference_ReturnsNotFoundWithoutCallingThePanel()
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.SuspendAccountAsync(
            new PanelSuspendContext(CwpSamples.Server(), CwpSamples.Service(null), "overdue"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>An unsuspend the panel accepts is a success.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnsuspendAccount_PanelAccepts_Succeeds()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.UnsuspendAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Panel.Requests.Should().ContainSingle().Which.Form["action"].Should().Be("unsp");
    }

    /// <summary>An unsuspend the panel refuses for an account that is already active is already applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnsuspendAccount_RefusedAndAlreadyActive_ReturnsAlreadyApplied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.UnsuspendAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>An unsuspend the panel refuses for a suspended account is a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnsuspendAccount_RefusedAndStillSuspended_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.SuspendedAccount));

        var result = await harness.Plugin.UnsuspendAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
    }

    /// <summary>A terminate the panel accepts is a success and sends the placeholder address the panel demands.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateAccount_PanelAccepts_SucceedsWithThePlaceholderAddress()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(CwpSamples.Server(), CwpSamples.Service(), "cancelled"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["action"].Should().Be("del");
        form["email"].Should().Be("acme@terminated.local");
    }

    /// <summary>A terminate the panel refuses because the account is gone is already applied, never not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateAccount_RefusedAndTheAccountIsGone_ReturnsAlreadyApplied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(CwpSamples.Server(), CwpSamples.Service(), "cancelled"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>A terminate the panel refuses while the account still exists is a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateAccount_RefusedAndTheAccountRemains_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(CwpSamples.Server(), CwpSamples.Service(), "cancelled"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
    }

    /// <summary>A terminate whose absence cannot be confirmed throws, so the host retries instead of assuming the account is gone.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateAccount_RefusedAndTheLookupIsUnusable_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.Refused));

        var act = () => harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(CwpSamples.Server(), CwpSamples.Service(), "cancelled"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A service with no reference has no account, which is the state a terminate wants: nothing is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateAccount_ServiceHasNoReference_ReturnsAlreadyAppliedWithoutCallingThePanel()
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(CwpSamples.Server(), CwpSamples.Service(null), "cancelled"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A package change sends the new package and the placeholder address to the package route.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePackage_PanelAccepts_SendsThePackage()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePackage, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(CwpSamples.Server(), CwpSamples.Service(), new PanelPackage("premium")), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["action"].Should().Be("udp");
        form["user"].Should().Be(CwpSamples.Username);
        form["newpackage"].Should().Be("premium");
        form["email"].Should().Be("acme@change.local");
    }

    /// <summary>A package change for an account the panel does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePackage_RefusedAndNoAccount_ReturnsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePackage, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(CwpSamples.Server(), CwpSamples.Service(), new PanelPackage("premium")), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A package change the panel refuses for an existing account is a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePackage_RefusedForAnExistingAccount_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePackage, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(CwpSamples.Server(), CwpSamples.Service(), new PanelPackage("premium")), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
    }

    /// <summary>A password change sends the new password to the password route.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePassword_PanelAccepts_SendsThePassword()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(CwpSamples.Server(), CwpSamples.Service(), "New-pass-0002"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["action"].Should().Be("udp");
        form["user"].Should().Be(CwpSamples.Username);
        form["pass"].Should().Be("New-pass-0002");
    }

    /// <summary>A password change for an account the panel does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePassword_RefusedAndNoAccount_ReturnsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(CwpSamples.Server(), CwpSamples.Service(), "New-pass-0002"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A password the panel refuses for an existing account is a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePassword_RefusedForAnExistingAccount_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(CwpSamples.Server(), CwpSamples.Service(), "New-pass-0002"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
    }

    /// <summary>A sign-in link is the session address the panel issued, asked for on the session route.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_PanelIssuesASession_ReturnsTheAddress()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Session));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), "198.51.100.7"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Url.Should().Be(PanelBodies.SessionUrl);
        harness.Panel.Requests.Should().ContainSingle().Which.Path.Should().Be("/v1/user_session");
    }

    /// <summary>A session the panel issued for somebody else is never handed over; the account is looked up instead.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_SessionIsForAnotherAccount_IsNotHandedOver()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Session));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service("someoneelse"), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        result.Url.Should().BeNull();
    }

    /// <summary>No session for an account that exists is a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_NoSessionForAnExistingAccount_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
    }

    /// <summary>A service with no reference has no account to sign in to.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_ServiceHasNoReference_ReturnsNotFoundWithoutCallingThePanel()
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(null), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>The panel reports no usage figures, so the operation is not supported.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetUsage_IsNotSupported()
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.GetUsageAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>The panel does not enable an account list, so listing is not supported.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_IsNotSupported()
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(CwpSamples.Server(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        result.Accounts.Should().BeEmpty();
        harness.Panel.Requests.Should().BeEmpty();
    }
}
