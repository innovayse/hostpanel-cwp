using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>
/// The SDK contract checks for the client a plugin gets from the transport (a redirect is returned as it is, a self
/// signed certificate is trusted only for the server the operator allowed), and what the panel client does with a
/// request that fails. The contract checks run against a transport double with real sockets, because the host's own
/// transport sits behind an address guard.
/// </summary>
public sealed class CwpTransportTests
{
    /// <summary>The id of the server the operator allowed a self signed certificate for.</summary>
    private const int AllowedServerId = 7;

    /// <summary>The client from the transport returns a redirect answer as it is and makes no second request.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateClient_RedirectAnswer_IsNotFollowed()
    {
        var transport = new SelfSignedTransport(AllowedServerId);

        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(() => transport.CreateClient());
    }

    /// <summary>A server whose setting is off is refused a self signed certificate, with or without the server.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateClient_SelfSignedSettingOff_IsRefused()
    {
        await using var listener = SelfSignedListener.Start();

        await PanelTransportContract.AssertSelfSignedIsRefusedByDefaultAsync(
            new SelfSignedTransport(AllowedServerId),
            Server(1, listener.Port));
    }

    /// <summary>A server whose setting is on is trusted at its own host name and port and nowhere else.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateClient_SelfSignedSettingOn_IsAcceptedForTheServerOnly()
    {
        await using var listener = SelfSignedListener.Start();

        await PanelTransportContract.AssertSelfSignedIsAcceptedForTheServerOnlyAsync(
            new SelfSignedTransport(AllowedServerId),
            Server(AllowedServerId, listener.Port));
    }

    /// <summary>An answer larger than the limit is not read: the call fails and names no panel text.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_AnswerOverTheLimit_Throws()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(new string('a', (8 * 1024 * 1024) + 1)));

        var act = () => harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Message.Should().Contain("larger than the limit");
    }

    /// <summary>A panel that cannot be reached fails the call with a message that holds no address.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_PanelDown_ThrowsWithoutTheAddress()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Down());

        var act = () => harness.Plugin.CreateAccountAsync(CwpSamples.CreateContext(), CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<HttpRequestException>();
        thrown.Which.Message.Should().NotContain(CwpSamples.Hostname);
    }

    /// <summary>Builds a server on the listener's host name.</summary>
    /// <param name="id">The server id.</param>
    /// <param name="port">The port of the listener.</param>
    /// <returns>The connection.</returns>
    private static PanelServerConnection Server(int id, int port)
    {
        return new PanelServerConnection(id, "local", SelfSignedListener.HostName, null, port, true, null, null, null);
    }
}
