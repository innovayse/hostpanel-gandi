using System.Security.Cryptography;
using System.Xml.Linq;
using Innovayse.Plugins.Gandi.Tests.Support;

namespace Innovayse.Plugins.Gandi.Tests;

/// <summary>
/// The Gandi logo and icon are the official files, unaltered, wherever the repository shows them.
/// </summary>
public sealed class BrandAssetsTests
{
    /// <summary>
    /// The SHA-256 of <c>logo-gandi-black.png</c> from the Gandi press kit, the logo the design sources embed.
    /// </summary>
    private const string OfficialLogoDigest = "8bd0a5cb1ca9a44be0f812061974149da8492250fedb20e81c750a7df22edd1e";

    /// <summary>
    /// The SHA-256 of the 192 pixel Gandi app icon the plugin icon was taken from.
    /// </summary>
    private const string OfficialIconDigest = "9ee850b476b9618c9ab59d07c94a0720fdc0814cc8e9c94708705759c2d4232a";

    /// <summary>
    /// The prefix of an embedded PNG data URI.
    /// </summary>
    private const string PngDataPrefix = "data:image/png;base64,";

    /// <summary>
    /// The design sources that show the logo.
    /// </summary>
    private static readonly string[] DesignSources =
    [
        "gandi-cover.svg",
        "gandi-1-hero.svg",
        "gandi-3-domain.svg",
    ];

    /// <summary>
    /// Hashes bytes into a lower case hexadecimal digest.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The digest.</returns>
    private static string Digest(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    /// <summary>
    /// The icon is the official Gandi app icon, byte for byte.
    /// </summary>
    [Fact]
    public void Icon_TheFile_IsTheOfficialIconUnaltered()
    {
        var bytes = File.ReadAllBytes(RepositoryFiles.ProjectPath("assets", "icon.png"));

        Assert.Equal(OfficialIconDigest, Digest(bytes));
    }

    /// <summary>
    /// The manifest names the icon file that ships.
    /// </summary>
    [Fact]
    public void Manifest_TheIcon_NamesTheIconFile()
    {
        using var manifest = RepositoryFiles.ManifestDocument();

        Assert.Equal("assets/icon.png", manifest.RootElement.GetProperty("icon").GetString());
    }

    /// <summary>
    /// Every design source embeds the official logo image unchanged.
    /// </summary>
    [Fact]
    public void DesignSources_TheLogo_IsTheOfficialImageUnchanged()
    {
        foreach (var name in DesignSources)
        {
            // XDocument.Load refuses a DTD by default, so the file cannot pull in anything external.
            var reference = XDocument.Load(RepositoryFiles.Path("design", name)).Descendants()
                .Where(element => element.Name.LocalName == "image")
                .Select(element => element.Attributes().First(attribute => attribute.Name.LocalName == "href").Value)
                .Single();

            Assert.StartsWith(PngDataPrefix, reference, StringComparison.Ordinal);
            Assert.Equal(OfficialLogoDigest, Digest(Convert.FromBase64String(reference[PngDataPrefix.Length..])));
        }
    }

    /// <summary>
    /// The readme names where the logo and the icon came from.
    /// </summary>
    [Fact]
    public void Readme_TheBrandSection_NamesTheSourceOfTheLogo()
    {
        var readme = File.ReadAllText(RepositoryFiles.Path("README.md"));

        Assert.Contains("https://news.gandi.net/fr/presskit/", readme, StringComparison.Ordinal);
        Assert.Contains("https://news.gandi.net/wp-content/uploads/2020/02/logo-gandi-png.zip", readme, StringComparison.Ordinal);
    }
}
