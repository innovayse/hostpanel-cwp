using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>The host's transport as the plugin sees it: a client with no base address, here backed by the stand-in panel.</summary>
public sealed class StubPanelTransport : IPanelTransport
{
    /// <summary>The stand-in panel every client sends to.</summary>
    private readonly StubPanelHandler _panel;

    /// <summary>Initializes a new instance of the <see cref="StubPanelTransport"/> class.</summary>
    /// <param name="panel">The stand-in panel every client sends to.</param>
    public StubPanelTransport(StubPanelHandler panel)
    {
        _panel = panel;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        return new HttpClient(_panel, disposeHandler: false);
    }
}
