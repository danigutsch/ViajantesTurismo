using System.Xml.Linq;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Checks that a repository tool opts in to the SharedKernel thin-tool analyzers.</summary>
internal static class ToolWrapperRegistrationPolicy
{
    private const string AnalyzerPackage = "PandaBear.SharedKernel.CommandLine.Analyzers";
    private const string AnalyzerAssets = "analyzers";

    /// <summary>Reports the wrapper project's registration errors.</summary>
    public static string[] Inspect(string root, string projectPath, XDocument project)
    {
        var relativePath = Path.GetRelativePath(root, projectPath).Replace('\\', '/');
        var references = project.Descendants("PackageReference")
            .Where(static reference => string.Equals(reference.Attribute("Include")?.Value, AnalyzerPackage, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (references.Length == 0)
        {
            return [$"{relativePath} must opt in to SKCLI001 and SKCLI002 with a {AnalyzerPackage} package reference."];
        }

        var diagnostics = new List<string>();
        if (references.Any(static reference => !HasAsset(ReadMetadata(reference, "PrivateAssets"), "all")))
        {
            diagnostics.Add($"{relativePath} must keep the {AnalyzerPackage} package reference private with PrivateAssets=all.");
        }

        if (references.Any(static reference => DropsAnalyzers(reference)))
        {
            diagnostics.Add($"{relativePath} must keep the analyzer assets of the {AnalyzerPackage} package reference.");
        }

        if (project.Descendants("PackageReference").Any(static reference => Removes(reference)))
        {
            diagnostics.Add($"{relativePath} must not remove the {AnalyzerPackage} package reference.");
        }

        return [.. diagnostics];
    }

    private static bool DropsAnalyzers(XElement reference)
    {
        var excluded = ReadMetadata(reference, "ExcludeAssets");
        var included = ReadMetadata(reference, "IncludeAssets");
        return HasAsset(excluded, AnalyzerAssets)
            || HasAsset(excluded, "all")
            || (included is not null && !HasAsset(included, AnalyzerAssets) && !HasAsset(included, "all"));
    }

    private static bool Removes(XElement reference) =>
        reference.Attribute("Remove")?.Value.Split(';', StringSplitOptions.TrimEntries)
            .Contains(AnalyzerPackage, StringComparer.OrdinalIgnoreCase) == true;

    private static bool HasAsset(string? assets, string asset) =>
        assets?.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Contains(asset, StringComparer.OrdinalIgnoreCase) == true;

    private static string? ReadMetadata(XElement item, string name) => item.Element(name)?.Value ?? item.Attribute(name)?.Value;
}
