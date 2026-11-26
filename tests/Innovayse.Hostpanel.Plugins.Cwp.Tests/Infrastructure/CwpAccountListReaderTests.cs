using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How the reply to the account list call is read: a refusal is not an empty list, and an unreadable body is not a refusal.</summary>
public sealed class CwpAccountListReaderTests
{
    /// <summary>Each named entry is read with its domain, package and state; an entry with no user name is skipped.</summary>
    [Fact]
    public void Read_List_ReturnsTheNamedEntries()
    {
        var accounts = CwpAccountListReader.Read(PanelBodies.AccountList)!;

        accounts.Should().NotBeNull();
        accounts.Select(account => account.User).Should().Equal("acme", "globex");
        accounts[0].Suspended.Should().BeFalse();
        accounts[0].Package.Should().Be("default");
        accounts[1].Suspended.Should().BeTrue("the state text is compared ignoring case");
        accounts[1].Domain.Should().Be("globex.example.com");
    }

    /// <summary>The server address is read when it is an IP address, trimmed, and left unknown otherwise.</summary>
    [Fact]
    public void Read_ServerAddresses_AreKeptOnlyWhenTheyAreIpAddresses()
    {
        var accounts = CwpAccountListReader.Read(PanelBodies.AccountListWithAddresses)!;

        accounts.Select(account => account.IpAddress).Should().Equal("203.0.113.10", "2001:db8::5", null, null, null);
    }

    /// <summary>A bare number, a short form, a word and a value that is not text are not server addresses.</summary>
    /// <param name="value">The JSON of the <c>ip_address</c> member.</param>
    [Theory]
    [InlineData("\"10\"")]
    [InlineData("\"1.2\"")]
    [InlineData("\"1.2.3\"")]
    [InlineData("\"999.1.1.1\"")]
    [InlineData("\"localhost\"")]
    [InlineData("12")]
    [InlineData("null")]
    public void Read_ServerAddressIsNotAnIpAddress_IsUnknown(string value)
    {
        var body = "{\"status\":\"OK\",\"msj\":[{\"username\":\"acme\",\"ip_address\":" + value + "}]}";

        CwpAccountListReader.Read(body)!.Single().IpAddress.Should().BeNull();
    }

    /// <summary>A panel with no accounts answers an empty list, which is not a refusal.</summary>
    [Fact]
    public void Read_EmptyList_IsEmptyNotNull()
    {
        CwpAccountListReader.Read(PanelBodies.NoAccount).Should().BeEmpty();
    }

    /// <summary>A refusal is null, so a caller cannot read it as "no accounts".</summary>
    [Fact]
    public void Read_Refusal_IsNull()
    {
        CwpAccountListReader.Read(PanelBodies.Refused).Should().BeNull();
    }

    /// <summary>A panel with no accounts answers an accepted reply with a sentence, a null or nothing where the list belongs: that is an empty list.</summary>
    /// <param name="body">The response body.</param>
    [Theory]
    [InlineData(PanelBodies.NoRecords)]
    [InlineData(PanelBodies.NoAccountsSentence)]
    [InlineData("""{"status":"OK","msj":""}""")]
    [InlineData("""{"status":"OK","msj":null}""")]
    [InlineData("""{"status":"OK"}""")]
    public void Read_AcceptedWithoutAList_IsEmpty(string body)
    {
        CwpAccountListReader.Read(body).Should().NotBeNull().And.BeEmpty();
    }

    /// <summary>An accepted reply with something else where the list belongs, and a body that is not the panel's JSON, are errors, not answers.</summary>
    /// <param name="body">The response body.</param>
    [Theory]
    [InlineData("""{"status":"OK","msj":{"accounts":0}}""")]
    [InlineData("""{"status":"OK","msj":3}""")]
    [InlineData("""{"status":"OK","msj":true}""")]
    [InlineData("<html>not json</html>")]
    [InlineData("")]
    public void Read_NotAListNorASentence_Throws(string body)
    {
        var act = () => CwpAccountListReader.Read(body);

        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>Only an object with a list, or the documented empty sentence, under <c>msj</c> is a reply the panel documents.</summary>
    /// <param name="body">The response body.</param>
    /// <param name="expected">Whether the body is a documented reply.</param>
    [Theory]
    [InlineData(PanelBodies.AccountList, true)]
    [InlineData(PanelBodies.NoAccount, true)]
    [InlineData(PanelBodies.NoRecords, true)]
    [InlineData("""{"status":"OK","msj":" No Records Exist "}""", true)]
    [InlineData(PanelBodies.NoAccountsSentence, false)]
    [InlineData("""{"status":"OK","msj":""}""", false)]
    [InlineData("""{"status":"OK","msj":null}""", false)]
    [InlineData(PanelBodies.Refused, false)]
    [InlineData("""{"status":"OK"}""", false)]
    [InlineData("[1,2]", false)]
    [InlineData("<html>not json</html>", false)]
    [InlineData("", false)]
    public void IsRecognised_Body_IsTrueOnlyForTheDocumentedReplies(string body, bool expected)
    {
        CwpAccountListReader.IsRecognised(body).Should().Be(expected);
    }
}
