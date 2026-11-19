using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Domain;

/// <summary>Which saved credential of a server the plugin uses as the panel API key.</summary>
public sealed class CwpApiKeyTests
{
    /// <summary>The access key is the API key of a server saved under the CWP7 module.</summary>
    [Fact]
    public void Of_AccessKeySaved_IsTheAccessKey()
    {
        CwpApiKey.Of(CwpSamples.Server()).Should().Be(CwpSamples.ApiKey);
    }

    /// <summary>The access key wins when a server also holds a token.</summary>
    [Fact]
    public void Of_BothSaved_IsTheAccessKey()
    {
        CwpApiKey.Of(CwpSamples.Server(apiToken: "legacy-token-0001")).Should().Be(CwpSamples.ApiKey);
    }

    /// <summary>A legacy server with no access key falls back to its API token.</summary>
    /// <param name="accessHash">The saved access key, empty or missing.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Of_NoAccessKey_IsTheApiToken(string? accessHash)
    {
        CwpApiKey.Of(CwpSamples.Server(accessHash: accessHash, apiToken: "legacy-token-0001")).Should().Be("legacy-token-0001");
    }

    /// <summary>A server with neither credential has no key.</summary>
    /// <param name="apiToken">The saved API token, empty or missing.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Of_NothingSaved_IsNull(string? apiToken)
    {
        CwpApiKey.Of(CwpSamples.Server(accessHash: null, apiToken: apiToken)).Should().BeNull();
    }
}
