using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Public.Web.Tests.Components.Pages;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicPageCatalogFailureLoggingTests
{
    [Theory]
    [InlineData("/en", "GetPublishedTourPage")]
    [InlineData("/pt/group-bike-tours", "GetPublishedTourPage")]
    [InlineData("/en/group-bike-tours/coastal-ride", "GetPublishedTourDetailsPage")]
    [InlineData("/pt/gallery", "ListPublishedAlbums")]
    [InlineData("/en/gallery/coastal-ride", "GetPublishedAlbum")]
    public async Task A_page_logs_a_warning_with_the_failure_type_when_the_catalog_transport_throws(string path, string operation)
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient
        {
            ThrowHttpRequestExceptionOnListRequests = true,
            ThrowHttpRequestExceptionOnDetailsRequests = true
        };
        catalog.AddTour(PublicTourTestData.CreateDetails("coastal-ride", "Coastal Ride"));
        using var logs = new RecordingLoggerProvider();
        await using var site = PublicSite.Start(catalog, logs: logs);

        // Act
        using var response = await site.Get(path);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        logs.ShouldHaveOneWarning("CatalogRequestFailed", $"Public Catalog request {operation} failed with HttpRequestException (request error Unknown).");
    }

    [Fact]
    public async Task Home_logs_a_warning_when_the_hero_content_transport_throws()
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient { ThrowHttpRequestExceptionOnContentRequests = true };
        using var logs = new RecordingLoggerProvider();
        await using var site = PublicSite.Start(catalog, logs: logs);

        // Act
        using var response = await site.Get("/en");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        logs.ShouldHaveOneWarning("CatalogRequestFailed", "Public Catalog request GetPublicContent failed with HttpRequestException (request error Unknown).");
    }

    [Theory]
    [InlineData("/en", "GetPublishedTourPage")]
    [InlineData("/en/group-bike-tours", "GetPublishedTourPage")]
    [InlineData("/pt/group-bike-tours/coastal-ride", "GetPublishedTourDetailsPage")]
    [InlineData("/en/gallery", "ListPublishedAlbums")]
    [InlineData("/pt/gallery/coastal-ride", "GetPublishedAlbum")]
    public async Task A_page_logs_a_warning_when_the_catalog_request_is_canceled_upstream(string path, string operation)
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient
        {
            ThrowOperationCanceledExceptionOnListRequests = true,
            ThrowOperationCanceledExceptionOnDetailsRequests = true
        };
        catalog.AddTour(PublicTourTestData.CreateDetails("coastal-ride", "Coastal Ride"));
        using var logs = new RecordingLoggerProvider();
        await using var site = PublicSite.Start(catalog, logs: logs);

        // Act
        using var response = await site.Get(path);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        logs.ShouldHaveOneWarning("CatalogRequestCanceled", $"Public Catalog request {operation} was canceled before the public site request ended (OperationCanceledException).");
    }
}
