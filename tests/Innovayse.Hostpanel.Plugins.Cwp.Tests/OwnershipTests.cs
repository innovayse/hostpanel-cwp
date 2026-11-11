namespace Innovayse.Hostpanel.Plugins.Cwp.Tests;

/// <summary>
/// Who owns and publishes the plugin, pinned in the files that state it: Innovayse is the owner, the code is AGPL
/// licensed and the notice names the Hostpanel contributors whose code it came from.
/// </summary>
public sealed class OwnershipTests
{
    /// <summary>Reads a text file of the repository.</summary>
    /// <param name="name">The file name at the repository root.</param>
    /// <returns>The text of the file.</returns>
    private static string ReadRepositoryFile(string name)
    {
        return File.ReadAllText(Path.Combine(ReleaseMetadataTests.RepositoryRoot(), name));
    }

    /// <summary>The notice names Innovayse as the owner and the Hostpanel contributors for the portions they wrote.</summary>
    [Fact]
    public void Notice_NamesInnovayseAndTheHostpanelContributors()
    {
        var notice = ReadRepositoryFile("NOTICE");

        notice.Should().Contain("Copyright (c) 2026 Innovayse");
        notice.Should().Contain("Hostpanel contributors");
    }

    /// <summary>The build properties name Innovayse as company, author and copyright holder.</summary>
    [Fact]
    public void BuildProperties_NameInnovayseAsTheOwner()
    {
        var props = ReadRepositoryFile("Directory.Build.props");

        props.Should().Contain("<Company>Innovayse</Company>");
        props.Should().Contain("<Authors>Innovayse</Authors>");
        props.Should().Contain("<Copyright>Copyright (c) 2026 Innovayse</Copyright>");
    }

    /// <summary>The README names Innovayse as the owner and publisher.</summary>
    [Fact]
    public void Readme_NamesInnovayseAsTheOwnerAndPublisher()
    {
        ReadRepositoryFile("README.md").Should().Contain("Owned and published by Innovayse");
    }

    /// <summary>The README names the same licence identifier as the manifest, so the two cannot disagree.</summary>
    [Fact]
    public void Readme_NamesTheLicenceOfTheManifest()
    {
        using var manifest = System.Text.Json.JsonDocument.Parse(ReadRepositoryFile("plugin.json"));
        var licence = manifest.RootElement.GetProperty("license").GetString();

        ReadRepositoryFile("README.md").Should().Contain($"`{licence}`");
    }

    /// <summary>The licence file is the AGPL, the same as the host the code came from.</summary>
    [Fact]
    public void Licence_IsTheAgpl()
    {
        ReadRepositoryFile("LICENSE").Should().Contain("GNU AFFERO GENERAL PUBLIC LICENSE");
    }
}
