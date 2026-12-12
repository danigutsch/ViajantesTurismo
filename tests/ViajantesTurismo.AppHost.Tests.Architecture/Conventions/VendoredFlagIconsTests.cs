using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>
/// Guards the copy of <c>flag-icons</c> 7.0.0 that Management Web serves from <c>wwwroot/lib/flag-icons</c>: the files match
/// the recorded SHA-256 manifest, the stylesheet is the upstream release, and every flag the site can draw is present.
/// </summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed partial class VendoredFlagIconsTests
{
    /// <summary>The subresource integrity hash of <c>css/flag-icons.min.css</c> in the upstream 7.0.0 release.</summary>
    private const string UpstreamStylesheetIntegrity = "sha384-aQuvIWWIbpu/mSqULLDiUveyYiPoJzPKAWjUmGJ+Elm+N/LJhzfZqsutsfw870JS";

    [Fact]
    public void The_vendored_files_match_the_recorded_manifest()
    {
        // Arrange
        var folder = ManagementWebSource.FlagIcons();
        var recorded = File.ReadAllLines(ManagementWebSource.FlagIconsManifest())
            .Where(static line => line.Length > 0 && line[0] != '#')
            .Select(static line => line.Split("  ", 2))
            .ToDictionary(static parts => parts[1], static parts => parts[0], StringComparer.Ordinal);

        // Act
        var actual = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(
                path => Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/'),
                static path => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))),
                StringComparer.Ordinal);
        var differences = recorded.Keys.Union(actual.Keys, StringComparer.Ordinal)
            .Where(file => recorded.GetValueOrDefault(file) != actual.GetValueOrDefault(file))
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Assert
        recorded.Count.ShouldBe(272);
        differences.ShouldBeEmpty();
    }

    [Fact]
    public void The_vendored_stylesheet_is_the_upstream_release()
    {
        // Arrange
        var stylesheet = File.ReadAllBytes(Path.Combine(ManagementWebSource.FlagIcons(), "css", "flag-icons.min.css"));

        // Act
        var integrity = "sha384-" + Convert.ToBase64String(SHA384.HashData(stylesheet));

        // Assert
        integrity.ShouldBe(UpstreamStylesheetIntegrity);
    }

    [Fact]
    public void Every_country_the_site_offers_has_a_vendored_flag()
    {
        // Arrange
        var flags = Directory.EnumerateFiles(Path.Combine(ManagementWebSource.FlagIcons(), "flags", "4x3"), "*.svg")
            .Select(static path => Path.GetFileNameWithoutExtension(path).ToUpperInvariant())
            .ToHashSet(StringComparer.Ordinal);
        using var countries = JsonDocument.Parse(File.ReadAllText(Path.Combine(ManagementWebSource.Folder(), "wwwroot", "data", "countries.json")));

        // Act
        var codes = countries.RootElement.EnumerateObject().Select(static country => country.Name).ToArray();
        var missing = codes.Where(code => !flags.Contains(code)).ToArray();

        // Assert
        codes.ShouldNotBeEmpty();
        missing.ShouldBeEmpty();
    }

    [Fact]
    public void The_site_draws_only_the_vendored_four_by_three_flags()
    {
        // Arrange
        var markupFiles = Directory.EnumerateFiles(ManagementWebSource.Folder(), "*.razor", SearchOption.AllDirectories)
            .Where(static path => !path.Split(Path.DirectorySeparatorChar).Any(static segment => segment is "bin" or "obj"))
            .ToList();

        // Act
        var squareFlagUsers = markupFiles
            .Where(static path => SquareFlagClass().IsMatch(File.ReadAllText(path)))
            .Select(static path => Path.GetFileName(path))
            .ToArray();

        // Assert
        markupFiles.ShouldNotBeEmpty();
        squareFlagUsers.ShouldBeEmpty();
    }

    [GeneratedRegex("""class\s*=\s*"[^"]*\bfis\b""", RegexOptions.CultureInvariant)]
    private static partial Regex SquareFlagClass();
}
