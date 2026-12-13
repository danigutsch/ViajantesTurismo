using SharedKernel.DocumentWorkflow;
using SharedKernel.Branding;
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
using ViajantesTurismo.Admin.Application.Tests.Unit.Api;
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
        var store = new FakeDocumentStore();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store, new FakeQueryService(null), new FakeTourStore(),
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Over(new UnusedIdempotencyStore()), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(Guid.CreateVersion7(), string.Empty, string.Empty, DocumentAuditTestData.CreateContext(), default);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Idempotency-Key is required.");
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        store.AddedDocuments.ShouldBeEmpty();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_conflict_for_an_active_regeneration_key_before_mutable_document_validation()
    {
        // Arrange
        var sourceDocumentId = Guid.CreateVersion7();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.regenerate-draft:{sourceDocumentId:N}");
        var store = new FakeDocumentStore();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(null),
            new FakeTourStore(),
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            DocumentIdempotencyTestData.CreateStarted(idempotencyScope, DocumentCommandIdempotency.DigestKey(idempotencyKey)), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(
            sourceDocumentId,
            DocumentTemplates.TourServiceContractId,
            "2",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            "Another request with this idempotency key is still in progress; retry later.");
        store.AddedDocuments.ShouldBeEmpty();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(sourceDocumentId);
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_replays_completed_regeneration_before_mutable_document_validation()
    {
        // Arrange
        var sourceDocumentId = Guid.CreateVersion7();
        var replacementDocumentId = Guid.CreateVersion7();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.regenerate-draft:{sourceDocumentId:N}");
        var store = new FakeDocumentStore();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(null),
            new FakeTourStore(),
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            DocumentIdempotencyTestData.CreateCompleted(
                idempotencyScope,
                DocumentCommandIdempotency.DigestKey(idempotencyKey),
                replacementDocumentId,
                DocumentCommandIdempotency.CreateRequestFingerprint(DocumentTemplates.TourServiceContractId, "2")), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(
            sourceDocumentId,
            DocumentTemplates.TourServiceContractId,
            "2",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(replacementDocumentId);
        store.AddedDocuments.ShouldBeEmpty();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_replays_matching_input_and_rejects_conflicting_input_for_a_completed_key()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: tourData.BookingId);
        var revision = document.Latest();
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(
            id: document.BookingId,
            tourId: tourId,
            customerName: "Synthetic Traveler",
            status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(
            id: tourId,
            identifier: "synthetic-regeneration-input",
            name: "Synthetic regeneration input");
        var store = new FakeDocumentStore();
        store.Add(document);
        var idempotencyStore = new CapturingNewIdempotencyStore();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Over(idempotencyStore), templates: DocumentTemplateTestData.BumpedRegistry);
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentAuditTestData.CreateContext();

        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "3", auditContext, key);

        // Act
        var first = await handler.Handle(
            new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, key),
            CancellationToken.None);
        var replay = await handler.Handle(
            new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, key),
            CancellationToken.None);
        var conflicting = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        replay.IsSuccess.ShouldBeTrue();
        replay.Value.ShouldBe(first.Value);
        conflicting.Status.ShouldBe(ResultStatus.Conflict);
        store.LastLoadedDocument.ShouldNotBeNull().Revisions.Count.ShouldBe(2);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
        idempotencyStore.StartedRetentionOwner.ShouldBe(store.LastLoadedDocument.ShouldNotBeNull().Id.ToString("N"));
        idempotencyStore.CompletionCount.ShouldBe(1);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_defers_one_conflict_audit_when_regeneration_idempotency_ownership_is_lost()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: tourData.BookingId);
        var revision = document.Latest();
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(
            id: document.BookingId,
            tourId: tourId,
            status: BookingStatusDto.Confirmed);
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var scope = IdempotencyScope.From($"admin.documents.regenerate-draft:{revision.Id:N}");
        var operation = new IdempotencyOperation(scope, DocumentCommandIdempotency.DigestKey(key));
        var competingEntry = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Started,
            new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero),
            null,
            null);
        var documentStore = new FakeDocumentStore();
        documentStore.Add(document);
        var idempotencyStore = new CapturingNewIdempotencyStore(competingEntry);
        var handler = new RegenerateDocumentDraftCommandHandler(
            documentStore,
            new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourId)),
            tourData.TourStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Over(idempotencyStore), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(
            revision.Id,
            DocumentTemplates.TourServiceContractId,
            "2",
            DocumentAuditTestData.CreateContext(),
            key);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        documentStore.LastLoadedDocument.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
        idempotencyStore.TryStartCallCount.ShouldBe(1);
        documentStore.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_missing_audit_context_before_adding_a_revision()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: tourData.BookingId);
        var revision = document.Latest();
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(
            id: document.BookingId,
            tourId: tourId,
            status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourId)),
            tourData.TourStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", null!, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_does_not_save_when_current_document_is_missing()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();
        var store = new FakeDocumentStore();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(null),
            new FakeTourStore(),
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(documentId, DocumentTemplates.TourServiceContractId, "2", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatusDto.Confirmed)]
    [InlineData(BookingStatus.Completed, BookingStatusDto.Completed)]
    public async Task Handle_persists_a_replacement_when_booking_is_accepted(
        BookingStatus aggregateStatus,
        BookingStatusDto bookingStatus)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(aggregateStatus);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: tourData.BookingId);
        var revision = document.Latest();
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, tourId: tourId, status: bookingStatus);
        var tour = DtoBuilders.BuildTourDto(id: tourId);
        var store = new FakeDocumentStore();
        store.Add(document);
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        // Act
        var result = await handler.Handle(
            new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var replacement = document.Revision(result.Value);
        replacement.ReplacesRevisionId.ShouldBe(revision.Id);
        var facts = document.GetFacts(replacement.Id).ShouldNotBeNull();
        facts.RequiresManualReview.ShouldBeTrue();
        facts.ManualReviewReasons.HasFlag(DocumentManualReviewReasons.TemplateChanged).ShouldBeTrue();
        var auditEvent = store.AuditEntries.ShouldHaveSingleItem();
        auditEvent.Operation.ShouldBe(DocumentLifecycleOperation.Regenerate);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_leaves_the_finalized_source_artifact_and_status_untouched_when_regenerating()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now, bookingId: tourData.BookingId);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "finalized-artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var artifactBefore = document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray();
        var finalizedAtBefore = revision.FinalizedAt;
        var booking = DtoBuilders.BuildBookingDto(
            id: document.BookingId,
            tourId: tourData.TourId,
            status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourData.TourId)),
            tourData.TourStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        // Act
        var result = await handler.Handle(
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
        var tourData = DocumentTourTestData.WithBooking(aggregateStatus);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: tourData.BookingId);
        var revision = document.Latest();
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, tourId: tourId, status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourId);
        var store = new FakeDocumentStore();
        store.Add(document);
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
        store.SaveCount.ShouldBe(0);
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
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
    }

    [Fact]
    public async Task Handle_does_not_save_when_source_booking_is_missing()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(null),
            new FakeTourStore(),
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_does_not_save_when_no_tour_aggregate_owns_the_source_booking()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var tourId = Guid.CreateVersion7();
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, tourId: tourId, status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourId)),
            new FakeTourStore(),
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        store.AddedDocuments.ShouldBeEmpty();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_does_not_save_when_source_tour_is_missing()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: tourData.BookingId);
        var revision = document.Latest();
        var booking = DtoBuilders.BuildBookingDto(id: document.BookingId, status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        store.Add(document);
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new FakeQueryService(booking),
            tourData.TourStore,
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(), templates: DocumentTemplateTestData.BumpedRegistry);

        var auditCommand = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
        store.SaveCount.ShouldBe(0);
    }
}
