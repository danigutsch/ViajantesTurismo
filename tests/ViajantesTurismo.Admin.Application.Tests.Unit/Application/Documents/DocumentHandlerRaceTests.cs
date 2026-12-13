using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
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
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var documents = new FakeDocumentStore();
        documents.Add(document);
        var store = new ArtifactlessDocumentStore(documents);
        var handler = new GetFinalizedDocumentArtifactHandler(store);

        // Act
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(revision.Id), TestContext.Current.CancellationToken);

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
        var document = TravelDocumentBuilder.Create(tourData.BookingId);
        var replaced = document.Latest();
        store.Add(document);
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var sources = new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourData.TourId));
        var branding = DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings());
        var firstHandler = new RegenerateDocumentDraftCommandHandler(
            store, sources, tourData.TourStore, branding, TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store, sources, tourData.TourStore, branding, TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);
        var first = await firstHandler.Handle(
            new RegenerateDocumentDraftCommand(replaced.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), ct);
        var again = new RegenerateDocumentDraftCommand(replaced.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(again, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Conflict);
        var rejection = again.TakeRejectionAudit().ShouldNotBeNull();
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        rejection.DocumentId.ShouldBe(replaced.Id);
        document.Lineage.Revisions.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Regenerating_a_booking_document_without_a_branding_projection_is_unavailable_and_keeps_the_revision()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: tourData.BookingId);
        var revision = document.Latest();
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourData.TourId)),
            tourData.TourStore,
            DocumentBrandingTestData.Projection(null),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);
        var command = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.BrandingUnavailable);
        store.LastLoadedDocument.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
        store.SaveCount.ShouldBe(0);
    }
}
