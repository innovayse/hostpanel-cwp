using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How long the panel client waits for an answer.</summary>
public sealed class CwpApiClientTimeoutTests
{
    /// <summary>The clock that records the deadlines.</summary>
    private readonly RecordingTimeProvider _time = new();

    /// <summary>The client under test, on a panel that cannot be reached: only the deadline of the call matters.</summary>
    private readonly CwpApiClient _client;

    /// <summary>Initializes a new instance of the <see cref="CwpApiClientTimeoutTests"/> class.</summary>
    public CwpApiClientTimeoutTests()
    {
        var panel = new StubPanelHandler();
        panel.Script(CwpEndpoints.Account, StubReply.Down());
        _client = new CwpApiClient(new StubPanelTransport(panel), new PluginHttp(_time), new CapturingLogger());
    }

    /// <summary>A create gets most of the 120 seconds the host allows it: a real panel often needs more than 30.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateAccount_WaitsLongerThanAnOrdinaryCall()
    {
        var account = new CwpNewAccount(
            CwpSamples.DomainName, CwpSamples.Username, CwpSamples.Password, "default", "owner@example.com", 0, 40, 150, CwpSamples.IpAddress, true, true);

        var act = () => _client.CreateAccountAsync(Connection(), account, CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>();
        _time.Deadlines.Should().Equal(TimeSpan.FromSeconds(110));
    }

    /// <summary>Every other account action keeps the ordinary limit.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SuspendAccount_KeepsTheOrdinaryLimit()
    {
        var act = () => _client.SuspendAccountAsync(Connection(), CwpSamples.Username, CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>();
        _time.Deadlines.Should().Equal(TimeSpan.FromSeconds(30));
    }

    /// <summary>Builds the connection to the sample server.</summary>
    /// <returns>The connection.</returns>
    private static CwpConnection Connection()
    {
        return new CwpConnection("https://panel.example.test:2304", CwpSamples.ApiKey, "https://panel.example.test:2083", CwpSamples.Server());
    }
}
