using System.Net;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How a reply of the panel becomes a verdict, and why a body that is not the panel's JSON is not one.</summary>
public sealed class CwpReplyReaderTests
{
    /// <summary>The success status, in any case, is accepted.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("""{"status":"OK","msj":"Done."}""")]
    [InlineData("""{"status":"ok","msj":"Done."}""")]
    [InlineData("""{"status":"OK","msj":[{"id":1}]}""")]
    public void ReadKind_SuccessStatus_IsAccepted(string body)
    {
        CwpReplyReader.ReadKind(body).Should().Be(CwpReplyKind.Accepted);
    }

    /// <summary>Any other status is a refusal.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("""{"status":"Error","msj":"No."}""")]
    [InlineData("""{"status":"","msj":"No."}""")]
    public void ReadKind_OtherStatus_IsRefused(string body)
    {
        CwpReplyReader.ReadKind(body).Should().Be(CwpReplyKind.Refused);
    }

    /// <summary>An empty body, an HTML page and JSON without a status say nothing about the account, so they throw.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(PanelBodies.ErrorPage)]
    [InlineData("[1,2]")]
    [InlineData("""{"msj":"No status here."}""")]
    [InlineData("""{"status":5}""")]
    public void ReadKind_NotThePanelsReply_Throws(string body)
    {
        var act = () => CwpReplyReader.ReadKind(body);

        act.Should().Throw<InvalidOperationException>().Which.Message.Should().NotContain("Internal Server Error");
    }

    /// <summary>A 401 or a 403 is the panel refusing the key, whatever the body says.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public void TryReadAccessRefusal_UnauthorizedOrForbidden_IsRefused(HttpStatusCode status)
    {
        var refused = CwpReplyReader.TryReadAccessRefusal(status, PanelBodies.ErrorPage, CwpSamples.ApiKey, out var excerpt);

        refused.Should().BeTrue();
        excerpt.Should().BeEmpty();
    }

    /// <summary>An error reply about the key is the panel refusing it, even with HTTP 200, and its sentence is kept.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(PanelBodies.KeyRequired)]
    [InlineData("""{"status":"Error","msj":"Invalid API KEY"}""")]
    [InlineData("""{"status":"Error","msj":"IP not allowed"}""")]
    [InlineData("""{"status":"Error","msj":"Missing api_key parameter"}""")]
    [InlineData(PanelBodies.UnauthorizedHost)]
    [InlineData(PanelBodies.UnknownKey)]
    [InlineData("""{"status":"Error","message":"Key off"}""")]
    public void TryReadAccessRefusal_ErrorReplyAboutTheKey_IsRefused(string body)
    {
        var refused = CwpReplyReader.TryReadAccessRefusal(HttpStatusCode.OK, body, CwpSamples.ApiKey, out var excerpt);

        refused.Should().BeTrue();
        excerpt.Should().NotBeEmpty();
    }

    /// <summary>A success, an ordinary refusal and a page that is not the panel's JSON are not a refusal of the key.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(PanelBodies.Ok)]
    [InlineData(PanelBodies.Refused)]
    [InlineData("""{"status":"Error","result":"user does not exist"}""")]
    [InlineData("""{"status":"OK","msj":"API key accepted"}""")]
    [InlineData("""{"status":"Error","msj":"Access denied: the package quota of the reseller is used up"}""")]
    [InlineData("""{"status":"Error","msj":"Access denied to this domain"}""")]
    [InlineData(PanelBodies.ErrorPage)]
    [InlineData("")]
    public void TryReadAccessRefusal_OtherAnswers_AreNotRefused(string body)
    {
        var refused = CwpReplyReader.TryReadAccessRefusal(HttpStatusCode.OK, body, CwpSamples.ApiKey, out var excerpt);

        refused.Should().BeFalse();
        excerpt.Should().BeEmpty();
    }

    /// <summary>An error reply whose sentence says the user does not exist, in any case and with any ending, is a missing account.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(PanelBodies.UserMissing)]
    [InlineData("""{"status":"Error","msj":"User does not exist."}""")]
    [InlineData("""{"status":"Error","result":"user does not exist"}""")]
    [InlineData("""{"status":"Error","message":"The user does not exist on this server"}""")]
    public void IsAccountMissing_UserDoesNotExist_IsTrue(string body)
    {
        CwpReplyReader.IsAccountMissing(body).Should().BeTrue();
    }

    /// <summary>
    /// A success, any other refusal, a refused key and a body that is not the panel's JSON are not a missing account, and a
    /// success that merely mentions the sentence is not one either.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData(PanelBodies.Ok)]
    [InlineData(PanelBodies.Refused)]
    [InlineData(PanelBodies.UnknownKey)]
    [InlineData("""{"status":"OK","msj":"user does not exist"}""")]
    [InlineData("""{"status":"Error"}""")]
    [InlineData(PanelBodies.ErrorPage)]
    [InlineData("")]
    public void IsAccountMissing_OtherAnswers_IsFalse(string body)
    {
        CwpReplyReader.IsAccountMissing(body).Should().BeFalse();
    }

    /// <summary>The sentence of a reply is read whatever its status, shortened, on one line and with the key masked.</summary>
    [Fact]
    public void ReadSentenceExcerpt_AcceptedReplyWithASentence_IsMaskedAndShortened()
    {
        var excerpt = CwpReplyReader.ReadSentenceExcerpt(PanelBodies.NoAccountsSentence, CwpSamples.ApiKey);

        excerpt.Should().Be("No accounts on this server for key [key]");
    }

    /// <summary>A body with no sentence, and a body that is not the panel's JSON, give an empty text and never a part of the page.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("""{"status":"OK","msj":[]}""")]
    [InlineData("""{"status":"OK"}""")]
    [InlineData("[1,2]")]
    [InlineData(PanelBodies.ErrorPage)]
    [InlineData("")]
    public void ReadSentenceExcerpt_NoSentence_IsEmpty(string body)
    {
        CwpReplyReader.ReadSentenceExcerpt(body, CwpSamples.ApiKey).Should().BeEmpty();
    }

    /// <summary>The kept sentence is one line of at most 120 characters and never holds the key.</summary>
    [Fact]
    public void TryReadAccessRefusal_LongSentenceWithTheKey_IsShortenedAndMasked()
    {
        var sentence = $"API key {CwpSamples.ApiKey} refused.\\nTry again. " + new string('x', 300);
        var body = $$"""{"status":"Error","msj":"{{sentence}}"}""";

        CwpReplyReader.TryReadAccessRefusal(HttpStatusCode.Forbidden, body, CwpSamples.ApiKey, out var excerpt);

        excerpt.Length.Should().BeLessThanOrEqualTo(120);
        excerpt.Should().NotContain(CwpSamples.ApiKey).And.NotContain("\n");
        excerpt.Should().StartWith("API key [key] refused.");
    }
}
