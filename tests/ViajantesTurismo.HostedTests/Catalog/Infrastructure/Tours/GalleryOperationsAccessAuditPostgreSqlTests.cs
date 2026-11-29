using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.HostedTests.Catalog.Infrastructure.Tours;

/// <summary>Verifies the private Gallery operations audit on the migrated Catalog schema.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class GalleryOperationsAccessAuditPostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Each_audited_read_appends_one_metadata_row_with_its_access_named_as_text()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(authoredGallery: false, ct);
        var (workflowId, sequence) = await scenario.QueuePhoto(tour.Id, ct);
        var viewed = new GalleryOperationsAccessRecord(GalleryOperationsAccess.PlacementViewed, "operator-a", tour.Id, sequence, workflowId, true);
        var traced = new GalleryOperationsAccessRecord(GalleryOperationsAccess.WorkflowTraced, "operator-b", null, null, workflowId, false);

        // Act
        await scenario.AccessAudit.Record(viewed, ct);
        await scenario.AccessAudit.Record(traced, ct);
        await scenario.AccessAudit.Record(traced, ct);
        var rows = await scenario.ReadAccessAudits(ct);

        // Assert
        rows.Count.ShouldBe(3);
        var placement = rows[0];
        placement.Access.ShouldBe(nameof(GalleryOperationsAccess.PlacementViewed));
        placement.ActorId.ShouldBe("operator-a");
        placement.CatalogTourId.ShouldBe(tour.Id);
        placement.Sequence.ShouldBe(sequence);
        placement.WorkflowCorrelationId.ShouldBe(workflowId);
        placement.Found.ShouldBeTrue();
        foreach (var trace in rows.Skip(1))
        {
            trace.Access.ShouldBe(nameof(GalleryOperationsAccess.WorkflowTraced));
            trace.ActorId.ShouldBe("operator-b");
            trace.CatalogTourId.ShouldBeNull();
            trace.Sequence.ShouldBeNull();
            trace.WorkflowCorrelationId.ShouldBe(workflowId);
            trace.Found.ShouldBeFalse();
        }
    }
}
