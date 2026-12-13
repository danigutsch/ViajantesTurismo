using SharedKernel.Testing.Snapshots;
using ViajantesTurismo.Branding.Contracts.Http.Tests.Contract.Infrastructure;

namespace ViajantesTurismo.Branding.Contracts.Http.Tests.Contract;

/// <summary>
/// Verifies that canonical Branding OpenAPI artifacts stay aligned with generated boundary artifacts.
/// </summary>
internal static class BrandingOpenApiArtifactDriftGuard
{
    private const string CanonicalArtifactSuffix = ".openapi.json";
    private const string GeneratedArtifactPrefix = "ViajantesTurismo.Catalog.Api_";
    private const string RefreshHint = "Generate with `dotnet ci openapi generate --target branding` in a fresh clone or worktree; refresh with `dotnet ci openapi refresh --target branding` after intentional HTTP contract changes.";

    /// <summary>Creates the snapshot set that compares canonical Branding OpenAPI artifacts with the generated ones.</summary>
    public static JsonSnapshotArtifactSet CreateSnapshotSet()
    {
        var openApiDirectory = Path.Combine(
            BrandingContractTestRepository.RootPath,
            "src",
            "ViajantesTurismo.Branding.Contracts.Http",
            "OpenApi");
        return new JsonSnapshotArtifactSet(
            openApiDirectory,
            Path.Combine(openApiDirectory, ".generated"),
            CanonicalArtifactSuffix,
            GeneratedArtifactPrefix,
            "Branding OpenAPI",
            RefreshHint,
            new Dictionary<string, string>(StringComparer.Ordinal));
    }
}
