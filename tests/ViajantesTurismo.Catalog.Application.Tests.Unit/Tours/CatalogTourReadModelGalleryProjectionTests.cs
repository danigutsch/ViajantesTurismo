using SharedKernel.EventSourcing;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies how gallery snapshots and rejected intents reach the tour read model.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourReadModelGalleryProjectionTests
{
    [Fact]
    public async Task A_gallery_event_needs_the_projected_draft()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var projection = new CatalogTourReadModelProjection(new EfCatalogTourReadModelStore(context));
        var changed = new CatalogTourGalleryChanged(Guid.CreateVersion7(), [], null);
        var envelope = new EventEnvelope(CatalogTourStreamIds.FromAdminTourId(Guid.CreateVersion7()), 7, StreamRevision.From(2),
            Guid.CreateVersion7(), "catalog.tours.gallery-changed.v1", changed, TimeProvider.System.GetUtcNow());
        Func<Task> apply = async () => await projection.Apply(envelope, ct);

        // Act
        var exception = await apply.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The Catalog tour draft must be projected before its gallery.");
    }

    [Fact]
    public async Task A_rejected_intent_advances_the_revision_of_the_projected_draft()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var store = new RecordingCatalogTourReadModelStore();
        var projection = new CatalogTourReadModelProjection(store);
        var catalogTourId = Guid.CreateVersion7();
        var rejected = new CatalogTourGalleryIntentRejected(catalogTourId, Guid.CreateVersion7(), 1);
        var envelope = new EventEnvelope(CatalogTourStreamIds.FromAdminTourId(Guid.CreateVersion7()), 8, StreamRevision.From(4),
            Guid.CreateVersion7(), "catalog.tours.gallery-intent-rejected.v1", rejected, TimeProvider.System.GetUtcNow());

        // Act
        await projection.Apply(envelope, ct);

        // Assert
        store.StreamVersionAdvances.ShouldHaveSingleItem().ShouldBe((catalogTourId, 4L));
    }

    [Fact]
    public async Task A_rejected_intent_needs_the_projected_draft()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var projection = new CatalogTourReadModelProjection(new RecordingCatalogTourReadModelStore { TourIsProjected = false });
        var rejected = new CatalogTourGalleryIntentRejected(Guid.CreateVersion7(), Guid.CreateVersion7(), 1);
        var envelope = new EventEnvelope(CatalogTourStreamIds.FromAdminTourId(Guid.CreateVersion7()), 8, StreamRevision.From(4),
            Guid.CreateVersion7(), "catalog.tours.gallery-intent-rejected.v1", rejected, TimeProvider.System.GetUtcNow());
        Func<Task> apply = async () => await projection.Apply(envelope, ct);

        // Act
        var exception = await apply.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The Catalog tour draft must be projected before its placement outcome.");
    }
}
