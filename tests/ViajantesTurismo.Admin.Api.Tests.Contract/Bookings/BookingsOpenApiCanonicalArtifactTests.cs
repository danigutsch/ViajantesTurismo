namespace ViajantesTurismo.Admin.Api.Tests.Contract.Bookings;

/// <summary>
/// Verifies that the canonical bookings OpenAPI artifact preserves the consumer-owned contract slice.
/// </summary>
public sealed class BookingsOpenApiCanonicalArtifactTests
{
    [Fact]
    public async Task Reads_the_bookings_OpenApi_document_through_the_canonical_artifact()
    {
        // Act
        var document = await BookingsOpenApiDocumentClient.GetDocument(TestContext.Current.CancellationToken);
        var contract = document.ToContract();

        // Assert
        document.ShouldNotDefineSupersededOperations();
        contract.ShouldMatchCanonicalConsumerSlice();
    }
}
