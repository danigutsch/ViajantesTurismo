namespace ViajantesTurismo.Admin.Api.Tests.Contract.Bookings;

/// <summary>
/// Verifies that the generated bookings artifact remains compatible with the canonical artifact.
/// </summary>
public sealed class BookingsOpenApiGeneratedArtifactCompatibilityTests
{
    [Fact]
    public async Task Generated_bookings_artifact_matches_the_canonical_artifact_contract_slice()
    {
        // Arrange
        var generatedDocument = await BookingsOpenApiDocumentClient.GetGeneratedDocument(TestContext.Current.CancellationToken);
        var canonicalDocument = await BookingsOpenApiDocumentClient.GetDocument(TestContext.Current.CancellationToken);
        var generatedContract = generatedDocument.ToContract();
        var canonicalContract = canonicalDocument.ToContract();

        // Assert
        generatedDocument.ShouldNotDefineSupersededOperations();
        canonicalDocument.ShouldNotDefineSupersededOperations();
        generatedContract.ShouldMatchCanonicalConsumerSlice();
        generatedContract.ShouldMatchCanonicalArtifact(canonicalContract);
    }
}
