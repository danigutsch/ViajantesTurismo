using SharedKernel.EventSourcing;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.IntegrationEvents;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ViajantesTurismo.Catalog.UnitTests.Endpoints;
using ViajantesTurismo.Catalog.UnitTests.Tours;

namespace ViajantesTurismo.Catalog.UnitTests.ApplicationRules;

/// <summary>Verifies the guards of Catalog application services against invalid settings, vanished records and malformed uploads.</summary>
public sealed class CatalogApplicationGuardTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    public void Integration_event_options_require_a_positive_idempotency_lock_duration(int seconds, bool valid)
    {
        // Arrange
        var options = new IntegrationEventOptions { IdempotencyLockDuration = TimeSpan.FromSeconds(seconds) };

        // Act
        var result = new IntegrationEventOptionsValidator().Validate(name: null, options);

        // Assert
        result.Succeeded.ShouldBe(valid);
        result.Failed.ShouldBe(!valid);
    }

    [Fact]
    public async Task Image_processing_stops_when_the_image_is_deleted_while_the_gallery_lock_is_awaited()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var imageId = Guid.CreateVersion7();
        var objects = MediaObjectStoreTestFactory.Create();
        var images = new VanishingPublicMediaImageStore(
            new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(imageId, 1024)));
        var handler = new MediaImageOriginalStoredIntegrationHandler(objects, images, new TestCatalogTourMutationLock());
        var stored = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), imageId, "media/original.jpg", 1);

        // Act
        Func<Task> handle = async () => await handler.Handle(stored, ct);

        // Assert
        var exception = await handle.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldBe("Media image metadata must exist before processing starts.");
        images.Upserts.ShouldBe(0);
        objects.ObjectKeys.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(8)]
    [InlineData(12)]
    public async Task Upload_declared_as_avif_is_refused_before_scanning_when_it_is_too_short_to_hold_a_file_type_box(int length)
    {
        // Arrange
        byte[] box = [0, 0, 0, 12, .. "ftyp"u8, .. "avif"u8];
        var content = box[..length];
        var scanner = new StubMediaUploadScanner(MediaUploadScanResult.Passed);
        var objectStore = MediaObjectStoreTestFactory.Create();
        var intake = IntakeTestSetup.CreateIntake(
            objectStore, new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1)), scanner);

        // Act
        var result = await intake.Accept(IntakeTestSetup.CreateRequest(content, "photo.avif", "image/avif"), TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["Content"]
            .ShouldBe(["File signature does not match the allowed content type."]);
        scanner.ScanCount.ShouldBe(0);
        objectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Empty_upload_with_a_declared_length_reports_both_length_problems()
    {
        // Arrange
        var scanner = new StubMediaUploadScanner(MediaUploadScanResult.Passed);
        var objectStore = MediaObjectStoreTestFactory.Create();
        var intake = IntakeTestSetup.CreateIntake(
            objectStore, new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1)), scanner);
        var request = IntakeTestSetup.CreateRequest([], "photo.jpg", "image/jpeg") with
        {
            Length = 3
        };

        // Act
        var result = await intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var lengthErrors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["Length"];
        lengthErrors.Count.ShouldBe(2);
        lengthErrors[1].ShouldBe("Upload length must match the received content length.");
        scanner.ScanCount.ShouldBe(0);
    }

    [Fact]
    public async Task Orphan_delete_failures_are_reported_when_the_service_has_no_logger()
    {
        // Arrange
        const string objectKey = "media/orphan.jpg";
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed(objectKey, [2], "image/jpeg");
        objectStore.FailNext(ObjectStoreOperation.Delete, new IOException("Delete failed."), objectKey);
        var service = new MediaObjectReconciliationService(
            objectStore, new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024)));

        // Act
        var report = await service.Reconcile(deleteOrphans: true, TestContext.Current.CancellationToken);

        // Assert
        report.FailedDeleteObjectKeys.ShouldHaveSingleItem().ShouldBe(objectKey);
        report.DeletedOrphanObjectKeys.ShouldBeEmpty();
        objectStore.ObjectKeys.ShouldContain(objectKey);
    }

    [Fact]
    public async Task A_second_create_event_for_a_tour_that_another_event_already_created_surfaces_the_stream_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var eventStore = new TestEventStore();
        var handler = new AdminTourCreatedIntegrationHandler(eventStore, new TestCatalogTourSlugLock());
        var adminTourId = Guid.CreateVersion7();
        var first = new AdminTourCreatedIntegrationEvent(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), adminTourId, "andes-2026", "Andes 2026");
        var second = first with
        {
            EventId = Guid.CreateVersion7()
        };
        await handler.Handle(first, ct);

        // Act
        Func<Task> handle = async () => await handler.Handle(second, ct);
        var stream = await eventStore.Load(CatalogTourStreamIds.FromAdminTourId(adminTourId), afterRevision: null, ct);

        // Assert
        await handle.ShouldThrow<ExpectedStreamRevisionConflictException>();
        stream.ShouldHaveSingleItem().Data.ShouldBeOfType<CatalogTourDraftCreated>().SourceEventId.ShouldBe(first.EventId);
    }

    [Fact]
    public async Task A_new_tour_whose_identifier_and_fallback_slugs_both_belong_to_other_tours_is_refused_as_a_slug_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var eventStore = new TestEventStore();
        var slugLock = new SlugTakingCatalogTourSlugLock(eventStore);
        var handler = new AdminTourCreatedIntegrationHandler(eventStore, slugLock);
        var adminTourId = Guid.CreateVersion7();
        var created = new AdminTourCreatedIntegrationEvent(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), adminTourId, "andes-2026", "Andes 2026");

        // Act
        Func<Task> handle = async () => await handler.Handle(created, ct);

        // Assert
        await handle.ShouldThrow<CatalogTourSlugConflictException>();
        var stream = await eventStore.Load(CatalogTourStreamIds.FromAdminTourId(adminTourId), afterRevision: null, ct);
        stream.ShouldBeEmpty();
        slugLock.RequestedSlugs.Count.ShouldBe(2);
        slugLock.RequestedSlugs[0].ShouldBe("andes-2026");
        slugLock.RequestedSlugs[1].ShouldStartWith("tour-", StringComparison.Ordinal);
    }
}
