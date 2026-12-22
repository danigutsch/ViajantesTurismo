namespace ViajantesTurismo.Admin.Api.Tests.Contract.Customers;

/// <summary>
/// Verifies that the canonical customers OpenAPI artifact preserves the consumer-owned contract slice.
/// </summary>
public sealed class CustomersOpenApiCanonicalArtifactTests
{
    [Fact]
    public async Task Reads_the_customers_OpenApi_document_through_the_canonical_artifact()
    {
        // Act
        var document = await CustomersOpenApiDocumentClient.GetDocument(TestContext.Current.CancellationToken);
        var contract = document.ToContract();

        // Assert
        document.ShouldNotDefineSupersededOperations();
        contract.ShouldMatchCanonicalConsumerSlice();
    }
}
