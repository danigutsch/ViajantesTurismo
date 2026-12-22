namespace ViajantesTurismo.Admin.Api.Tests.Contract.Tours;

/// <summary>
/// Verifies that the generated tours artifact remains compatible with the canonical artifact.
/// </summary>
public sealed class ToursOpenApiGeneratedArtifactCompatibilityTests
{
    [Fact]
    public async Task Generated_tours_artifact_matches_the_canonical_artifact_contract_slice()
    {
        // Arrange
        var generatedDocument = await ToursOpenApiDocumentClient.GetGeneratedDocument(TestContext.Current.CancellationToken);
        var canonicalDocument = await ToursOpenApiDocumentClient.GetDocument(TestContext.Current.CancellationToken);
        var generatedContract = generatedDocument.ToContract();
        var canonicalContract = canonicalDocument.ToContract();

        // Assert
        generatedDocument.ShouldNotDefineSupersededOperations();
        canonicalDocument.ShouldNotDefineSupersededOperations();
        generatedContract.ShouldMatchCanonicalConsumerSlice();
        generatedContract.ShouldMatchCanonicalArtifact(canonicalContract);
    }
}
