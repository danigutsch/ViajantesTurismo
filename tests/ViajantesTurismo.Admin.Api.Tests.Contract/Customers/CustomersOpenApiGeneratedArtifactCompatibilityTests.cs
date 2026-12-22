namespace ViajantesTurismo.Admin.Api.Tests.Contract.Customers;

/// <summary>
/// Verifies that the generated customers artifact remains compatible with the canonical artifact.
/// </summary>
public sealed class CustomersOpenApiGeneratedArtifactCompatibilityTests
{
    [Fact]
    public async Task Generated_customers_artifact_matches_the_canonical_artifact_contract_slice()
    {
        // Arrange
        var generatedDocument = await CustomersOpenApiDocumentClient.GetGeneratedDocument(TestContext.Current.CancellationToken);
        var canonicalDocument = await CustomersOpenApiDocumentClient.GetDocument(TestContext.Current.CancellationToken);
        var generatedContract = generatedDocument.ToContract();
        var canonicalContract = canonicalDocument.ToContract();

        // Assert
        generatedDocument.ShouldNotDefineSupersededOperations();
        canonicalDocument.ShouldNotDefineSupersededOperations();
        generatedContract.ShouldMatchCanonicalConsumerSlice();
        generatedContract.ShouldMatchCanonicalArtifact(canonicalContract);
    }
}
