using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How the reply to a session call is read: only the session of exactly the asked account is ever handed over.</summary>
public sealed class CwpSessionReaderTests
{
    /// <summary>The session of the asked account is its address.</summary>
    [Fact]
    public void ReadUrl_SessionForTheAskedAccount_IsTheAddress()
    {
        CwpSessionReader.ReadUrl(PanelBodies.Session, "acme").Should().Be(PanelBodies.SessionUrl);
    }

    /// <summary>A session entry for another account is not handed over.</summary>
    [Fact]
    public void ReadUrl_SessionForAnotherAccount_IsNull()
    {
        CwpSessionReader.ReadUrl(PanelBodies.Session, "someoneelse").Should().BeNull();
    }

    /// <summary>A refusal, which carries a sentence where a session carries an object, is null and does not throw.</summary>
    [Fact]
    public void ReadUrl_Refusal_IsNull()
    {
        CwpSessionReader.ReadUrl(PanelBodies.Refused, "acme").Should().BeNull();
    }

    /// <summary>An error page, an empty body and a session without an address are null.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(PanelBodies.ErrorPage)]
    [InlineData("")]
    [InlineData("""{"status":"OK","msj":{"accounts":1,"details":[{"user":"acme","url":""}]}}""")]
    [InlineData("""{"status":"OK","msj":{"accounts":0}}""")]
    public void ReadUrl_NoUsableSession_IsNull(string body)
    {
        CwpSessionReader.ReadUrl(body, "acme").Should().BeNull();
    }

    /// <summary>A session under an error status is not trusted.</summary>
    [Fact]
    public void ReadUrl_ErrorStatusWithASession_IsNull()
    {
        var body = PanelBodies.Session.Replace("\"status\":\"OK\"", "\"status\":\"Error\"", StringComparison.Ordinal);

        CwpSessionReader.ReadUrl(body, "acme").Should().BeNull();
    }
}
