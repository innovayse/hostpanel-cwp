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
}
