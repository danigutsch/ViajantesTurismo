using Microsoft.AspNetCore.TestHost;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.ApiServiceTests.Gallery;

/// <summary>Verifies that a sole Admin's read-only Gallery operations reads are audited without payloads.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
public sealed class CatalogGalleryOperationsAuditTests
{
    private const string Path = "/api/v1/catalog/operations/gallery";

    [Theory]
    [InlineData(false, GalleryOperationsAccess.PlacementViewed)]
    [InlineData(true, GalleryOperationsAccess.DiagnosticsExported)]
    public async Task A_sole_admin_placement_read_is_audited_with_its_target_and_outcome(bool diagnostics, GalleryOperationsAccess expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourId = Guid.CreateVersion7();
        var intentId = Guid.CreateVersion7();
        var placement = new GetCatalogGalleryPlacementStatusDto(
            tourId, 3, intentId, CatalogGalleryPlacementStatusDto.Pending, null, DateTimeOffset.UnixEpoch, null);
        var audit = new TestGalleryOperationsAccessAudit();
        await using var host = GalleryOperationsAuditHost.CreateAdmin(new StubCatalogGalleryOperationsQuery(placement), audit);
        var client = host.Client;
        var route = diagnostics ? $"{Path}/{tourId:D}/placements/3/diagnostics" : $"{Path}/{tourId:D}/placements/3";

        // Act
        using var response = await client.GetAsync(new Uri(route, UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        audit.Records.ShouldBe([new GalleryOperationsAccessRecord(expected, "test-user", tourId, 3, intentId, true)]);
    }

    [Fact]
    public async Task A_missing_placement_or_original_wake_is_still_audited_as_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourId = Guid.CreateVersion7();
        var wakeId = Guid.CreateVersion7();
        var audit = new TestGalleryOperationsAccessAudit();
        await using var host = GalleryOperationsAuditHost.CreateAdmin(new StubCatalogGalleryOperationsQuery(null), audit);
        var client = host.Client;

        // Act
        using var placement = await client.GetAsync(new Uri($"{Path}/{tourId:D}/placements/4", UriKind.Relative), ct);
        using var wake = await client.GetAsync(new Uri($"{Path}/original-wakes/{wakeId:D}/placement", UriKind.Relative), ct);

        // Assert
        placement.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        wake.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        audit.Records.ShouldBe([
            new GalleryOperationsAccessRecord(GalleryOperationsAccess.PlacementViewed, "test-user", tourId, 4, null, false),
            new GalleryOperationsAccessRecord(GalleryOperationsAccess.PlacementViewed, "test-user", null, null, wakeId, false),
        ]);
    }

    [Fact]
    public async Task A_workflow_trace_and_an_original_wake_lookup_audit_the_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var workflowId = Guid.CreateVersion7();
        var tourId = Guid.CreateVersion7();
        var recordedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        var placement = new GetCatalogGalleryPlacementStatusDto(
            tourId, 2, workflowId, CatalogGalleryPlacementStatusDto.Pending, null, recordedAt, null)
        {
            RelatedPendingWakes = [new CatalogGalleryPendingWakeDeliveryDto(workflowId, recordedAt, 2, recordedAt, recordedAt.AddMinutes(1))],
        };
        var audit = new TestGalleryOperationsAccessAudit();
        await using var host = GalleryOperationsAuditHost.CreateAdmin(new StubCatalogGalleryOperationsQuery(placement), audit);
        var client = host.Client;

        // Act
        using var trace = await client.GetAsync(new Uri($"{Path}/workflows/{workflowId:D}/pending-wakes", UriKind.Relative), ct);
        using var wake = await client.GetAsync(new Uri($"{Path}/original-wakes/{workflowId:D}/placement", UriKind.Relative), ct);

        // Assert
        trace.StatusCode.ShouldBe(HttpStatusCode.OK);
        wake.StatusCode.ShouldBe(HttpStatusCode.OK);
        audit.Records.ShouldBe([
            new GalleryOperationsAccessRecord(GalleryOperationsAccess.WorkflowTraced, "test-user", null, null, workflowId, true),
            new GalleryOperationsAccessRecord(GalleryOperationsAccess.PlacementViewed, "test-user", tourId, 2, workflowId, true),
        ]);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    public async Task Diagnostics_require_the_admin_role_and_record_nothing_otherwise(string? role, HttpStatusCode expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubCatalogGalleryOperationsQuery(null);
        var audit = new TestGalleryOperationsAccessAudit();
        await using var baseline = CatalogApiTestHost.CreateAnonymous();
        await using var factory = baseline.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ICatalogGalleryOperationsQuery>(query);
            services.AddSingleton<IGalleryOperationsAccessAudit>(audit);
        }));
        using var client = factory.CreateClient();
        if (role is not null)
        {
            CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        // Act
        using var response = await client.GetAsync(new Uri($"{Path}/{Guid.CreateVersion7():D}/placements/1/diagnostics", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(expected);
        query.Request.ShouldBeNull();
        audit.Records.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000/placements/1/diagnostics")]
    [InlineData("11111111-1111-1111-1111-111111111111/placements/0/diagnostics")]
    public async Task Invalid_diagnostics_targets_are_rejected_without_an_audit(string target)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var audit = new TestGalleryOperationsAccessAudit();
        await using var host = GalleryOperationsAuditHost.CreateAdmin(new StubCatalogGalleryOperationsQuery(null), audit);
        var client = host.Client;

        // Act
        using var response = await client.GetAsync(new Uri($"{Path}/{target}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        audit.Records.ShouldBeEmpty();
    }

}
