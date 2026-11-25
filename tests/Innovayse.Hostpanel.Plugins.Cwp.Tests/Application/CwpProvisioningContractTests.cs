using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The promises of <see cref="IProvisioningPanelPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="ProvisioningContract"/> against a stand-in panel. Each panel is scripted as a real one behaves: the first call
/// succeeds and every repeat is refused, so the plugin has to settle the repeat by asking about the account.
/// </summary>
public sealed class CwpProvisioningContractTests
{
    /// <summary>Repeating a create answers already applied with the same reference and never creates twice.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Create_IsIdempotent()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok), StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        var first = await ProvisioningContract.AssertCreateIsIdempotentAsync(
            harness.Plugin, CwpSamples.CreateContext(), 3, CancellationToken.None);

        first.ProvisioningRef.Should().Be(CwpSamples.Username);
    }

    /// <summary>Repeating a suspend is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_IsIdempotent()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok), StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.SuspendedAccount));

        await ProvisioningContract.AssertSuspendIsIdempotentAsync(
            harness.Plugin, new PanelSuspendContext(CwpSamples.Server(), CwpSamples.Service(), "overdue"), 3, CancellationToken.None);
    }

    /// <summary>Repeating an unsuspend is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Unsuspend_IsIdempotent()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok), StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));

        await ProvisioningContract.AssertUnsuspendIsIdempotentAsync(harness.Plugin, CwpSamples.Account(), 3, CancellationToken.None);
    }

    /// <summary>Repeating a terminate is a success every time, even once the account is gone.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Terminate_IsIdempotent()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok), StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));

        await ProvisioningContract.AssertTerminateIsIdempotentAsync(
            harness.Plugin, new PanelTerminateContext(CwpSamples.Server(), CwpSamples.Service(), "cancelled"), 3, CancellationToken.None);
    }

    /// <summary>Repeating a package change is a success every time, even when the panel refuses the repeat.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePackage_IsIdempotent()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok), StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.PremiumAccount));

        await ProvisioningContract.AssertChangePackageIsIdempotentAsync(
            harness.Plugin,
            new PanelChangePackageContext(CwpSamples.Server(), CwpSamples.Service(), new PanelPackage("premium")),
            3,
            CancellationToken.None);
    }

    /// <summary>Repeating a password change is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePassword_IsIdempotent()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Json(PanelBodies.Ok));

        await ProvisioningContract.AssertChangePasswordIsIdempotentAsync(
            harness.Plugin,
            new PanelChangePasswordContext(CwpSamples.Server(), CwpSamples.Service(), "New-pass-0002"),
            3,
            CancellationToken.None);
    }

    /// <summary>An account the panel does not hold is not found for every operation that can say so, and nothing throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnknownAccount_IsNotFound()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.NoAccount));
        harness.Panel.Script(CwpEndpoints.AccountDetail, StubReply.Json(PanelBodies.NoAccount));

        await ProvisioningContract.AssertUnknownAccountIsNotFoundAsync(
            harness.Plugin, CwpSamples.Account("ghost"), new PanelPackage("premium"), CancellationToken.None);
    }

    /// <summary>No context, result or log line of the plugin prints the key, a password or the panel's sentence.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Secrets_NeverAppearInAResultOrTheLog()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok), StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.Account, "list", StubReply.Json(PanelBodies.ActiveAccount));
        harness.Panel.Script(CwpEndpoints.ChangePassword, StubReply.Json(PanelBodies.Refused));
        harness.Panel.Script(CwpEndpoints.UserSession, StubReply.Json(PanelBodies.Session));
        harness.Panel.Script(CwpEndpoints.TestConnection, StubReply.Down());
        var context = CwpSamples.CreateContext();

        var created = await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);
        var repeated = await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);
        var password = await harness.Plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(CwpSamples.Server(), CwpSamples.Service(), "New-pass-0002"), CancellationToken.None);
        var sso = await harness.Plugin.CreateSsoLinkAsync(
            new PanelSsoContext(CwpSamples.Server(), CwpSamples.Service(), null), CancellationToken.None);
        var connection = await harness.Plugin.TestConnectionAsync(new PanelTestConnectionContext(CwpSamples.Server()), CancellationToken.None);

        string?[] secrets = [CwpSamples.ApiKey, CwpSamples.Password, "New-pass-0002", PanelBodies.SessionUrl, PanelBodies.RefusalSentence];
        foreach (var printed in new object[] { context, created, repeated, password, sso, connection })
        {
            ProvisioningContract.AssertHidesSecrets(printed, secrets);
        }

        harness.Log.Messages.Should().NotBeEmpty();
        harness.Log.Messages.Should().NotContain(message => secrets.Any(secret => secret != null && message.Contains(secret)));
    }
}
