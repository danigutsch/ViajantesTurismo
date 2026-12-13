using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Api;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentHandlerRaceTests
{
    [Fact]
    public async Task Download_is_unavailable_when_the_sealed_content_is_missing_for_a_finalized_document()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        document.Finalize("artifact"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        var lineages = new FakeDocumentStore();
        lineages.Documents.Add(document.Id, document);
        var store = new ArtifactlessDocumentStore(lineages);
        var handler = new GetFinalizedDocumentArtifactHandler(store);

        // Act
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(document.Id), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentErrors.FinalizedArtifactNotAvailable().ConvertError<FinalizedDocumentArtifact>());
        store.ContentReadCount.ShouldBe(1);
    }

    [Fact]
    public async Task Regenerating_a_revision_that_was_already_replaced_is_rejected_and_adds_no_third_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var store = new FakeDocumentStore();
        store.Add(DocumentLineageTestData.Create(tourData.BookingId));
        var document = store.AddedDocuments.ShouldHaveSingleItem();
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var sources = new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourData.TourId));
        var branding = DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings());
        var firstHandler = new RegenerateDocumentDraftCommandHandler(
            store, sources, tourData.TourStore, branding, TimeProvider.System,
            DocumentIdempotencyTestData.Create(new FakeUnitOfWork()), templates: DocumentTemplateTestData.BumpedRegistry);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store, sources, tourData.TourStore, branding, TimeProvider.System,
            DocumentIdempotencyTestData.Create(new FakeUnitOfWork()), templates: DocumentTemplateTestData.BumpedRegistry);
        var first = await firstHandler.Handle(
            new RegenerateDocumentDraftCommand(document.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), ct);
        var again = new RegenerateDocumentDraftCommand(document.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(again, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        result.ShouldBe(DocumentErrors.RevisionAlreadyReplaced().ConvertError<Guid>());
        var rejection = again.TakeRejectionAudit().ShouldNotBeNull();
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        rejection.DocumentId.ShouldBe(document.Id);
        store.AddedLineages.ShouldHaveSingleItem().Revisions.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Regenerating_a_booking_document_without_a_branding_projection_is_unavailable_and_keeps_the_revision()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var document = DocumentDraftTestData.Create(TimeProvider.System.GetUtcNow().UtcDateTime, bookingId: tourData.BookingId);
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourData.TourId)),
            tourData.TourStore,
            DocumentBrandingTestData.Projection(null),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork), templates: DocumentTemplateTestData.BumpedRegistry);
        var command = new RegenerateDocumentDraftCommand(document.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.BrandingUnavailable);
        store.LastLoadedLineage.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
