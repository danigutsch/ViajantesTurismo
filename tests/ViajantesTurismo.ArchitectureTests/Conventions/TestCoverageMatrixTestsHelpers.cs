using System.Xml.Linq;

namespace ViajantesTurismo.ArchitectureTests.Conventions;

/// <summary>Helpers for the project-to-test-category matrix tests described in docs/COVERAGE_OWNERSHIP.md.</summary>
internal static class TestCoverageMatrixTestsHelpers
{
    private const string ArchitectureTestProject = "ViajantesTurismo.ArchitectureTests";

    /// <summary>Suffixes of suites named <c>&lt;SUT&gt;.Tests.&lt;Type&gt;</c> that can directly own a source project.</summary>
    private static readonly string[] TypedSuiteSuffixes =
        [".Tests.Unit", ".Tests.Component", ".Tests.Api", ".Tests.Contract", ".Tests.Integration", ".Tests.System"];

    /// <summary>One matrix row: source projects that match, and the test projects that may directly own them.</summary>
    private sealed record CategoryRule(string Category, Func<string, bool> Matches, string[] OwnerSuffixes);

    // Order matters: the first matching rule wins.
    private static readonly CategoryRule[] Rules =
    [
        new("Contracts", name => name.Contains(".Contracts.", StringComparison.Ordinal), ["ContractTests"]),
        new("Api", name => name.EndsWith(".Api", StringComparison.Ordinal), [".Tests.Api"]),
        new("Web", name => name.EndsWith(".Web", StringComparison.Ordinal), ["WebTests"]),
        new("DomainOrApplication",
            name => name.EndsWith(".Domain", StringComparison.Ordinal)
                    || name.EndsWith(".Application", StringComparison.Ordinal),
            ["UnitTests", "BehaviorTests"]),
        new("Infrastructure",
            name => name.EndsWith(".Infrastructure", StringComparison.Ordinal),
            ["UnitTests", ".Tests.Integration", "HostedTests"]),
        new("Library",
            _ => true,
            ["UnitTests", "Tests", "HostedTests", "WebTests", "ContractTests", .. TypedSuiteSuffixes])
    ];

    /// <summary>
    /// Projects that do not yet meet the matrix, each with the reason and the lane that gives the closest signal.
    /// The baseline only shrinks: a project that meets the matrix must be removed from it.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Baseline = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ViajantesTurismo.Admin.Domain"] =
            "Tested through Admin.UnitTests and Admin.BehaviorTests, which reach it through Admin.Application "
            + "and not by a direct project reference.",
        ["ViajantesTurismo.Branding.AspNetCore"] =
            "Tested through Catalog.Api.Tests.Api (BrandingApiEndpointTests) against the Catalog host; "
            + "it has no test project of its own."
    };

    /// <summary>Returns source project names from the solution in ordinal order.</summary>
    public static string[] ReadSourceProjectNames()
    {
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        return SelectSourceProjectNames(ReadSolutionProjects(root));
    }

    /// <summary>Returns the source project names in the coverage inventory in ordinal order.</summary>
    public static string[] ReadDocumentedProjectNames()
    {
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var inventory = Path.Combine(root, "docs", "testing", "PROJECT_TEST_COVERAGE.md");
        return [.. File.ReadLines(inventory)
            .Where(line => line.StartsWith("| `ViajantesTurismo.", StringComparison.Ordinal))
            .Select(line => line.Split('`')[1])
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Returns the sorted source projects (from the solution) that lack a direct test project of the required category.</summary>
    public static string[] FindUncoveredProjects()
    {
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var solutionProjects = ReadSolutionProjects(root);
        var sources = SelectSourceProjectNames(solutionProjects);
        var testReferences = solutionProjects.Where(path => path.StartsWith("tests/", StringComparison.Ordinal))
            .Select(path => (Name: Path.GetFileNameWithoutExtension(path), References: ReadReferences(root, path)))
            .Where(test => test.Name != ArchitectureTestProject && IsTestSuite(test.Name))
            .ToArray();

        return [.. sources.Where(source => !IsCovered(source, testReferences))];
    }

    private static bool IsTestSuite(string name) =>
        name.EndsWith("Tests", StringComparison.Ordinal)
        || TypedSuiteSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal));

    private static bool IsCovered(string source, (string Name, string[] References)[] tests)
    {
        var rule = Rules.First(candidate => candidate.Matches(source));

        return tests.Any(test => test.References.Contains(source, StringComparer.Ordinal)
                                 && rule.OwnerSuffixes.Any(suffix => test.Name.EndsWith(suffix, StringComparison.Ordinal)));
    }

    private static string[] ReadSolutionProjects(string root) =>
        [.. XDocument.Load(Path.Combine(root, "ViajantesTurismo.slnx"))
            .Descendants("Project")
            .Select(project => (project.Attribute("Path")?.Value ?? string.Empty).Replace('\\', '/'))];

    private static string[] SelectSourceProjectNames(string[] solutionProjects) =>
        [.. solutionProjects.Where(path => path.StartsWith("src/", StringComparison.Ordinal))
            .Select(Path.GetFileNameWithoutExtension).OfType<string>().Order(StringComparer.Ordinal)];

    private static string[] ReadReferences(string root, string projectPath) =>
        [.. XDocument.Load(Path.Combine(root, projectPath))
            .Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(
                (reference.Attribute("Include")?.Value ?? string.Empty).Replace('\\', '/')))];
}
