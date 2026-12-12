using System.Net;
using System.Text.Json;
using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies that the Gallery operations reads answer an identified administrator and audit every access.</summary>
public sealed class CatalogGalleryOperationsEndpointTests
{
    [Theory]
    [InlineData("", GalleryOperationsAccess.PlacementViewed)]
    [InlineData("/diagnostics", GalleryOperationsAccess.DiagnosticsExported)]
    public async Task Placement_reads_return_the_placement_and_audit_the_access(string suffix, GalleryOperationsAccess access)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await CatalogTourEndpointScenario.Create(published: false, ct);
        var scenario = GalleryOperationsReads.Attach(host);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(scenario.PlacementPath(scenario.Placement.Sequence, suffix), ct);
        var placement = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        placement.GetProperty("intentId").GetGuid().ShouldBe(scenario.Placement.IntentId);
        var record = scenario.Audit.Records.ShouldHaveSingleItem();
        record.Access.ShouldBe(access);
        record.ActorId.ShouldBe("test-user");
        record.CatalogTourId.ShouldBe(scenario.Placement.CatalogTourId);
        record.Sequence.ShouldBe(scenario.Placement.Sequence);
        record.WorkflowCorrelationId.ShouldBe(scenario.Placement.IntentId);
        record.Found.ShouldBeTrue();
    }

    [Fact]
    public async Task An_unknown_placement_is_not_found_and_the_miss_is_audited()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await CatalogTourEndpointScenario.Create(published: false, ct);
        var scenario = GalleryOperationsReads.Attach(host);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(scenario.PlacementPath(scenario.Placement.Sequence + 1), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var record = scenario.Audit.Records.ShouldHaveSingleItem();
        record.Found.ShouldBeFalse();
        record.WorkflowCorrelationId.ShouldBeNull();
    }

    [Fact]
    public async Task The_placement_requested_by_a_wake_event_is_returned_and_audited_with_its_tour_and_sequence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await CatalogTourEndpointScenario.Create(published: false, ct);
        var scenario = GalleryOperationsReads.Attach(host);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(GalleryOperationsReads.OriginalWakePath(scenario.OriginalWakeEventId), ct);
        var placement = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        placement.GetProperty("sequence").GetInt64().ShouldBe(scenario.Placement.Sequence);
        scenario.Audit.Records.ShouldHaveSingleItem().ShouldBe(new GalleryOperationsAccessRecord(
            GalleryOperationsAccess.PlacementViewed,
            scenario.Audit.Records[0].ActorId,
            scenario.Placement.CatalogTourId,
            scenario.Placement.Sequence,
            scenario.OriginalWakeEventId,
            Found: true));
    }

    [Fact]
    public async Task A_wake_event_without_a_placement_is_not_found_and_audited_without_a_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await CatalogTourEndpointScenario.Create(published: false, ct);
        var scenario = GalleryOperationsReads.Attach(host);
        using var client = host.CreateClient();
        var unknownWake = Guid.CreateVersion7();

        // Act
        using var response = await client.GetAsync(GalleryOperationsReads.OriginalWakePath(unknownWake), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var record = scenario.Audit.Records.ShouldHaveSingleItem();
        record.CatalogTourId.ShouldBeNull();
        record.Sequence.ShouldBeNull();
        record.WorkflowCorrelationId.ShouldBe(unknownWake);
        record.Found.ShouldBeFalse();
    }

    [Fact]
    public async Task Pending_wakes_of_a_workflow_are_returned_and_the_trace_is_audited()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await CatalogTourEndpointScenario.Create(published: false, ct);
        var scenario = GalleryOperationsReads.Attach(host);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(scenario.PendingWakesPath(), ct);
        var pendingWakes = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        pendingWakes.GetArrayLength().ShouldBe(1);
        var record = scenario.Audit.Records.ShouldHaveSingleItem();
        record.Access.ShouldBe(GalleryOperationsAccess.WorkflowTraced);
        record.WorkflowCorrelationId.ShouldBe(scenario.WorkflowCorrelationId);
        record.Found.ShouldBeTrue();
    }

    [Theory]
    [InlineData("placement", null)]
    [InlineData("placement", "")]
    [InlineData("placement", " ")]
    [InlineData("original-wake", null)]
    [InlineData("pending-wakes", null)]
    public async Task Operations_reads_refuse_a_caller_whose_token_names_no_subject(string read, string? subject)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = await CatalogTourEndpointScenario.Create(published: false, ct);
        var scenario = GalleryOperationsReads.Attach(host);
        host.AuthenticateCallersAs(subject);
        using var client = host.CreateClient();

        // Act
        using var response = await client.GetAsync(scenario.AuditedPath(read), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        scenario.Query.Reads.ShouldBe(0);
        scenario.Audit.Records.ShouldBeEmpty();
    }
}
