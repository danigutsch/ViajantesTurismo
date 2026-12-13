using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Verifies that registered integration and system seams identify their tested entrypoints and seam diagrams.</summary>
internal static class IntegrationSeamRegisterPolicy
{
    private const string SectionHeading = "## Integration and system test seams";
    private const string CodeFence = "```";
    private const string MermaidFence = CodeFence + "mermaid";

    /// <summary>Returns missing, undeclared, and mismatched test seam documentation and diagrams.</summary>
    internal static string[] FindViolations(string repositoryRoot)
    {
        using var inventory = JsonDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, ".config", "test-taxonomy.json")));
        var registered = from suite in inventory.RootElement.GetProperty("suites").EnumerateArray()
                         from seam in suite.GetProperty("seams").EnumerateArray()
                         let type = Read(seam, "type")
                         where type is "Integration" or "System"
                         select new
                         {
                             Register = Read(suite, "register"),
                             Suite = Read(suite, "path"),
                             Sut = Read(seam, "sut"),
                             Type = type,
                             Dependency = Read(seam, "dependency"),
                         };

        var violations = new List<string>();
        foreach (var group in registered.GroupBy(seam => seam.Register, StringComparer.Ordinal))
        {
            var expected = group.ToDictionary(seam => (
                Suite: Path.GetFileNameWithoutExtension(seam.Suite),
                Sut: Path.GetFileNameWithoutExtension(seam.Sut),
                seam.Type));
            var register = Path.Combine(repositoryRoot, group.Key);
            if (!File.Exists(register))
            {
                violations.Add($"Create the test seam register at {group.Key}.");
                continue;
            }

            foreach (var row in ReadRows(register))
            {
                if (row.Length != 5)
                {
                    violations.Add($"{group.Key} has a test seam row without five columns.");
                    continue;
                }

                var (suite, sut, type) = (row[0], row[1], row[2]);
                if (!expected.Remove((suite, sut, type), out var seam))
                {
                    violations.Add($"{group.Key} has an undeclared or repeated {type} seam for {suite} and {sut}.");
                    continue;
                }

                if (row[3] != seam.Dependency)
                {
                    violations.Add($"{group.Key} should record dependency mode '{seam.Dependency}' for {suite} and {sut}.");
                }

                if (!LinksToTestInSuite(repositoryRoot, register, seam.Suite, row[4]))
                {
                    violations.Add($"{group.Key} should link the entrypoint for {suite} and {sut} to an implemented xUnit test in that suite.");
                }
            }

            foreach (var seam in expected.Keys)
            {
                violations.Add($"{group.Key} should document the {seam.Type} seam for {seam.Suite} and {seam.Sut}.");
            }

            var flowcharts = ReadFlowcharts(register);
            foreach (var suite in group.GroupBy(seam => Path.GetFileNameWithoutExtension(seam.Suite), StringComparer.Ordinal))
            {
                var flowchart = flowcharts.FirstOrDefault(terms => terms.Contains(suite.Key));
                if (flowchart is null)
                {
                    violations.Add($"{group.Key} should include a Mermaid flowchart seam diagram for {suite.Key}.");
                    continue;
                }

                foreach (var seam in suite)
                {
                    var sut = Path.GetFileNameWithoutExtension(seam.Sut);
                    if (!flowchart.Contains(sut))
                    {
                        violations.Add($"The seam diagram for {suite.Key} in {group.Key} should show {sut}.");
                    }

                    if (!flowchart.Contains(seam.Dependency))
                    {
                        violations.Add($"The seam diagram for {suite.Key} in {group.Key} should label dependency mode '{seam.Dependency}' for {sut}.");
                    }
                }
            }
        }

        return [.. violations];
    }

    private static IEnumerable<string> ReadSection(string register) => File.ReadLines(register)
        .SkipWhile(line => line != SectionHeading)
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));

    private static IEnumerable<string[]> ReadRows(string register) => ReadSection(register)
        .Where(line => line.StartsWith("| `", StringComparison.Ordinal))
        .Select(line => line.Trim('|').Split('|', StringSplitOptions.TrimEntries).Select(cell => cell.Trim('`')).ToArray());

    private static List<HashSet<string>> ReadFlowcharts(string register)
    {
        var flowcharts = new List<HashSet<string>>();
        List<string>? block = null;
        foreach (var line in ReadSection(register).Select(line => line.Trim()))
        {
            if (block is null)
            {
                block = line == MermaidFence ? [] : null;
            }
            else if (line != CodeFence)
            {
                block.Add(line);
            }
            else
            {
                if (block.FirstOrDefault()?.StartsWith("flowchart ", StringComparison.Ordinal) == true)
                {
                    flowcharts.Add(block.SelectMany(ReadTerms).ToHashSet(StringComparer.Ordinal));
                }

                block = null;
            }
        }

        return flowcharts;
    }

    private static IEnumerable<string> ReadTerms(string line) => string
        .Concat(line.Select(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' ? character : ' '))
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(term => term.Trim('.', '-'));

    private static bool LinksToTestInSuite(string repositoryRoot, string register, string suite, string entrypoint)
    {
        var linkStart = entrypoint.IndexOf("](", StringComparison.Ordinal);
        if (!entrypoint.StartsWith('[', StringComparison.Ordinal) || linkStart <= 1 || !entrypoint.EndsWith(')', StringComparison.Ordinal))
        {
            return false;
        }

        var link = entrypoint[(linkStart + 2)..^1];
        if (Path.IsPathRooted(link) || !link.EndsWith("Tests.cs", StringComparison.Ordinal))
        {
            return false;
        }

        var file = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(register) ?? repositoryRoot, link));
        var suiteDirectory = Path.GetDirectoryName(Path.Combine(repositoryRoot, suite)) ?? repositoryRoot;
        var relativeTest = Path.GetRelativePath(suiteDirectory, file);
        if (Path.IsPathRooted(relativeTest)
            || relativeTest.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || !File.Exists(file))
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file).GetRoot();
        return FindXunitMethods(root)
            .Any(method => method.Body is { Statements.Count: > 0 } || method.ExpressionBody is not null);
    }

    /// <summary>Finds xUnit fact and theory declarations, including qualified and aliased attributes.</summary>
    private static IEnumerable<MethodDeclarationSyntax> FindXunitMethods(SyntaxNode root)
    {
        var xunitAliases = root.DescendantNodes()
            .OfType<UsingDirectiveSyntax>()
            .Where(static directive => directive.Alias is not null && directive.Name is not null)
            .Where(static directive => IsQualifiedXunitAttribute(directive.Name?.ToString()))
            .Select(static directive => directive.Alias?.Name.Identifier.ValueText)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(method => method.AttributeLists
                .SelectMany(static list => list.Attributes)
                .Any(attribute => IsXunitAttribute(attribute.Name, xunitAliases)));
    }

    private static bool IsXunitAttribute(NameSyntax name, HashSet<string> aliases)
    {
        var attributeName = name.ToString();
        return aliases.Contains(attributeName)
            || attributeName is "Fact" or "FactAttribute" or "Theory" or "TheoryAttribute"
            || IsQualifiedXunitAttribute(attributeName);
    }

    private static bool IsQualifiedXunitAttribute(string? name)
    {
        var normalizedName = name?.Replace("global::", string.Empty, StringComparison.Ordinal);
        return normalizedName is "Xunit.Fact"
            or "Xunit.FactAttribute"
            or "Xunit.Theory"
            or "Xunit.TheoryAttribute";
    }

    private static string Read(JsonElement item, string property) => item.GetProperty(property).GetString()
        ?? throw new InvalidOperationException($"Test taxonomy property '{property}' must contain text.");
}
