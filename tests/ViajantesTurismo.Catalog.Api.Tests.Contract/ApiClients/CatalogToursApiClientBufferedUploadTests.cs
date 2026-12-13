using System.Net;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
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
        using var content = new MemoryStream("image-bytes"u8.ToArray(), writable: false);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestBody = BufferedRequestContentReader.ReadBody(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = new CatalogTourImageUploadRequest(Guid.CreateVersion7(), content, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass")
        {
            ContentLength = 0
        };

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(SharedKernel.HttpClients.HttpOutcomeKind.NotFound);
        requestBody.ShouldContain("image-bytes", StringComparison.Ordinal);
        requestBody.ShouldContain("filename=mountain.jpg", StringComparison.Ordinal);
    }

    [Fact]
    public async Task UploadTourImage_preserves_local_content_read_failures_when_the_transport_pulls_the_body_in_spans()
    {
        // Arrange
        const string failureMessage = "The selected image could not be read.";
        using var content = new ThrowingReadStream(new IOException(failureMessage));
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            _ = BufferedRequestContentReader.ReadBody(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = new CatalogTourImageUploadRequest(Guid.CreateVersion7(), content, "unreadable.jpg", "image/jpeg", "Unreadable image")
        {
            ContentLength = 0
        };

        // Act
        Func<Task> action = async () => await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        var exception = await action.ShouldThrow<IOException>();
        exception.Message.ShouldBe(failureMessage);
        content.IsDisposed.ShouldBeTrue();
    }
}
