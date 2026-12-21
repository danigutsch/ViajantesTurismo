using SharedKernel.DocumentWorkflow;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class RegenerateDocumentDraftCommandHandlerTests
{
    [Fact]
    public async Task Handle_rejects_an_uninitialized_idempotency_key_before_any_work()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        scenario.Idempotency = DocumentIdempotencyTestData.Over(new UnusedIdempotencyStore());
        var auditCommand = new RegenerateDocumentDraftCommand(Guid.CreateVersion7(), string.Empty, string.Empty, DocumentAuditTestData.CreateContext(), default);

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Idempotency-Key is required.");
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        scenario.Store.ShouldHaveSavedNothing();
    }

    [Fact]
    public async Task Handle_returns_conflict_for_an_active_regeneration_key_before_mutable_document_validation()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var sourceDocumentId = Guid.CreateVersion7();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.regenerate-draft:{sourceDocumentId:N}");
        scenario.Idempotency = DocumentIdempotencyTestData.CreateStarted(idempotencyScope, DocumentCommandIdempotency.DigestKey(idempotencyKey));
        var auditCommand = new RegenerateDocumentDraftCommand(
            sourceDocumentId,
            DocumentTemplates.TourServiceContractId,
            "2",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            "Another request with this idempotency key is still in progress; retry later.");
        scenario.Store.ShouldHaveSavedNothing();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(sourceDocumentId);
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
    }

    [Fact]
    public async Task Handle_replays_completed_regeneration_before_mutable_document_validation()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var sourceDocumentId = Guid.CreateVersion7();
        var replacementDocumentId = Guid.CreateVersion7();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.regenerate-draft:{sourceDocumentId:N}");
        scenario.Idempotency = DocumentIdempotencyTestData.CreateCompleted(
                idempotencyScope,
                DocumentCommandIdempotency.DigestKey(idempotencyKey),
                replacementDocumentId,
                DocumentCommandIdempotency.CreateRequestFingerprint(DocumentTemplates.TourServiceContractId, "2"));
        var auditCommand = new RegenerateDocumentDraftCommand(
            sourceDocumentId,
            DocumentTemplates.TourServiceContractId,
            "2",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(replacementDocumentId);
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task Handle_replays_matching_input_and_rejects_conflicting_input_for_a_completed_key()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        var idempotencyStore = new CapturingNewIdempotencyStore();
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentAuditTestData.CreateContext();
        scenario.Booking = DtoBuilders.BuildBookingDto(
            id: document.BookingId,
            tourId: scenario.TourId,
            customerName: "Synthetic Traveler",
            status: BookingStatusDto.Confirmed);
        scenario.Tour = DtoBuilders.BuildTourDto(
            id: scenario.TourId,
            identifier: "synthetic-regeneration-input",
            name: "Synthetic regeneration input");
        scenario.Idempotency = DocumentIdempotencyTestData.Over(idempotencyStore);

        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "3", auditContext, key);

        // Act
        var first = await scenario.RegenerateHandler.Handle(
            new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, key),
            CancellationToken.None);
        var replay = await scenario.RegenerateHandler.Handle(
            new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, key),
            CancellationToken.None);
        var conflicting = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        replay.IsSuccess.ShouldBeTrue();
        replay.Value.ShouldBe(first.Value);
        conflicting.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Store.LastLoadedDocument.ShouldNotBeNull().Revisions.Count.ShouldBe(2);
        auditCommand.TakeRejectionAudit().ShouldRecordForRevision(DocumentAuditReasonCode.StateConflict, document, revision);
        idempotencyStore.StartedRetentionOwner.ShouldBe(scenario.Store.LastLoadedDocument.ShouldNotBeNull().Id.ToString("N"));
        idempotencyStore.CompletionCount.ShouldBe(1);
        scenario.Store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_defers_one_conflict_audit_when_regeneration_idempotency_ownership_is_lost()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var scope = IdempotencyScope.From($"admin.documents.regenerate-draft:{revision.Id:N}");
        var operation = new IdempotencyOperation(scope, DocumentCommandIdempotency.DigestKey(key));
        var competingEntry = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Started,
            new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero),
            null,
            null);
        var idempotencyStore = new CapturingNewIdempotencyStore(competingEntry);
        scenario.Idempotency = DocumentIdempotencyTestData.Over(idempotencyStore);
        var auditCommand = new RegenerateDocumentDraftCommand(
            revision.Id,
            DocumentTemplates.TourServiceContractId,
            "2",
            DocumentAuditTestData.CreateContext(),
            key);

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Store.LastLoadedDocument.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
        auditCommand.TakeRejectionAudit().ShouldRecordForRevision(DocumentAuditReasonCode.StateConflict, document, revision);
        idempotencyStore.TryStartCallCount.ShouldBe(1);
        scenario.Store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_missing_audit_context_before_adding_a_revision()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", null!, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task Handle_does_not_save_when_current_document_is_missing()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var documentId = Guid.CreateVersion7();
        var auditCommand = new RegenerateDocumentDraftCommand(documentId, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldBeRedactedNotFound();
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatusDto.Confirmed)]
    [InlineData(BookingStatus.Completed, BookingStatusDto.Completed)]
    public async Task Handle_persists_a_replacement_when_booking_is_accepted(
        BookingStatus aggregateStatus,
        BookingStatusDto bookingStatus)
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking(aggregateStatus);
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        scenario.Booking = DtoBuilders.BuildBookingDto(id: scenario.BookingId, tourId: scenario.TourId, status: bookingStatus);

        // Act
        var result = await scenario.RegenerateHandler.Handle(
            new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var replacement = document.Revision(result.Value);
        replacement.ReplacesRevisionId.ShouldBe(revision.Id);
        var facts = document.GetFacts(replacement.Id).ShouldNotBeNull();
        facts.RequiresManualReview.ShouldBeTrue();
        facts.ManualReviewReasons.HasFlag(DocumentManualReviewReasons.TemplateChanged).ShouldBeTrue();
        scenario.Store.ShouldHaveSavedOnce(DocumentLifecycleOperation.Regenerate);
    }

    [Fact]
    public async Task Handle_leaves_the_finalized_source_artifact_and_status_untouched_when_regenerating()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        var now = TimeProvider.System.GetUtcNow();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "finalized-artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var artifactBefore = document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray();
        var finalizedAtBefore = revision.FinalizedAt;

        // Act
        var result = await scenario.RegenerateHandler.Handle(
            new RegenerateDocumentDraftCommand(
                revision.Id,
                DocumentTemplates.TourServiceContractId,
                "2",
                DocumentAuditTestData.CreateContext(),
                IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        document.Revisions.Count.ShouldBe(2);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        revision.FinalizedAt.ShouldBe(finalizedAtBefore);
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray().ShouldBe(artifactBefore);
        var replacement = document.Revision(result.Value);
        replacement.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        document.GetFacts(replacement.Id).ShouldNotBeNull().CopyArtifactContent().ShouldBeNull();
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task Handle_does_not_persist_when_the_tour_aggregate_booking_is_not_accepted(BookingStatus aggregateStatus)
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking(aggregateStatus);
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForRevision(DocumentAuditReasonCode.StateConflict, document, revision);
    }

    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
    [TestScope(TestScope.Component)]
    public async Task Handle_preserves_the_revision_when_the_primary_customer_is_missing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour();
        var booking = await scenario.AddTourWithSingleBooking(tour, persistCustomer: false, ct);
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);
        var tourStore = new FakeTourStore();
        tourStore.Add(tour);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: booking.Id);
        var revision = document.Latest();
        var documentStore = new FakeDocumentStore();
        documentStore.Add(document);
        var idempotencyStore = new CapturingNewIdempotencyStore();
        var handler = new RegenerateDocumentDraftCommandHandler(
            documentStore, scenario.DocumentSources, tourStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Over(idempotencyStore), templates: DocumentTemplateTestData.BumpedRegistry);
        var command = new RegenerateDocumentDraftCommand(
            revision.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var expectedError = CustomerErrors.CustomerNotFound().ErrorDetails;
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedError?.Detail);
        documentStore.LastLoadedDocument.ShouldNotBeNull().Revisions.ShouldHaveSingleItem().Id.ShouldBe(revision.Id);
        idempotencyStore.CompletionCount.ShouldBe(0);
        documentStore.SaveCount.ShouldBe(0);
        command.TakeRejectionAudit().ShouldRecordForRevision(DocumentAuditReasonCode.StateConflict, document, revision);
    }

    [Fact]
    public async Task Handle_does_not_save_when_source_booking_is_missing()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForRevision(DocumentAuditReasonCode.BookingNotFound, document, revision);
    }

    [Fact]
    public async Task Handle_does_not_save_when_no_tour_aggregate_owns_the_source_booking()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        scenario.Booking = DtoBuilders.BuildBookingDto(id: scenario.BookingId, tourId: scenario.TourId, status: BookingStatusDto.Confirmed);
        scenario.Tour = DtoBuilders.BuildTourDto(id: scenario.TourId);
        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForRevision(DocumentAuditReasonCode.BookingNotFound, document, revision);
    }

    [Fact]
    public async Task Handle_does_not_save_when_source_tour_is_missing()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var document = scenario.AddDraftDocument();
        var revision = document.Latest();
        scenario.Booking = DtoBuilders.BuildBookingDto(id: document.BookingId, status: BookingStatusDto.Confirmed);
        scenario.Tour = null;
        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForRevision(DocumentAuditReasonCode.TourNotFound, document, revision);
    }
}
