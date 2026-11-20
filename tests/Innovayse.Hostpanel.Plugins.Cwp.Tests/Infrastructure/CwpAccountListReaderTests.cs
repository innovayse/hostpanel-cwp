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

    /// <summary>An accepted reply without a list, and a body that is not the panel's JSON, are errors, not answers.</summary>
    /// <param name="body">The response body.</param>
    [Theory]
    [InlineData("""{"status":"OK","msj":"Done."}""")]
    [InlineData("""{"status":"OK"}""")]
    [InlineData("<html>not json</html>")]
    public void Read_NotAList_Throws(string body)
    {
        var act = () => CwpAccountListReader.Read(body);

        act.Should().Throw<InvalidOperationException>();
    }
}
