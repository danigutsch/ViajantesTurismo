using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing.Messaging;
using Npgsql;
using SharedKernel.EventSourcing;
using SharedKernel.EventSourcing.Npgsql;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Media;
using ViajantesTurismo.Catalog.Infrastructure.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Verifies durable gallery writes and their replay on the Catalog store.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogGalleryProjectionPostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task A_committed_gallery_write_is_recovered_by_replay_before_public_placement_changes()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var context = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        context.Database.SetConnectionString(database.ConnectionString);
        await context.Database.MigrateAsync(ct);
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        await using var events = new PostgreSqlEventStore(dataSource, CatalogEventSerializer.Create());
        await using var checkpoints = new PostgreSqlProjectionCheckpointStore(dataSource);

        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes", "Andes", Guid.CreateVersion7());
        tour.ChangePresentation(tour.Title, tour.Slug, "Ride the Andes.", "", "", "", "").IsSuccess.ShouldBeTrue();
        tour.Publish().IsSuccess.ShouldBeTrue();
        var stream = CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId);
        await events.Append(stream, ExpectedStreamRevision.NoStream, tour.GetUncommittedEvents(), ct);
        var store = new EfCatalogTourReadModelStore(context);
        var projection = new CatalogTourReadModelProjection(store);
        var initial = new ProjectionRunner(events, checkpoints, [projection], CatalogProjectionRunnerOptions.Instance);
        var initializedCount = await initial.Project(ct);
        initializedCount.ShouldBe(3);
        var seeded = await store.GetTour(tour.Id, ct);
        var images = new EfPublicMediaImageStore(context);
        var first = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "first.jpg", "first-640.jpg", "sha256:first", "First");
        var second = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "second.jpg", "second-640.jpg", "sha256:second", "Second");
        await images.Upsert(first, GalleryEditPermit.Unrestricted, ct);
        await images.Upsert(second, GalleryEditPermit.Unrestricted, ct);
        var writer = new CatalogTourPresentationService(
            events, store, projection, images,
            new EfCatalogGalleryPlacementIntentStore(context, new CapturingIntegrationEventOutbox(), TimeProvider.System));
        await context.Database.ExecuteSqlRawAsync(
            """ALTER TABLE "CatalogTourReadModels" ADD CONSTRAINT "TestRejectGallery" CHECK (cardinality("GalleryPhotoIds") = 0)""", ct);

        // Act
        var denied = await writer.QueueGallery(tour.Id, [second.Id], second.Id, 3, 0, canPublish: false, ct);
        var outsideInventory = await writer.QueueGallery(tour.Id, [Guid.CreateVersion7()], null, 3, 0, canPublish: true, ct);
        var queued = await writer.QueueGallery(tour.Id, [second.Id], second.Id, 3, 0, canPublish: true, ct);
        Func<Task> apply = async () => await writer.ApplyGalleryIntents(tour.Id, queued.Value, ct);
        await apply.ShouldThrow<CatalogTourProjectionPendingException>();
        var nextBeforeReplay = await writer.QueueGallery(tour.Id, [first.Id], first.Id, 4, queued.Value, canPublish: true, ct);
        var committed = await events.Load(stream, afterRevision: StreamRevision.From(3), ct);
        var afterFailure = await store.GetTour(tour.Id, ct);
        var beforeReplay = await new EfCatalogGalleryReadStore(context)
            .GetAlbum(tour.Slug, PublicContentCultures.EnglishUnitedStates, null, ct);

        await using var recoveredContext = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        recoveredContext.Database.SetConnectionString(database.ConnectionString);
        await recoveredContext.Database.ExecuteSqlRawAsync("""ALTER TABLE "CatalogTourReadModels" DROP CONSTRAINT "TestRejectGallery" """, ct);
        var recoveredStore = new EfCatalogTourReadModelStore(recoveredContext);
        var recoveredProjection = new CatalogTourReadModelProjection(recoveredStore);
        var recovery = new ProjectionRunner(events, checkpoints, [recoveredProjection], CatalogProjectionRunnerOptions.Instance);
        var recoveredCount = await recovery.Project(ct);
        var repeatedCount = await recovery.Project(ct);
        var recovered = await recoveredStore.GetTour(tour.Id, ct);
        var recoveredWriter = new CatalogTourPresentationService(
            events, recoveredStore, recoveredProjection, new EfPublicMediaImageStore(recoveredContext),
            new EfCatalogGalleryPlacementIntentStore(recoveredContext, new CapturingIntegrationEventOutbox(), TimeProvider.System));
        await recoveredWriter.ApplyGalleryIntents(tour.Id, queued.Value, ct);
        var nextAfterReplay = await recoveredWriter.QueueGallery(tour.Id, [first.Id], first.Id, 4, queued.Value, canPublish: true, ct);
        Func<Task> oldRevision = async () => await recoveredWriter.QueueGallery(tour.Id, [first.Id], first.Id, 3, queued.Value, canPublish: true, ct);
        await oldRevision.ShouldThrow<ExpectedStreamRevisionConflictException>();
        var afterRetry = await events.Load(stream, afterRevision: StreamRevision.From(3), ct);
        var appliedAlbum = await new EfCatalogGalleryReadStore(recoveredContext)
            .GetAlbum(tour.Slug, PublicContentCultures.EnglishUnitedStates, null, ct);

        // Assert
        seeded.ShouldNotBeNull().GalleryPhotoIds.ShouldBeEmpty();
        denied.IsFailure.ShouldBeTrue();
        outsideInventory.IsFailure.ShouldBeTrue();
        var galleryEvent = committed.ShouldHaveSingleItem();
        var placement = galleryEvent.Data.ShouldBeOfType<CatalogTourGalleryChanged>();
        placement.PhotoIds.ShouldBe([second.Id]);
        afterFailure.ShouldNotBeNull().StreamVersion.ShouldBe(3);
        afterFailure.GalleryPhotoIds.ShouldBeEmpty();
        recoveredCount.ShouldBe(1);
        repeatedCount.ShouldBe(0);
        nextBeforeReplay.Status.ShouldBe(ResultStatus.Conflict);
        nextAfterReplay.Value.ShouldBe(2);
        afterRetry.ShouldHaveSingleItem().EventId.ShouldBe(galleryEvent.EventId);
        var row = recovered.ShouldNotBeNull();
        row.StreamVersion.ShouldBe(4);
        row.GalleryPosition.ShouldBe(galleryEvent.Position);
        row.GalleryPhotoIds.ShouldNotBeNull().ShouldBe([second.Id]);
        row.GalleryCoverId.ShouldBe(second.Id);
        row.IsPubliclyVisible.ShouldBeTrue();
        beforeReplay.ShouldBeNull();
        var appliedPhoto = appliedAlbum.ShouldNotBeNull().Photos.ShouldHaveSingleItem();
        appliedPhoto.Id.ShouldBe(second.Id);
        appliedPhoto.IsCover.ShouldBeTrue();
    }
}
