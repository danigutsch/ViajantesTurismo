using SharedKernel.Testing;
using ViajantesTurismo.HostedTests.Admin.Infrastructure.Messaging;
using ViajantesTurismo.HostedTests.Catalog.Infrastructure.Tours;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.HostedTests.Management;

/// <summary>Traces one Gallery workflow across the Catalog placement journal, Gallery outbox, Admin outbox and Catalog transport.</summary>
[Trait(TestTraitNames.AreaName, "management-web")]
[TestScope(TestScope.Integration)]
public sealed class WorkflowTracePostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task The_trace_joins_only_the_placement_workflow_rows_from_both_databases_and_flags_the_terminal_delivery()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var catalogDatabase = await shared.Databases.Create(ct);
        await using var adminDatabase = await shared.Databases.Create(ct);
        await using var gallery = await CatalogGalleryIntentPostgreSqlScenario.Create(catalogDatabase.ConnectionString, ct);
        await using var admin = await MessagingControlPostgreSqlScenario.Create(adminDatabase.ConnectionString, ct);
        var tour = await gallery.SeedDraft(authoredGallery: false, ct);
        var otherTour = await gallery.SeedDraft("dolomites", "Dolomites", authoredGallery: false, ct);
        var (workflowId, _) = await gallery.QueuePhoto(tour.Id, ct);
        var (otherWorkflowId, _) = await gallery.QueuePhoto(otherTour.Id, ct);
        var adminEventId = await admin.EnqueueOutbox("Traced tour", workflowId, ct);
        var otherAdminEventId = await admin.EnqueueOutbox("Other tour", otherWorkflowId, ct);
        var deliveryEventId = Guid.CreateVersion7().ToString();
        await admin.SeedCatalogDelivery(deliveryEventId, """{"note":"traced"}""", workflowId, poisoned: true, processed: false, ct);
        var otherDeliveryEventId = Guid.CreateVersion7().ToString();
        await admin.SeedCatalogDelivery(otherDeliveryEventId, """{"note":"other"}""", otherWorkflowId, poisoned: true, processed: false, ct);
        var sources = new WorkflowTracePostgreSqlSources(gallery, admin);
        var workflow = workflowId.ToString("D");

        // Act
        var trace = await WorkflowTraceResult.Load(workflowId, sources, sources, TimeProvider.System.GetUtcNow());

        // Assert
        trace.Unavailable.ShouldBeEmpty();
        trace.PlacementAvailable.ShouldBeTrue();
        var placement = trace.Placement.ShouldNotBeNull();
        placement.IntentId.ShouldBe(workflowId);
        placement.CatalogTourId.ShouldBe(tour.Id);
        var steps = trace.Timeline.Select(static entry => (entry.Source, entry.Description, entry.EventId)).ToArray();
        steps.ShouldContain(("Gallery", "Placement accepted", workflow));
        steps.ShouldContain(("Gallery outbox", "Wake queued", workflow));
        steps.ShouldContain(("Admin outbox", "Message queued", adminEventId));
        steps.ShouldContain(("Catalog delivery", "Delivery received", deliveryEventId));
        steps.ShouldContain(("Catalog delivery", "Terminal consumption failure", deliveryEventId));
        var eventIds = steps.Select(static step => step.EventId).ToArray();
        eventIds.ShouldNotContain(otherWorkflowId.ToString("D"));
        eventIds.ShouldNotContain(otherAdminEventId);
        eventIds.ShouldNotContain(otherDeliveryEventId);
        var times = trace.Timeline.Select(static entry => entry.OccurredAt).ToArray();
        var orderedTimes = times.Order().ToArray();
        times.ShouldBe(orderedTimes);
        trace.Candidates.ShouldContain("A Catalog delivery for this workflow reached terminal failure.");
    }
}
