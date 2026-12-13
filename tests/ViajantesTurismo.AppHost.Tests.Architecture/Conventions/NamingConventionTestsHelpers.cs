using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Helpers for the naming convention tests over types and feature files.</summary>
internal static partial class NamingConventionTestsHelpers
{
    /// <summary>Reports whether the namespace starts with any of the solution root namespaces.</summary>
    public static bool IsWithinSolution(string? @namespace, IReadOnlyCollection<string> solutionRootNamespaces)
    {
        return @namespace is not null
            && solutionRootNamespaces.Any(root => @namespace.StartsWith(root, StringComparison.Ordinal));
    }

    /// <summary>Reports whether the type is a static class, which the runtime marks abstract and sealed.</summary>
    public static bool IsStaticClass(Type type) => type is { IsAbstract: true, IsSealed: true };

    /// <summary>Reports whether the path is build output, a feature-file code-behind, or other generated test source.</summary>
    public static bool IsGeneratedTestPath(string path)
    {
        var normalizedPath = path.Replace('\\', '/');

        return normalizedPath.Contains("/bin/", StringComparison.Ordinal)
            || normalizedPath.Contains("/obj/", StringComparison.Ordinal)
            || normalizedPath.EndsWith(".feature.cs", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"^[a-z0-9]+(?:-[a-z0-9]+)+\.feature$", RegexOptions.Compiled)]
    public static partial Regex KebabCaseFeatureFileRegex();
}
