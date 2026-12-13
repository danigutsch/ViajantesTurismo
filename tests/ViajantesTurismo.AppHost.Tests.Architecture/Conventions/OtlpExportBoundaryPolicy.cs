using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Keeps production telemetry export on the AppHost route to the trusted Collector.</summary>
/// <remarks>
/// Native Npgsql spans carry SQL text and PostgreSQL error events that only the Collector removes, so an exporter
/// configured in code, a signal-specific endpoint, or a generic endpoint set outside the AppHost routing would export them.
/// </remarks>
internal static partial class OtlpExportBoundaryPolicy
{
    private const string GenericEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";
    private const string CollectorRoutingFile = "ViajantesTurismo.AppHost/ObservabilityStackResourceExtensions.cs";

    private static readonly string[] ScannedExtensions = [".cs", ".csproj", ".props", ".targets", ".json"];

    private static readonly string[] CodeExporterTokens =
        ["AddOtlpExporter", "UseOtlpExporter", "OtlpExporterOptions", "OpenTelemetry.Exporter"];

    /// <summary>Reports production files that configure a telemetry export path of their own.</summary>
    /// <param name="sourceRoot">The production source directory to scan.</param>
    /// <returns>One message per offending line, prefixed with its root-relative path and line number.</returns>
    internal static IEnumerable<string> FindViolations(string sourceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRoot);

        foreach (var file in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var relativePath = Path.GetRelativePath(sourceRoot, file).Replace('\\', '/');
            if (!ScannedExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase) || IsExcluded(relativePath))
            {
                continue;
            }

            var lineNumber = 0;
            foreach (var line in File.ReadLines(file))
            {
                lineNumber++;
                if (FindViolation(relativePath, line) is { } reason)
                {
                    yield return $"{relativePath}:{lineNumber} {reason}";
                }
            }
        }
    }

    private static string? FindViolation(string relativePath, string line)
    {
        if (CodeExporterTokens.FirstOrDefault(token => line.Contains(token, StringComparison.Ordinal)) is { } token)
        {
            return $"configures an exporter with {token}; exporter registration stays in the SharedKernel service defaults routed to the Collector.";
        }

        if (SignalSpecificEndpoint().Match(line) is { Success: true } signalEndpoint)
        {
            return $"sets the signal-specific OTLP endpoint {signalEndpoint.Value}, which overrides the Collector routing.";
        }

        if (line.Contains(GenericEndpointVariable, StringComparison.Ordinal)
            && !string.Equals(relativePath, CollectorRoutingFile, StringComparison.Ordinal))
        {
            return $"sets {GenericEndpointVariable} outside the AppHost Collector routing in {CollectorRoutingFile}.";
        }

        return null;
    }

    /// <summary>Build output is generated, and a lock file records the SharedKernel service defaults' own exporter dependency.</summary>
    private static bool IsExcluded(string relativePath) =>
        relativePath.Split('/').Any(segment => segment is "bin" or "obj")
        || string.Equals(Path.GetFileName(relativePath), "packages.lock.json", StringComparison.Ordinal);

    [GeneratedRegex("OTEL_EXPORTER_OTLP_(TRACES|LOGS|METRICS)_ENDPOINT", RegexOptions.CultureInvariant)]
    private static partial Regex SignalSpecificEndpoint();
}
