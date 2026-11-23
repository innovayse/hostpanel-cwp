using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How a secret is hidden in a text before the text is logged: in every form it can take.</summary>
public sealed class CwpSecretMaskTests
{
    /// <summary>An invented key with characters that a URL encoding changes.</summary>
    private const string Key = "ab/cd+ef=gh1234";

    /// <summary>The secret as it is written is masked.</summary>
    [Fact]
    public void Apply_ExactSecret_IsMasked()
    {
        CwpSecretMask.Apply($"Bad key {Key} given", Key).Should().Be("Bad key [key] given");
    }

    /// <summary>The secret in any case is masked, because an encoding may change the case of its hex digits.</summary>
    [Fact]
    public void Apply_SecretInAnotherCase_IsMasked()
    {
        CwpSecretMask.Apply("Bad key AB/CD+EF=GH1234 given", Key).Should().Be("Bad key [key] given");
    }

    /// <summary>The secret as the panel may echo it with its blanks trimmed is masked.</summary>
    [Fact]
    public void Apply_TrimmedSecret_IsMasked()
    {
        CwpSecretMask.Apply("Bad key abcdefghijkl1 given", "  abcdefghijkl1\n").Should().Be("Bad key [key] given");
    }

    /// <summary>The URL encoded forms of the secret, from either encoder, are masked.</summary>
    /// <param name="encoded">The secret as an encoder writes it.</param>
    [Theory]
    [InlineData("ab%2Fcd%2Bef%3Dgh1234")]
    [InlineData("ab%2fcd%2bef%3dgh1234")]
    public void Apply_UrlEncodedSecret_IsMasked(string encoded)
    {
        CwpSecretMask.Apply($"Bad key {encoded} given", Key).Should().Be("Bad key [key] given");
    }

    /// <summary>A run of eight or more characters of the secret is masked, wherever it sits in the secret.</summary>
    /// <param name="fragment">A part of <see cref="Key"/>.</param>
    [Theory]
    [InlineData("ab/cd+ef")]
    [InlineData("cd+ef=gh1")]
    [InlineData("ef=gh1234")]
    public void Apply_FragmentOfEightOrMoreCharacters_IsMasked(string fragment)
    {
        CwpSecretMask.Apply($"Near {fragment} here", Key).Should().Be("Near [key] here");
    }

    /// <summary>A run of eight or more characters of the secret is masked in any case, like the whole forms.</summary>
    [Fact]
    public void Apply_FragmentInAnotherCase_IsMasked()
    {
        CwpSecretMask.Apply("Near CD+EF=GH1 here", Key).Should().Be("Near [key] here");
    }

    /// <summary>A run of fewer than eight characters of the secret is ordinary text and stays.</summary>
    [Fact]
    public void Apply_ShortFragment_IsKept()
    {
        CwpSecretMask.Apply("Near ab/cd+e here", Key).Should().Be("Near ab/cd+e here");
    }

    /// <summary>A text without the secret, and an empty secret, leave the text as it is.</summary>
    [Fact]
    public void Apply_NoSecretInTheText_ReturnsTheText()
    {
        CwpSecretMask.Apply("API key required", Key).Should().Be("API key required");
        CwpSecretMask.Apply("API key required", string.Empty).Should().Be("API key required");
    }
}
