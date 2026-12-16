using SharedKernel.Testing.MalwareScanning;
using SharedKernel.EventSourcing;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>Verifies the guards of Catalog application services against invalid settings, vanished records and malformed uploads.</summary>
public sealed class CatalogApplicationGuardTests
{
    [Fact]
    public async Task Empty_upload_with_a_declared_length_reports_both_length_problems()
    {
        // Arrange
        var scanner = TestMalwareScanner.Clean();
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
        scanner.CallCount.ShouldBe(0);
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
        var handler = new AdminTourCreatedIntegrationHandler(eventStore);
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
}
