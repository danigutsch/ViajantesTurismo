using System.Net;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Verifies image uploads over a transport that pulls the request body through the content's read stream.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogToursApiClientBufferedUploadTests
{
    [Fact]
    public async Task UploadTourImage_sends_the_file_when_the_transport_pulls_the_body_in_spans()
    {
        // Arrange
        var requestBody = string.Empty;
        using var content = CatalogTourImageUploads.SeekableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestBody = BufferedRequestContentReader.ReadBody(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = CatalogTourImageUploads.OfUndeclaredLength(content);

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        requestBody.ShouldCarryTheMountainFile();
    }

    [Fact]
    public async Task UploadTourImage_preserves_local_content_read_failures_when_the_transport_pulls_the_body_in_spans()
    {
        // Arrange
        using var content = CatalogTourImageUploads.UnreadableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            _ = BufferedRequestContentReader.ReadBody(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = CatalogTourImageUploads.UnreadableOfUndeclaredLength(content);

        // Act
        Func<Task> action = async () => await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldPreserveReadFailure(content);
    }
}
