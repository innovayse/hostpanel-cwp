using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The addresses the plugin calls and shows: the API address and the sign-in page address are built from the saved server by
/// the SDK, and the plugin only chooses the default API port and the sign-in page port. Every test reads the request the
/// stand-in panel recorded.
/// </summary>
public sealed class CwpServerAddressTests
{
    /// <summary>A server with no saved port is reached on the panel's own API port.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_ServerHasNoPort_UsesTheDefaultApiPort()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));

        await harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        harness.Panel.Requests.Should().ContainSingle().Which.Url.Should().Be("https://panel.example.test:2304/v1/account");
    }

    /// <summary>A saved port wins over the panel's default API port.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_ServerHasAPort_UsesThatPort()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server(port: 8443) };

        await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        harness.Panel.Requests.Should().ContainSingle().Which.Url.Should().Be("https://panel.example.test:8443/v1/account");
    }

    /// <summary>A bare IPv6 host is written in brackets in the address the panel is called on.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_Ipv6Host_IsBracketedInTheRequestAddress()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server() with { Hostname = "2001:db8::1" } };

        await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        harness.Panel.Requests.Should().ContainSingle().Which.Url.Should().Be("https://[2001:db8::1]:2304/v1/account");
    }

    /// <summary>The sign-in page address uses the plugin setting for its port and https, even when the API is reached without SSL.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_SignInPage_UsesTheSettingPortOverHttps()
    {
        var harness = new CwpHarness(userPanelPort: "2222");
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Ok));
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server(useSsl: false) };

        var result = await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        result.ControlPanelUrl.Should().Be("https://panel.example.test:2222");
    }

    /// <summary>A saved host name that is not a host name is a refusal, and nothing is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_HostNameWithAPath_ReturnsRefusedAndSendsNothing()
    {
        var harness = new CwpHarness();
        var context = CwpSamples.CreateContext() with { Server = CwpSamples.Server() with { Hostname = "panel.example.test/admin" } };

        var result = await harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Panel.Requests.Should().BeEmpty();
    }
}
