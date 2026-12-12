using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ViajantesTurismo.ArchitectureTests.Conventions;

/// <summary>Checks that a file grants access to internal members only to test projects.</summary>
internal static class InternalsVisibleToPolicy
{
    private const string ItemName = "InternalsVisibleTo";
    private const string ProxyAssembly = "DynamicProxyGenAssembly2";
    private static readonly string[] ProjectExtensions = [".csproj", ".props", ".targets"];

    /// <summary>Reports whether the file can hold a grant.</summary>
    public static bool Covers(string path) => IsProjectFile(path) || HasExtension(path, ".cs");

    /// <summary>Reports every grant in the file that does not go to a test project.</summary>
    public static string[] Inspect(string relativePath, string content) =>
    [
        .. (IsProjectFile(relativePath) ? ReadItems(XDocument.Parse(content)) : ReadAttributes(content))
            .Where(static friend => !IsTestAssembly(friend))
            .Select(friend => $"{relativePath} grants internals to '{friend}'; only test projects may see internal members.")
    ];

    private static IEnumerable<string> ReadItems(XDocument project) =>
        project.Descendants()
            .Where(static element => element.Name.LocalName == ItemName)
            .Select(static element => element.Attribute("Include")?.Value ?? string.Empty)
            .Concat(project.Descendants()
                .Where(static element => element.Name.LocalName == "AssemblyAttribute"
                    && element.Attribute("Include")?.Value.Contains(ItemName, StringComparison.Ordinal) == true)
                .Select(static element => element.Elements().FirstOrDefault(static child => child.Name.LocalName == "_Parameter1")?.Value ?? string.Empty))
            .SelectMany(static include => include.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    private static IEnumerable<string> ReadAttributes(string source) =>
        source.Contains(ItemName, StringComparison.Ordinal)
            ? CSharpSyntaxTree.ParseText(source).GetCompilationUnitRoot().AttributeLists
                .SelectMany(static list => list.Attributes)
                .Where(static attribute => attribute.Name.ToString().Contains(ItemName, StringComparison.Ordinal))
                .Select(static attribute => ReadFriend(attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression))
            : [];

    private static string ReadFriend(ExpressionSyntax? argument) =>
        argument is LiteralExpressionSyntax literal ? literal.Token.ValueText : argument?.ToString() ?? string.Empty;

    private static bool IsTestAssembly(string friend)
    {
        var name = friend.Split(',')[0].Trim();
        return name.EndsWith("Tests", StringComparison.Ordinal)
            || name.Contains(".Tests.", StringComparison.Ordinal)
            || name == ProxyAssembly;
    }

    private static bool IsProjectFile(string path) => ProjectExtensions.Any(extension => HasExtension(path, extension));

    private static bool HasExtension(string path, string extension) =>
        string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase);
}
