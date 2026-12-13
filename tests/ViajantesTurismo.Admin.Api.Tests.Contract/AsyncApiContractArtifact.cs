using ViajantesTurismo.Admin.Api.Tests.Contract.Infrastructure;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>
/// Provides access to the canonical AsyncAPI contract artifact.
/// </summary>
internal static class AsyncApiContractArtifact
{
    /// <summary>
    /// Reads the contents of docs/asyncapi.json from the repository root.
    /// </summary>
    public static string Read()
        => File.ReadAllText(Path.Combine(ContractTestRepository.RootPath, "docs", "asyncapi.json"));
}
