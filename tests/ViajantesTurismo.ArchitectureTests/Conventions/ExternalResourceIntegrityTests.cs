using System.Text.RegularExpressions;

namespace ViajantesTurismo.ArchitectureTests.Conventions;

/// <summary>
/// Guards the Razor UIs that load a stylesheet or script from another origin: each such element must pin the resource with a
/// subresource integrity hash and request it without credentials.
/// </summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed partial class ExternalResourceIntegrityTests
{
    private static readonly string[] Hosts =
    [
        "ViajantesTurismo.Management.Web",
        "ViajantesTurismo.Public.Web",
    ];

    [Fact]
    public void Stylesheets_and_scripts_from_other_origins_declare_an_integrity_hash_and_anonymous_cross_origin_mode()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var markupFiles = Hosts
            .SelectMany(host => Directory.EnumerateFiles(Path.Combine(root, "src", host), "*.*", SearchOption.AllDirectories))
            .Where(path => path.EndsWith(".razor", StringComparison.Ordinal) || path.EndsWith(".cshtml", StringComparison.Ordinal))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(segment => segment is "bin" or "obj"))
            .ToList();

        // Act
        var offenders = markupFiles
            .SelectMany(path => ExternalResourceElement().Matches(File.ReadAllText(path)).Select(match => (path, element: match.Value)))
            .Where(entry => !IntegrityAttribute().IsMatch(entry.element) || !AnonymousCrossOriginAttribute().IsMatch(entry.element))
            .Select(entry => $"{Path.GetRelativePath(root, entry.path)}: {entry.element}");
        var report = string.Join(Environment.NewLine, offenders);

        // Assert
        markupFiles.ShouldNotBeEmpty();
        report.ShouldBe(string.Empty);
    }

    [GeneratedRegex("""<(?:link|script)\b[^>]*\b(?:href|src)\s*=\s*["'](?:https?:)?//[^>]*>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExternalResourceElement();

    [GeneratedRegex("""\bintegrity\s*=\s*["']sha(?:384|512)-[A-Za-z0-9+/=]+["']""", RegexOptions.CultureInvariant)]
    private static partial Regex IntegrityAttribute();

    [GeneratedRegex("""\bcrossorigin\s*=\s*["']anonymous["']""", RegexOptions.CultureInvariant)]
    private static partial Regex AnonymousCrossOriginAttribute();
}
