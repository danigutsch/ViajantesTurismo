using System.Text.RegularExpressions;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Helpers for the architecture guards that scan Admin test sources for banned test-authoring patterns.</summary>
internal static partial class AdminTestArchitectureGuardTestsHelpers
{
    private static readonly string[] CanonicalTraitNames =
    [
        TestTraitNames.ScopeName,
        TestTraitNames.AreaName,
        TestTraitNames.CapabilityName,
        TestTraitNames.CategoryName,
        TestTraitNames.HostName,
        TestTraitNames.SurfaceName
    ];

    private static readonly Regex HardcodedCanonicalTraitNameRegex = new(
        $@"(?:Trait\s*\(\s*""(?:{string.Join('|', CanonicalTraitNames.Select(Regex.Escape))})""|const\s+string\s+\w+Name\s*=\s*""(?:{string.Join('|', CanonicalTraitNames.Select(Regex.Escape))})"")",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Finds public members that expose the service provider or scopes, returned as "path:Lline text" offenses.</summary>
    public static string[] FindGenericServiceProviderReachThrough(string filePath)
    {
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var lines = File.ReadAllLines(filePath);
        var offenses = new List<string>();

        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            if (!PublicServiceProviderReachThroughRegex().IsMatch(lines[lineIndex]))
            {
                continue;
            }

            offenses.Add($"{Path.GetRelativePath(repositoryRoot, filePath).Replace('\\', '/')}:L{lineIndex + 1} {lines[lineIndex].Trim()}");
        }

        return [.. offenses];
    }

    /// <summary>Finds hardcoded canonical trait names outside raw strings, returned as offenses.</summary>
    public static string[] FindHardcodedCanonicalTraitNames(string filePath)
    {
        if (IsCanonicalTraitNamesFile(filePath))
        {
            return [];
        }

        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var lines = File.ReadAllLines(filePath);
        var offenses = new List<string>();
        var insideRawStringLiteral = false;

        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            var line = lines[lineIndex];
            if (insideRawStringLiteral)
            {
                insideRawStringLiteral = ToggleRawStringLiteralState(line, insideRawStringLiteral);
                continue;
            }

            if (HardcodedCanonicalTraitNameRegex.IsMatch(line) || RedirectingCanonicalTraitNameRegex().IsMatch(line))
            {
                offenses.Add($"{Path.GetRelativePath(repositoryRoot, filePath).Replace('\\', '/')}:L{lineIndex + 1} {line.Trim()}");
            }

            insideRawStringLiteral = ToggleRawStringLiteralState(line, insideRawStringLiteral);
        }

        return [.. offenses];
    }

    /// <summary>Reports whether the path is build output, a feature-file code-behind, or other generated test source.</summary>
    public static bool IsGeneratedTestPath(string path)
    {
        var normalizedPath = path.Replace('\\', '/');
        return normalizedPath.Contains("/bin/", StringComparison.Ordinal)
            || normalizedPath.Contains("/obj/", StringComparison.Ordinal)
            || normalizedPath.Contains("/Snapshots/", StringComparison.Ordinal)
            || normalizedPath.EndsWith(".feature.cs", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"^\s*public\s+.*\b(?:IServiceProvider|IServiceScope|CreateScope|CreateAsyncScope|RunInScope)\b", RegexOptions.Compiled)]
    private static partial Regex PublicServiceProviderReachThroughRegex();

    [GeneratedRegex(@"const\s+string\s+\w+\s*=\s*(?:(?:global::)?PandaBear\.Testing\.)?TestTraitNames\.\w+\s*;", RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex RedirectingCanonicalTraitNameRegex();

    [GeneratedRegex("\"{3,}", RegexOptions.Compiled)]
    private static partial Regex RawStringDelimiterRegex();

    private static bool IsCanonicalTraitNamesFile(string filePath)
    {
        var parentDirectoryName = Path.GetFileName(Path.GetDirectoryName(filePath));

        return Path.GetFileName(filePath).Equals("TestTraitNames.cs", StringComparison.Ordinal)
            && string.Equals(parentDirectoryName, "SharedKernel.Testing", StringComparison.Ordinal);
    }

    private static bool ToggleRawStringLiteralState(string line, bool insideRawStringLiteral)
    {
        var rawStringDelimiterCount = RawStringDelimiterRegex().Count(line);
        return rawStringDelimiterCount % 2 == 0 ? insideRawStringLiteral : !insideRawStringLiteral;
    }
}
