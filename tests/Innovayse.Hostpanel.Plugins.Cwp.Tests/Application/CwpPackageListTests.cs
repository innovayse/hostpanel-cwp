using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The package listing of a server: the packages the panel offers with the limits it reports, checked against the SDK's own
/// contract. A refusal is an outcome, and a reply that is not a list leaves the state unknown.
/// </summary>
public sealed class CwpPackageListTests
{
    /// <summary>The panel's packages are listed with their limits in bytes and counts; the limits the panel does not report stay unknown.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListPackages_PanelAnswersTheList_ReturnsThePackagesWithTheirLimits()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.PackageList));

        var packages = await ProvisioningContract.AssertPackagesAreWellFormedAsync(
            harness.Plugin, CwpSamples.Server(), CancellationToken.None);

        packages.Should().Equal(
            new PanelPackageDetails("default", 20000L * 1024 * 1024, 100000L * 1024 * 1024, null, 10, 5, null),
            new PanelPackageDetails("unlimited", null, null, null, null, null, null));
        harness.Panel.Requests.Should().ContainSingle().Which.Form["action"].Should().Be("list");
    }

    /// <summary>A panel with no packages answers an empty list, which is not a refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListPackages_PanelHasNone_ReturnsAnEmptyList()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.EmptyPackageList));

        var result = await harness.Plugin.ListPackagesAsync(new PanelListPackagesContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Should().BeEmpty();
    }

    /// <summary>A list the panel refuses is an access denied refusal, as the panel refuses a key it does not accept, and neither the key nor the panel's sentence is logged.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListPackages_PanelRefuses_ReturnsRefusedAndLogsNoPanelText()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Json(PanelBodies.Refused));

        var result = await harness.Plugin.ListPackagesAsync(new PanelListPackagesContext(CwpSamples.Server()), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.AccessDenied);
        harness.Log.Messages.Should().NotBeEmpty();
        harness.Log.Messages.Should().NotContain(message => message.Contains(CwpSamples.ApiKey) || message.Contains(PanelBodies.RefusalSentence));
    }

    /// <summary>An answer that is not the panel's list leaves the state unknown, so the call throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListPackages_AnswerIsNotAList_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Packages, StubReply.Html(PanelBodies.ErrorPage));

        var act = () => harness.Plugin.ListPackagesAsync(new PanelListPackagesContext(CwpSamples.Server()), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
