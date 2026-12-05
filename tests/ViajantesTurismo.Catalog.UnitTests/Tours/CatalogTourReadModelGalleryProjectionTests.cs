using SharedKernel.EventSourcing;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.UnitTests.Tours;

/// <summary>Verifies how gallery snapshots, legacy bootstraps and rejected intents reach the tour read model.</summary>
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

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 1)]
    public async Task A_legacy_bootstrap_resumes_the_journal_only_for_a_positive_watermark(long throughSequence, int expectedResumptions)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var store = new EfCatalogTourReadModelStore(context);
        var journal = new RecordingCatalogGalleryPlacementIntentStore();
        var projection = new CatalogTourReadModelProjection(store, journal);
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), "andes", "Andes", Guid.CreateVersion7());
        var draft = tour.GetUncommittedEvents().ShouldHaveSingleItem().ShouldBeOfType<CatalogTourDraftCreated>();
        await store.UpsertDraft(CatalogTourDraftReadModel.FromDraftCreated(draft, 3, TimeProvider.System.GetUtcNow()), ct);
        var bootstrap = new CatalogTourGalleryChanged(tour.Id, [], null, legacyBootstrapThroughSequence: throughSequence);
        var eventId = Guid.CreateVersion7();
        var envelope = new EventEnvelope(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), 7, StreamRevision.From(2),
            eventId, "catalog.tours.gallery-changed.v1", bootstrap, TimeProvider.System.GetUtcNow());

        // Act
        await projection.Apply(envelope, ct);

        // Assert
        journal.Resumptions.Count.ShouldBe(expectedResumptions);
        if (expectedResumptions == 1)
        {
            journal.Resumptions[0].ShouldBe((tour.Id, throughSequence, eventId));
        }
    }

    [Fact]
    public async Task A_legacy_bootstrap_with_a_positive_watermark_needs_the_gallery_journal()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = CatalogDbContextTestFactory.Create();
        var store = new EfCatalogTourReadModelStore(context);
        var projection = new CatalogTourReadModelProjection(store);
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), "andes", "Andes", Guid.CreateVersion7());
        var draft = tour.GetUncommittedEvents().ShouldHaveSingleItem().ShouldBeOfType<CatalogTourDraftCreated>();
        await store.UpsertDraft(CatalogTourDraftReadModel.FromDraftCreated(draft, 3, TimeProvider.System.GetUtcNow()), ct);
        var bootstrap = new CatalogTourGalleryChanged(tour.Id, [], null, legacyBootstrapThroughSequence: 5);
        var envelope = new EventEnvelope(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), 7, StreamRevision.From(2),
            Guid.CreateVersion7(), "catalog.tours.gallery-changed.v1", bootstrap, TimeProvider.System.GetUtcNow());
        Func<Task> apply = async () => await projection.Apply(envelope, ct);

        // Act
        var exception = await apply.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The Catalog gallery journal is missing.");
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
