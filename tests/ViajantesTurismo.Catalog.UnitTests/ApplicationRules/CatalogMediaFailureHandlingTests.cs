using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.UnitTests.ApplicationRules;

/// <summary>Verifies that media services give up cleanly when a dependency fails or the caller cancels.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class CatalogMediaFailureHandlingTests
{
    [Fact]
    public async Task Gallery_lease_is_released_when_the_tour_stream_cannot_be_read()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var readModel = new TestCatalogTourReadModelStore();
        var tour = new CatalogTourDraftReadModel(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "TOUR-ANDES", "Andes", "andes", false, 1, TimeProvider.System.GetUtcNow());
        await readModel.UpsertDraft(tour, ct);
        var guard = new CatalogGalleryMutationGuard(new TestCatalogTourMutationLock(), readModel, new FailingLoadEventStore());

        // Act
        Func<Task> acquire = async () => _ = await guard.Acquire([tour.CatalogTourId], canPublish: false, ct);

        // Assert
        await acquire.ShouldThrow<IOException>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var retry = await guard.Acquire([tour.CatalogTourId], canPublish: true, timeout.Token);
        await using var lease = retry.Value;
        retry.Status.ShouldBe(ResultStatus.Ok);
    }

    [Fact]
    public async Task Reconciliation_stops_instead_of_reporting_a_failed_delete_when_the_caller_cancels()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed(image.SourceObjectKey, [1], "image/png");
        objectStore.Seed("media/orphan.jpg", [2], "image/jpeg");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var service = new MediaObjectReconciliationService(
            objectStore, new InMemoryPublicMediaImageStore(image), new CancellingTimeProvider(cancellation));

        // Act
        Func<Task> reconcile = async () => _ = await service.Reconcile(deleteOrphans: true, cancellation.Token);

        // Assert
        await reconcile.ShouldThrow<TaskCanceledException>();
        var orphanStillStored = await objectStore.Exists("media/orphan.jpg", TestContext.Current.CancellationToken);
        orphanStillStored.ShouldBeTrue();
    }
}
