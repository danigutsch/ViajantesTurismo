using System.Net;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Verifies image uploads over a transport that streams the file part on its own, in arrays or in spans.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogToursApiClientUploadPartStreamTests
{
    [Fact]
    public async Task UploadTourImage_sends_a_file_of_undeclared_length_when_the_transport_reads_the_file_part_in_arrays()
    {
        // Arrange
        var filePart = string.Empty;
        using var content = CatalogTourImageUploads.SeekableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            filePart = UploadFilePartReader.ReadInArrays(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = CatalogTourImageUploads.OfUndeclaredLength(content);

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        filePart.ShouldBe(CatalogTourImageUploads.SeekableContentText);
    }

    [Fact]
    public async Task UploadTourImage_lets_the_transport_rewind_a_seekable_file_of_undeclared_length_and_send_it_again()
    {
        // Arrange
        var passes = (First: string.Empty, Second: string.Empty);
        using var content = CatalogTourImageUploads.SeekableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            passes = UploadFilePartReader.ReadInArraysTwice(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = CatalogTourImageUploads.OfUndeclaredLength(content);

        // Act
        var outcome = await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        passes.First.ShouldBe(CatalogTourImageUploads.SeekableContentText);
        passes.Second.ShouldBe(CatalogTourImageUploads.SeekableContentText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UploadTourImage_preserves_local_read_failures_when_the_transport_reads_the_file_part_itself(bool inSpans)
    {
        // Arrange
        using var content = CatalogTourImageUploads.UnreadableContent();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            _ = inSpans
                ? UploadFilePartReader.ReadInSpans(request, TestContext.Current.CancellationToken)
                : UploadFilePartReader.ReadInArrays(request, TestContext.Current.CancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created);
        });
        var sut = new CatalogToursApiClient(httpClient);
        var upload = CatalogTourImageUploads.Unreadable(content);

        // Act
        Func<Task> action = async () => await sut.UploadTourImage(Guid.CreateVersion7(), upload, null, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldPreserveReadFailure(content);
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
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
    }
}
