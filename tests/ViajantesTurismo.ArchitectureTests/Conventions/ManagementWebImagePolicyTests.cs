using System.Text.RegularExpressions;

namespace ViajantesTurismo.ArchitectureTests.Conventions;

/// <summary>
/// Guards the Management Web image policy against drift from the pinned flag stylesheet: the stylesheet draws each flag from
/// the <c>flags/</c> folder next to its own <c>css/</c> folder, and the policy must admit exactly that folder.
/// </summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed partial class ManagementWebImagePolicyTests
{
    [Fact]
    public void The_image_policy_admits_the_flag_folder_of_the_pinned_stylesheet_and_no_other_remote_source()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var host = Path.Combine(root, "src", "ViajantesTurismo.Management.Web");
        var markup = File.ReadAllText(Path.Combine(host, "Components", "App.razor"));
        var headers = File.ReadAllText(Path.Combine(host, "ManagementWebSecurityHeaders.cs"));

        // Act
        var stylesheet = FlagStylesheet().Match(markup);
        var imageSources = ImageSources().Match(headers).Groups["sources"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var remoteSources = imageSources.Where(source => source.Contains("//", StringComparison.Ordinal)).ToArray();

        // Assert
        stylesheet.Success.ShouldBeTrue();
        remoteSources.ShouldBe([stylesheet.Groups["package"].Value + "flags/"]);
        imageSources.ShouldNotContain("https:");
        imageSources.ShouldNotContain("*");
    }

    [GeneratedRegex("""href\s*=\s*"(?<package>https://[^"]+/)css/flag-icons\.min\.css" """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex FlagStylesheet();

    [GeneratedRegex("""img-src\s+(?<sources>[^;"]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex ImageSources();
}
