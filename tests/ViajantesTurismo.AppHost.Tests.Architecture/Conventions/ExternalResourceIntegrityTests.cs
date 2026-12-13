using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>
/// Guards the Razor UIs that load a stylesheet or script from another origin: each such element must pin the resource with a
/// subresource integrity hash and request it without credentials. Management Web goes further and references no stylesheet,
/// script or image from another origin at all.
/// </summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed partial class ExternalResourceIntegrityTests
{
    private const string ManagementWeb = "ViajantesTurismo.Management.Web";

    private static readonly string[] SourceExtensions = [".razor", ".cshtml", ".html", ".css", ".js", ".svg"];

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

    [Fact]
    public void Management_web_references_no_stylesheet_script_or_image_from_another_origin()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var sources = Directory.EnumerateFiles(Path.Combine(root, "src", ManagementWeb), "*.*", SearchOption.AllDirectories)
            .Where(static path => SourceExtensions.Contains(Path.GetExtension(path), StringComparer.Ordinal))
            .Where(static path => !path.Split(Path.DirectorySeparatorChar).Any(static segment => segment is "bin" or "obj"))
            .ToList();

        // Act
        var offenders = sources
            .Select(static path => (path, text: File.ReadAllText(path)))
            .SelectMany(
                static source => CrossOriginElement().Matches(source.text).Concat(CrossOriginStylesheetAddress().Matches(source.text)).Concat(CrossOriginScriptImport().Matches(source.text)),
                (source, match) => $"{Path.GetRelativePath(root, source.path)}: {(match.Value.Length > 160 ? match.Value[..160] : match.Value)}");
        var report = string.Join(Environment.NewLine, offenders);

        // Assert
        sources.Count(static path => path.EndsWith(".razor", StringComparison.Ordinal)).ShouldBeGreaterThan(0);
        sources.Count(static path => path.EndsWith(".css", StringComparison.Ordinal)).ShouldBeGreaterThan(0);
        report.ShouldBe(string.Empty);
    }

    [GeneratedRegex("""<(?:link|script|img|source|video|audio|iframe|embed|object|use|image)\b[^>]*\b(?:href|src|srcset|poster|data)\s*=\s*["']\s*(?:https?:)?//[^>]*>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CrossOriginElement();

    [GeneratedRegex("""(?:url\(\s*["']?|@import\s+["'])\s*(?:https?:)?//[^)"'\s]*""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CrossOriginStylesheetAddress();

    [GeneratedRegex("""\b(?:import|from)\s*\(?\s*["'](?:https?:)?//[^"']*""", RegexOptions.CultureInvariant)]
    private static partial Regex CrossOriginScriptImport();

    [GeneratedRegex("""<(?:link|script)\b[^>]*\b(?:href|src)\s*=\s*["'](?:https?:)?//[^>]*>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExternalResourceElement();

    [GeneratedRegex("""\bintegrity\s*=\s*["']sha(?:384|512)-[A-Za-z0-9+/=]+["']""", RegexOptions.CultureInvariant)]
    private static partial Regex IntegrityAttribute();

    [GeneratedRegex("""\bcrossorigin\s*=\s*["']anonymous["']""", RegexOptions.CultureInvariant)]
    private static partial Regex AnonymousCrossOriginAttribute();
}
