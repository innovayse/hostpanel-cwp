using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>
/// How the reply to an account detail call is read. A failed lookup must never read as "not found", because a caller
/// would then believe an account is gone.
/// </summary>
public sealed class CwpAccountLookupReaderTests
{
    /// <summary>An account sent as one object is found with its domain and state.</summary>
    [Fact]
    public void Read_ObjectPayload_IsFound()
    {
        var lookup = CwpAccountLookupReader.Read(PanelBodies.SuspendedAccount, "acme");

        lookup.Outcome.Should().Be(CwpLookupOutcome.Found);
        lookup.Account!.User.Should().Be("acme");
        lookup.Account.Domain.Should().Be("existing.example.com");
        lookup.Account.Suspended.Should().BeTrue();
    }

    /// <summary>The user name is compared ignoring case.</summary>
    [Fact]
    public void Read_UserNameInAnotherCase_IsFound()
    {
        CwpAccountLookupReader.Read(PanelBodies.ActiveAccount, "ACME").Outcome.Should().Be(CwpLookupOutcome.Found);
    }

    /// <summary>An account sent among a list is found, and the others are skipped.</summary>
    [Fact]
    public void Read_ListPayload_FindsTheAskedAccount()
    {
        const string body = """{"status":"OK","msj":[{"user":"other","domain":"a.example.com"},"junk",{"user":"acme","domain":"b.example.com","suspended":1}]}""";

        var lookup = CwpAccountLookupReader.Read(body, "acme");

        lookup.Outcome.Should().Be(CwpLookupOutcome.Found);
        lookup.Account!.Domain.Should().Be("b.example.com");
        lookup.Account.Suspended.Should().BeTrue();
    }

    /// <summary>The package of an account is read when the panel sends it, and is null when it does not.</summary>
    [Fact]
    public void Read_Package_IsReadWhenSent()
    {
        CwpAccountLookupReader.Read(PanelBodies.PremiumAccount, "acme").Account!.Package.Should().Be("premium");
        CwpAccountLookupReader.Read(PanelBodies.ActiveAccount, "acme").Account!.Package.Should().BeNull();
    }

    /// <summary>An account sent without a domain has an empty one.</summary>
    [Fact]
    public void Read_NoDomain_IsEmpty()
    {
        const string body = """{"status":"OK","msj":{"user":"acme"}}""";

        CwpAccountLookupReader.Read(body, "acme").Account!.Domain.Should().BeEmpty();
    }

    /// <summary>A success that holds another account, or none, is not found.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("""{"status":"OK","msj":[]}""")]
    [InlineData("""{"status":"OK","msj":{"user":"someoneelse"}}""")]
    [InlineData("""{"status":"OK","msj":[{"user":"someoneelse"}]}""")]
    public void Read_SuccessWithoutTheAccount_IsNotFound(string body)
    {
        CwpAccountLookupReader.Read(body, "acme").Outcome.Should().Be(CwpLookupOutcome.NotFound);
    }

    /// <summary>A refusal, an error page and every other shape are unknown, never not found.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(PanelBodies.Refused)]
    [InlineData(PanelBodies.ErrorPage)]
    [InlineData("")]
    [InlineData("[1]")]
    [InlineData("""{"msj":[]}""")]
    [InlineData("""{"status":"OK"}""")]
    [InlineData("""{"status":"OK","msj":"text"}""")]
    public void Read_AnythingElse_IsUnknown(string body)
    {
        CwpAccountLookupReader.Read(body, "acme").Outcome.Should().Be(CwpLookupOutcome.Unknown);
    }

    /// <summary>The suspension flag is read from the spellings the panel uses.</summary>
    /// <param name="flag">The JSON text of the flag.</param>
    /// <param name="expected">Whether the account counts as suspended.</param>
    [Theory]
    [InlineData("1", true)]
    [InlineData("\"1\"", true)]
    [InlineData("\"yes\"", true)]
    [InlineData("\"YES\"", true)]
    [InlineData("\"true\"", true)]
    [InlineData("true", true)]
    [InlineData("0", false)]
    [InlineData("\"0\"", false)]
    [InlineData("\"no\"", false)]
    [InlineData("false", false)]
    [InlineData("null", false)]
    public void Read_SuspensionFlag_IsReadFromEverySpelling(string flag, bool expected)
    {
        var body = "{\"status\":\"OK\",\"msj\":{\"user\":\"acme\",\"suspended\":" + flag + "}}";

        CwpAccountLookupReader.Read(body, "acme").Account!.Suspended.Should().Be(expected);
    }
}
