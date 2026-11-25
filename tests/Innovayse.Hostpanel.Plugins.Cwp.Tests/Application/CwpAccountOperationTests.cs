using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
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
        request.Form["email"].Should().Be("owner@example.com", "the account's contact address is the client's own");
        request.Form["inode"].Should().Be("0");
        request.Form["limit_nproc"].Should().Be("40");
        request.Form["limit_nofile"].Should().Be("150");
        request.Form["server_ips"].Should().Be(CwpSamples.IpAddress);
        request.Form.Should().NotContainKey("autossl").And.NotContainKey("backup", "the defaults of the panel stay in force");
    }

    /// <summary>The saved inode limit, the free SSL switch and the backup switch are sent on a create.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_SavedAccountDefaults_AreSent()
    {
        var harness = new CwpHarness(inodeLimit: "250000", autoSslOnCreate: "true", backupOnCreate: "True");
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["inode"].Should().Be("250000");
        form["autossl"].Should().Be("1");
        form["backup"].Should().Be("on");
    }

    /// <summary>A switch that is off or not a boolean is left out, and an inode limit that is not a number is the default.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_SwitchesOffOrUnusable_AreLeftOut()
    {
        var harness = new CwpHarness(inodeLimit: "lots", autoSslOnCreate: "false", backupOnCreate: "yes");
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["inode"].Should().Be("0");
        form.Should().NotContainKey("autossl").And.NotContainKey("backup");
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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Html(PanelBodies.ErrorPage));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.SuspendedAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.SuspendedAccount));

        var result = await harness.Plugin.UnsuspendAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
    }

    /// <summary>A terminate the panel accepts is a success and sends the user name only, no invented address.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateAccount_PanelAccepts_SucceedsAndSendsNoAddress()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(CwpSamples.Server(), CwpSamples.Service(), "cancelled"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["action"].Should().Be("del");
        form.Should().NotContainKey("email");
    }

    /// <summary>A terminate the panel refuses because the account is gone is already applied, never not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateAccount_RefusedAndTheAccountIsGone_ReturnsAlreadyApplied()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.Refused));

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

    /// <summary>A package change sends the new package name to the account update route.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePackage_PanelAccepts_SendsThePackage()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        var result = await harness.Plugin.ChangePackageAsync(
            new PanelChangePackageContext(CwpSamples.Server(), CwpSamples.Service(), new PanelPackage("premium")), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var request = harness.Panel.Requests.Should().ContainSingle().Which;
        request.Path.Should().Be(CwpEndpoints.Account);
        request.Path.Should().NotBe("/v1/changepack");
        var form = request.Form;
        form["action"].Should().Be("udp");
        form["user"].Should().Be(CwpSamples.Username);
        form["package"].Should().Be("premium");
        form.Should().NotContainKey("newpackage");
        form.Should().NotContainKey("email");
    }

    /// <summary>A package change for an account the panel does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePackage_RefusedAndNoAccount_ReturnsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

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
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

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
        var request = harness.Panel.Requests.Should().ContainSingle().Which;
        request.Path.Should().Be("/v1/user_session");
        request.Form["action"].Should().Be("list");
        request.Form["timer"].Should().Be("1", "the panel counts the timer in hours and defaults to 15");
    }

    /// <summary>A session the panel issued for somebody else is never handed over; the account is looked up instead.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_SessionIsForAnotherAccount_IsNotHandedOver()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Session));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service("someoneelse"), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        result.Url.Should().BeNull();
    }

    /// <summary>
    /// A session reply that says the user does not exist is not found, settled by that sentence alone: the account list is
    /// not asked, and nothing is logged as a fault.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_PanelSaysTheUserDoesNotExist_ReturnsNotFoundWithoutReadingTheList()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.UserMissing));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        result.Url.Should().BeNull();
        harness.Panel.Requests.Should().ContainSingle().Which.Path.Should().Be(CwpEndpoints.UserSession);
        harness.Log.Messages.Should().NotContain(message => message.Contains("CWP issued no session"));
    }

    /// <summary>The sentence is read ignoring case, so a spelling of it in capitals is the same answer.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_PanelSaysTheUserDoesNotExistInCapitals_ReturnsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json("""{"status":"Error","msj":"User does not exist."}"""));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// A session reply for an account the panel does not hold, on a server that holds no account at all, is not found even when
    /// the panel's own sentence is something else: the empty list settles it, where it used to end in an exception.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_NoSessionAndThePanelHoldsNoAccounts_ReturnsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccountsSentence));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// Every operation that names the user is not found when the panel says the user does not exist, without a read of the
    /// account list; a terminate counts the missing account as already gone.
    /// </summary>
    /// <param name="operation">The operation under test.</param>
    /// <param name="expected">The outcome of the operation.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(CwpOperation.Suspend, PanelOperationOutcome.NotFound)]
    [InlineData(CwpOperation.Unsuspend, PanelOperationOutcome.NotFound)]
    [InlineData(CwpOperation.ChangePackage, PanelOperationOutcome.NotFound)]
    [InlineData(CwpOperation.ChangePassword, PanelOperationOutcome.NotFound)]
    [InlineData(CwpOperation.Terminate, PanelOperationOutcome.AlreadyApplied)]
    public async Task Operation_PanelSaysTheUserDoesNotExist_IsNotFoundWithoutReadingTheList(CwpOperation operation, PanelOperationOutcome expected)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.UserMissing));
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Json(PanelBodies.UserMissing));

        var result = await CwpOperationRunner.Run(harness, operation);

        result.Outcome.Should().Be(expected);
        harness.Panel.Requests.Should().ContainSingle("the panel's sentence settles it and no list is read");
    }

    /// <summary>A usage read that the panel answers with "user does not exist" is not found, without a read of the account list.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetUsage_PanelSaysTheUserDoesNotExist_ReturnsNotFoundWithoutReadingTheList()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.UserMissing));

        var result = await harness.Plugin.GetUsageAsync(CwpSamples.Account("ghost"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Panel.Requests.Should().ContainSingle().Which.Path.Should().Be(CwpEndpoints.AccountDetail);
    }

    /// <summary>An error reply for an account the panel holds is a refusal, not an exception, and its sentence is logged with the key masked.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_ErrorReplyForAnExistingAccount_ReturnsRefusedAndLogsTheMaskedSentence()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        var result = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Log.Messages.Should().Contain(message => message.Contains("Unauthorized action"));
        harness.Log.Messages.Should().NotContain(message => message.Contains(CwpSamples.ApiKey));
    }

    /// <summary>A body that is not the panel's API at all still leaves the state unknown, so the call throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_BodyIsNotThePanelsApi_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Html(PanelBodies.ErrorPage));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Html(PanelBodies.ErrorPage));

        var act = () => harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>No session for an account that exists is a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateSsoLink_NoSessionForAnExistingAccount_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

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

    /// <summary>A create for a client with no email address is refused before the panel is called, and no address is invented.</summary>
    /// <param name="email">The client's address.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task CreateAccount_ClientHasNoEmail_IsRefusedWithoutCallingThePanel(string? email)
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(email), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A create for a server saved with only a host name is refused, because a host name is not an IP address.</summary>
    /// <param name="ipAddress">The server's saved address.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task CreateAccount_ServerHasNoIpAddress_IsRefusedWithoutCallingThePanel(string? ipAddress)
    {
        var harness = new CwpHarness();
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server(ipAddress: ipAddress) };

        var result = await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>The saved process and open file limits are the ones sent on a create.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_SavedLimits_AreSent()
    {
        var harness = new CwpHarness(processLimit: "80", openFileLimit: "300");
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["limit_nproc"].Should().Be("80");
        form["limit_nofile"].Should().Be("300");
    }

    /// <summary>A limit setting that is not a positive whole number falls back to the documented default.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_UnusableLimits_FallBackToTheDefaults()
    {
        var harness = new CwpHarness(processLimit: "-5", openFileLimit: "many");
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["limit_nproc"].Should().Be("40");
        form["limit_nofile"].Should().Be("150");
    }

    /// <summary>The usage is read from the account detail, converted from megabytes to bytes, with a zero limit as no limit.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetUsage_PanelReportsFigures_ReturnsThemInBytes()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.UsageDetail));

        var result = await harness.Plugin.GetUsageAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var usage = result.Usage!;
        usage.DiskUsedBytes.Should().Be(250L * 1024 * 1024);
        usage.DiskLimitBytes.Should().Be(1000L * 1024 * 1024);
        usage.BandwidthUsedBytes.Should().Be(12L * 1024 * 1024);
        usage.BandwidthLimitBytes.Should().BeNull();
        usage.MailboxesUsed.Should().Be(3);
        usage.MailboxesLimit.Should().Be(10);
        usage.DatabasesUsed.Should().Be(2);
        usage.DatabasesLimit.Should().Be(5);
        usage.DomainsUsed.Should().Be(2);
        usage.DomainsLimit.Should().Be(4);
        var form = harness.Panel.Requests.Should().ContainSingle().Which.Form;
        form["action"].Should().Be("list");
        form["user"].Should().Be(CwpSamples.Username);
    }

    /// <summary>A reply without usage for an account the panel does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetUsage_NoAccount_ReturnsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

        var result = await harness.Plugin.GetUsageAsync(CwpSamples.Account("ghost"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>An account the panel holds but cannot report figures for leaves the state unknown, so the call throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetUsage_AccountWithoutFigures_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.ActiveAccount));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        var act = () => harness.Plugin.GetUsageAsync(CwpSamples.Account(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A service with no reference has no account to read usage for, and the panel is not called.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetUsage_ServiceHasNoReference_ReturnsNotFoundWithoutCallingThePanel()
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.GetUsageAsync(CwpSamples.Account(null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>The account list maps each named account, its state and package, and skips an entry with no user name.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_PanelAnswersTheList_ReturnsTheNamedAccounts()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountList));

        var result = await harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(CwpSamples.Server(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.NextCursor.Should().BeNull();
        result.Accounts.Should().Equal(
            new PanelAccount("acme", "acme.example.com", PanelAccountStatus.Active, "default", "https://panel.example.test:2083"),
            new PanelAccount("globex", "globex.example.com", PanelAccountStatus.Suspended, "premium", "https://panel.example.test:2083"));
        harness.Panel.Requests.Should().ContainSingle().Which.Form["action"].Should().Be("list");
    }

    /// <summary>A long list is handed over in pages of 50, each with the cursor of the next one, until the last has none.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_MoreThanAPage_IsPagedByCursor()
    {
        var harness = new CwpHarness();
        var entries = Enumerable.Range(1, 60).Select(number => "{\"username\":\"user" + number + "\",\"domain\":\"d" + number + ".example.com\"}");
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json("{\"status\":\"OK\",\"msj\":[" + string.Join(",", entries) + "]}"));

        var first = await harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(CwpSamples.Server(), null), CancellationToken.None);
        var second = await harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(CwpSamples.Server(), first.NextCursor), CancellationToken.None);

        first.Accounts.Should().HaveCount(50);
        first.NextCursor.Should().Be("50");
        second.Accounts.Should().HaveCount(10);
        second.Accounts[0].ProvisioningRef.Should().Be("user51");
        second.NextCursor.Should().BeNull();
    }

    /// <summary>A list the panel refuses is a refusal with a reason and no panel text.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_PanelRefuses_ReturnsRefused()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));

        var result = await harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(CwpSamples.Server(), null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        result.Accounts.Should().BeEmpty();
    }
}
