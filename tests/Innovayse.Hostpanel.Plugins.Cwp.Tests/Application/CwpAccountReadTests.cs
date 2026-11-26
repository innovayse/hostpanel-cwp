using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Application;

/// <summary>
/// The account read: one account of a server, taken from the account list filtered to its user name, because only the list
/// carries the server address the account is bound to. The read is checked against the SDK's own contract.
/// </summary>
public sealed class CwpAccountReadTests
{
    /// <summary>An account the list holds is answered with its domain, state, package, sign-in page and server address, and the list is asked for that user name only.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_AccountIsListed_ReturnsItWithTheServerAddress()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountListWithAddresses));

        var result = await ProvisioningContract.AssertAccountIsWellFormedAsync(
            harness.Plugin, CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Should().Be(new PanelAccount(
            "acme", "acme.example.com", PanelAccountStatus.Active, "default", "https://panel.example.test:2083")
        {
            IpAddress = "203.0.113.10",
        });
        var request = harness.Panel.Requests.Should().ContainSingle().Subject;
        request.Path.Should().Be(CwpEndpoints.Account);
        request.Form["action"].Should().Be("list");
        request.Form["user"].Should().Be(CwpSamples.Username);
    }

    /// <summary>A panel that ignores the filter and lists every account still gives the account that was asked for, whatever the case of its name, under the reference the host asked with.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_PanelListsEveryAccount_PicksTheAskedOne()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountListWithAddresses));

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account("GLOBEX"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.ProvisioningRef.Should().Be("GLOBEX");
        result.Value.Status.Should().Be(PanelAccountStatus.Suspended);
        result.Value.IpAddress.Should().Be("2001:db8::5");
    }

    /// <summary>An address the panel sent blank, as a word or not at all is unknown, not passed on.</summary>
    /// <param name="user">The account whose address is not usable.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("initech")]
    [InlineData("hooli")]
    [InlineData("umbrella")]
    public async Task GetAccount_NoUsableAddress_LeavesItUnknown(string user)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountListWithAddresses));

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account(user), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.IpAddress.Should().BeNull();
    }

    /// <summary>An account the list does not hold, and a list with no accounts at all, are not found.</summary>
    /// <param name="body">The list the panel answers with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("""{"status":"OK","msj":[]}""")]
    [InlineData("""{"status":"OK","msj":[{"username":"globex","domain":"globex.example.com","status":"active"}]}""")]
    public async Task GetAccount_AccountIsNotListed_ReturnsNotFound(string body)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(body));

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A service with no reference has no account to read, and the panel is not called.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_ServiceHasNoReference_ReturnsNotFoundWithoutCallingThePanel()
    {
        var harness = new CwpHarness();

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account(null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A list the panel refuses is a refusal with a reason, and neither the key nor the panel's sentence is logged.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_PanelRefuses_ReturnsRefusedAndLogsNoPanelText()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.Refused));

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Log.Messages.Should().NotBeEmpty();
        harness.Log.Messages.Should().NotContain(message => message.Contains(CwpSamples.ApiKey) || message.Contains(PanelBodies.RefusalSentence));
    }

    /// <summary>A server saved with a host name that cannot make an address is refused before anything is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_ServerAddressIsNotUsable_ReturnsRefusedWithoutCallingThePanel()
    {
        var harness = new CwpHarness();
        var context = new PanelAccountContext(CwpSamples.Server() with { Hostname = "not a host name" }, CwpSamples.Service());

        var result = await harness.Plugin.GetAccountAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(PanelRefusalReason.Other);
        harness.Panel.Requests.Should().BeEmpty();
    }

    /// <summary>A panel that holds no account and answers its documented sentence holds no such account: not found, and nothing is logged as a warning.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_PanelAnswersTheDocumentedEmptyReply_ReturnsNotFoundWithoutAWarning()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.NoRecords));

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Log.Warnings.Should().BeEmpty();
    }

    /// <summary>A panel that holds no account and answers its sentence in place of the list holds no such account: not found, and the sentence is logged with the key masked.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetAccount_PanelHoldsNoAccounts_ReturnsNotFoundAndLogsTheMaskedSentence()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.NoAccountsSentence));

        var result = await harness.Plugin.GetAccountAsync(CwpSamples.Account(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Log.Messages.Should().ContainSingle(message => message.Contains("not a list") && message.Contains("No accounts on this server for key [key]"));
        harness.Log.Warnings.Should().ContainSingle(message => message.Contains("not a list"));
        harness.Log.Messages.Should().NotContain(message => message.Contains(CwpSamples.ApiKey));
    }

    /// <summary>An answer that is not the panel's list leaves the state unknown, so the call throws and repeats nothing from the page.</summary>
    /// <param name="body">The answer that is not a list.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("""{"status":"OK","msj":{"accounts":0}}""")]
    [InlineData("<html>not json</html>")]
    public async Task GetAccount_AnswerIsNotAList_Throws(string body)
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Html(body));

        var act = () => harness.Plugin.GetAccountAsync(CwpSamples.Account(), CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Message.Should().NotContain(body);
    }

    /// <summary>The account listing carries the server address of each account too.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListAccounts_PanelSendsAddresses_ReportsThem()
    {
        var harness = new CwpHarness();
        harness.Panel.Script(CwpEndpoints.Account, StubReply.Json(PanelBodies.AccountListWithAddresses));

        var result = await harness.Plugin.ListAccountsAsync(new PanelListAccountsContext(CwpSamples.Server(), null), CancellationToken.None);

        result.Accounts.Select(account => account.IpAddress).Should().Equal("203.0.113.10", "2001:db8::5", null, null, null);
        harness.Panel.Requests.Should().ContainSingle().Which.Form.Should().NotContainKey("user");
    }
}
