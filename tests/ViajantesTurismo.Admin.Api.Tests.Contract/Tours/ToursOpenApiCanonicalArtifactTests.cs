namespace ViajantesTurismo.Admin.Api.Tests.Contract.Tours;

/// <summary>
/// Verifies that the canonical tours OpenAPI artifact preserves the consumer-owned contract slice.
/// </summary>
public sealed class ToursOpenApiCanonicalArtifactTests
{
    [Fact]
    public async Task Reads_the_tours_OpenApi_document_through_the_canonical_artifact()
    {
        // Act
        var document = await ToursOpenApiDocumentClient.GetDocument(TestContext.Current.CancellationToken);
        var contract = document.ToContract();

        // Assert
        document.ShouldNotDefineSupersededOperations();
        contract.ShouldMatchCanonicalConsumerSlice();
    }
}
