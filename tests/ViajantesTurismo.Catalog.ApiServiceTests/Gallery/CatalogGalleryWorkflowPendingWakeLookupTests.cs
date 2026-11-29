using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.ApiServiceTests.Gallery;

/// <summary>Verifies the authorized, metadata-only lookup of pending Gallery wakes by exact workflow identifier.</summary>
[TestFocus(TestFocus.Security)]
[TestHost(TestHost.TestServer)]
public sealed class CatalogGalleryWorkflowPendingWakeLookupTests
{
    [Theory]
    [InlineData("Admin", false, true, HttpStatusCode.OK)]
    [InlineData("Admin", false, false, HttpStatusCode.OK)]
    [InlineData("Admin", true, false, HttpStatusCode.BadRequest)]
    [InlineData(null, false, true, HttpStatusCode.Unauthorized)]
    [InlineData("Operator", false, true, HttpStatusCode.Forbidden)]
    [InlineData("Reader", false, true, HttpStatusCode.Forbidden)]
    public async Task Gallery_workflow_lookup_returns_only_authorized_pending_wake_metadata(
        string? role, bool emptyWorkflowId, bool hasPendingWakes, HttpStatusCode expectedStatus)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var workflowId = emptyWorkflowId ? Guid.Empty : Guid.CreateVersion7();
        var recordedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        CatalogGalleryPendingWakeDeliveryDto[] expectedWakes = hasPendingWakes
            ? [new CatalogGalleryPendingWakeDeliveryDto(Guid.CreateVersion7(), recordedAt, 1, recordedAt.AddMinutes(1), recordedAt.AddMinutes(2))]
            : [];
        var placement = hasPendingWakes
            ? new GetCatalogGalleryPlacementStatusDto(Guid.CreateVersion7(), 1, workflowId, CatalogGalleryPlacementStatusDto.Pending, null, recordedAt, null)
            {
                RelatedPendingWakes = expectedWakes,
            }
            : null;
        var query = new StubCatalogGalleryOperationsQuery(placement);
        await using var baseline = CatalogApiTestHost.CreateAnonymous();
        await using var factory = baseline.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<ICatalogGalleryOperationsQuery>(query)));
        using var client = factory.CreateClient();
        if (role is not null)
        {
            CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        var route = new Uri($"/api/v1/catalog/operations/gallery/workflows/{workflowId:D}/pending-wakes", UriKind.Relative);

        // Act
        using var response = await client.GetAsync(route, ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        query.Request.ShouldBeNull();
        query.OriginalWakeRequest.ShouldBeNull();
        query.PendingWakesWorkflowRequest.ShouldBe(expectedStatus == HttpStatusCode.OK ? workflowId : null);
        if (expectedStatus == HttpStatusCode.OK)
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var wakes = body.Deserialize<CatalogGalleryPendingWakeDeliveryDto[]>(JsonSerializerOptions.Web);
            wakes.ShouldNotBeNull().ShouldBe(expectedWakes);
            foreach (var wake in body.EnumerateArray())
            {
                var fields = wake.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
                fields.ShouldBe(["eventId", "failedAttempts", "lastAttemptAt", "nextAttemptAt", "recordedAt"]);
            }
        }
    }
}
