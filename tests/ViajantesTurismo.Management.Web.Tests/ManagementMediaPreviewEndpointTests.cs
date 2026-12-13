using Microsoft.AspNetCore.TestHost;
using SharedKernel.Testing;
using System.Net;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestScope(TestScope.Integration)]
public sealed class ManagementMediaPreviewEndpointTests
{
    private static readonly Uri Preview = new("/catalog/media/images/00000000-0000-4000-8000-000000000001/preview/640/jpg", UriKind.Relative);

    [Fact]
    public async Task A_preview_the_catalog_does_not_hold_is_not_found_and_not_cacheable()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var catalogApi = new FakeCatalogToursApiClient { Media = null };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(ct, catalogApi);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(Preview, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var noStore = response.Headers.CacheControl?.NoStore;
        noStore.ShouldNotBeNull().ShouldBeTrue();
        catalogApi.LastMediaWidth.ShouldBe(640);
    }

    [Fact]
    public async Task A_catalog_request_that_times_out_answers_service_unavailable()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var catalogApi = new FakeCatalogToursApiClient { MediaPreviewFailure = new TaskCanceledException("synthetic-catalog-timeout") };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(ct, catalogApi);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(Preview, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var noStore = response.Headers.CacheControl?.NoStore;
        noStore.ShouldNotBeNull().ShouldBeTrue();
        var body = await response.Content.ReadAsStringAsync(ct);
        body.ShouldNotContain("synthetic-catalog-timeout", StringComparison.Ordinal);
    }
}
