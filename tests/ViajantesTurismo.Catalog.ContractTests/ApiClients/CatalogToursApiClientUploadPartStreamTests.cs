using System.Net;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.ContractTests.ApiClients;

/// <summary>Verifies image uploads over a transport that streams the file part on its own, in arrays or in spans.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogToursApiClientUploadPartStreamTests
{
    [Fact]
    public async Task UploadTourImage_sends_a_file_of_undeclared_length_when_the_transport_reads_the_file_part_in_arrays()
    {
        // Arrange
        var filePart = string.Empty;
        using var content = new MemoryStream("image-bytes"u8.ToArray(), writable: false);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            filePart = UploadFilePartReader.ReadInArrays(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = new CatalogTourImageUploadRequest(content, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass")
        {
            ContentLength = 0
        };

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(SharedKernel.HttpClients.HttpOutcomeKind.NotFound);
        filePart.ShouldBe("image-bytes");
    }

    [Fact]
    public async Task UploadTourImage_lets_the_transport_rewind_a_seekable_file_of_undeclared_length_and_send_it_again()
    {
        // Arrange
        var passes = (First: string.Empty, Second: string.Empty);
        using var content = new MemoryStream("image-bytes"u8.ToArray(), writable: false);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            passes = UploadFilePartReader.ReadInArraysTwice(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = new CatalogTourImageUploadRequest(content, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass")
        {
            ContentLength = 0
        };

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(SharedKernel.HttpClients.HttpOutcomeKind.NotFound);
        passes.First.ShouldBe("image-bytes");
        passes.Second.ShouldBe("image-bytes");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UploadTourImage_preserves_local_read_failures_when_the_transport_reads_the_file_part_itself(bool inSpans)
    {
        // Arrange
        const string failureMessage = "The selected image could not be read.";
        using var content = new ThrowingReadStream(new IOException(failureMessage));
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            _ = inSpans
                ? UploadFilePartReader.ReadInSpans(request, TestContext.Current.CancellationToken)
                : UploadFilePartReader.ReadInArrays(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = new CatalogTourImageUploadRequest(content, "unreadable.jpg", "image/jpeg", "Unreadable image");

        // Act
        Func<Task> action = async () => await sut.UploadTourImage(Guid.CreateVersion7(), upload, TestContext.Current.CancellationToken);

        // Assert
        var exception = await action.ShouldThrow<IOException>();
        exception.Message.ShouldBe(failureMessage);
        content.IsDisposed.ShouldBeTrue();
    }

    [Fact]
    public async Task GetTour_treats_a_success_response_without_a_tour_as_no_usable_tour()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("null"));
        var sut = new CatalogToursApiClient(httpClient);

        // Act
        var outcome = await sut.GetTour(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Value.ShouldBeNull();
        outcome.Kind.ShouldBe(SharedKernel.HttpClients.HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task GetContent_treats_a_success_response_without_a_list_as_no_usable_content()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("null"));
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.GetContent(TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(SharedKernel.HttpClients.HttpOutcomeKind.MalformedBody);
    }
}
