using ViajantesTurismo.Admin.Application.Idempotency;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using SharedKernel.Branding;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Api;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class GenerateContractDraftCommandHandlerTests
{
    [Fact]
    public async Task Handle_rejects_an_uninitialized_idempotency_key_before_any_work()
    {
        // Arrange
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(null), new FakeTourStore(), store,
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            new DocumentCommandIdempotency(new UnusedIdempotencyStore(), unitOfWork, TimeProvider.System));

        var auditCommand = new GenerateContractDraftCommand(Guid.CreateVersion7(), string.Empty, string.Empty, DocumentAuditTestData.CreateContext(), default);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Idempotency-Key is required.");
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        store.AddedDocuments.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_conflict_for_an_active_generation_key_before_mutable_booking_validation()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{bookingId:N}");
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(null),
            new FakeTourStore(),
            store,
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            DocumentIdempotencyTestData.CreateStarted(idempotencyScope, DocumentCommandIdempotency.DigestKey(idempotencyKey), unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(
            bookingId,
            DocumentTemplates.TourServiceContractId,
            "1",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            "A document revision already exists for this booking. Reload and retry.");
        store.AddedDocuments.ShouldBeEmpty();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentRevision.ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_replays_completed_generation_before_mutable_booking_validation()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var documentId = Guid.CreateVersion7();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{bookingId:N}");
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(null),
            new FakeTourStore(),
            store,
            DocumentBrandingTestData.From(new BrandingSettingsDto()),
            TimeProvider.System,
            DocumentIdempotencyTestData.CreateCompleted(
                idempotencyScope,
                DocumentCommandIdempotency.DigestKey(idempotencyKey),
                documentId,
                ApplicationRequestFingerprint.Create(DocumentTemplates.TourServiceContractId, "1"),
                unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(
            bookingId,
            DocumentTemplates.TourServiceContractId,
            "1",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(documentId);
        store.AddedDocuments.ShouldBeEmpty();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_a_completed_idempotency_key_reused_with_different_template_input()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var bookingId = tourData.BookingId;
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(
            id: bookingId,
            tourId: tourId,
            customerName: "Synthetic Traveler",
            status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(
            id: tourId,
            identifier: "synthetic-idempotency-input",
            name: "Synthetic idempotency input");
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var idempotencyStore = new CapturingNewIdempotencyStore(unitOfWork);
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            new DocumentCommandIdempotency(idempotencyStore, unitOfWork, TimeProvider.System));
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentAuditTestData.CreateContext();

        var auditCommand = new GenerateContractDraftCommand(bookingId, DocumentTemplates.TourServiceContractId, "2", auditContext, key);

        // Act
        var first = await handler.Handle(
            new GenerateContractDraftCommand(bookingId, DocumentTemplates.TourServiceContractId, "1", auditContext, key),
            CancellationToken.None);
        var conflicting = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        conflicting.Status.ShouldBe(ResultStatus.Conflict);
        store.AddedLineages.Count.ShouldBe(1);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentRevision.ShouldBeNull();
        idempotencyStore.StartedRetentionOwner.ShouldBe(store.AddedLineages.ShouldHaveSingleItem().Id.ToString("N"));
        idempotencyStore.StageCompletionCallCount.ShouldBe(1);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_defers_one_metadata_only_conflict_audit_when_idempotency_ownership_is_lost()
    {
        // Arrange
        const string contentMarker = "SYNTHETIC_DOCUMENT_CONTENT_512A";
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var bookingId = tourData.BookingId;
        var tourId = tourData.TourId;
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var scope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{bookingId:N}");
        var operation = new IdempotencyOperation(scope, key);
        var competingEntry = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Started,
            new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero),
            null,
            null);
        var booking = DtoBuilders.BuildBookingDto(
            id: bookingId,
            tourId: tourId,
            customerName: contentMarker,
            status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourId, name: contentMarker);
        var documentStore = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var idempotencyStore = new CapturingNewIdempotencyStore(unitOfWork, competingEntry);
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            documentStore,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            new DocumentCommandIdempotency(idempotencyStore, unitOfWork, TimeProvider.System));

        var auditCommand = new GenerateContractDraftCommand(bookingId, DocumentAuditTestData.CreateContext(), key);

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        documentStore.AddedDocuments.ShouldBeEmpty();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        var auditJson = JsonSerializer.Serialize(audit);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentRevision.ShouldBeNull();
        auditJson.ShouldNotContain(contentMarker, StringComparison.Ordinal);
        idempotencyStore.TryStartCallCount.ShouldBe(1);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_missing_audit_context_before_adding_a_draft()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, tourId: tourId, status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourId);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(booking.Id, DocumentTemplates.TourServiceContractId, "1", null!, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatusDto.Confirmed, "Beatriz")]
    [InlineData(BookingStatus.Completed, BookingStatusDto.Completed, null)]
    public async Task Handle_persists_a_classified_draft_when_booking_is_accepted(
        BookingStatus aggregateStatus,
        BookingStatusDto bookingStatus,
        string? companionName)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(aggregateStatus);
        var bookingId = tourData.BookingId;
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(
            id: bookingId,
            tourId: tourId,
            customerName: "Ada",
            companionId: companionName is null ? null : Guid.CreateVersion7(),
            companionName: companionName,
            status: bookingStatus);
        var tour = DtoBuilders.BuildTourDto(id: tourId, name: "Andes", includedServices: ["Guide", "Breakfast"]);
        var queryService = new FakeQueryService(booking, tour);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var branding = new BrandingSettingsDto { BrandName = "Viajantes", PrimaryColor = "#102030", AccentColor = "#405060", BackgroundColor = "#fdfdfd", TextColor = "#111111", HeadingFontFamily = "Montserrat", BodyFontFamily = "Inter" };
        var handler = new GenerateContractDraftCommandHandler(queryService, tourData.TourStore, store, DocumentBrandingTestData.From(branding), TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork));

        // Act
        var result = await handler.Handle(new GenerateContractDraftCommand(bookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = store.AddedDocuments.ShouldHaveSingleItem();
        var customer = draft.Fields.ShouldHaveSingleItem(field => field.FieldId == "primary-traveler-name");
        customer.Value.ShouldBe("Ada");
        customer.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.PersonalData);
        customer.IsEditable.ShouldBeFalse();
        if (companionName is null)
        {
            draft.Fields.ShouldNotContain(field => field.FieldId.StartsWith("companion", StringComparison.Ordinal));
        }
        else
        {
            var companion = draft.Fields.ShouldHaveSingleItem(field => field.FieldId == "companion-traveler-1-name");
            companion.Value.ShouldBe(companionName);
            companion.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.PersonalData);
            companion.IsEditable.ShouldBeFalse();
        }
        var tourName = draft.Fields.ShouldHaveSingleItem(field => field.FieldId == "tour-name");
        tourName.Value.ShouldBe("Andes");
        tourName.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.Public);
        tourName.IsEditable.ShouldBeFalse();
        var services = draft.Fields.ShouldHaveSingleItem(field => field.FieldId == "included-services");
        services.Value.ShouldBe("Guide, Breakfast");
        var greeting = draft.Fields.ShouldHaveSingleItem(field => field.FieldId == "greeting");
        greeting.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.PersonalData);
        greeting.IsEditable.ShouldBeTrue();
        draft.BrandingPrimaryColor.ShouldBe("#102030");
        draft.BrandingAccentColor.ShouldBe("#405060");
        draft.BrandingBackgroundColor.ShouldBe("#fdfdfd");
        draft.BrandingTextColor.ShouldBe("#111111");
        draft.BrandingHeadingFontFamily.ShouldBe("Montserrat");
        draft.BrandingBodyFontFamily.ShouldBe("Inter");
        draft.BrandingFooterText.ShouldBe("Viajantes");
        var lineage = store.AddedLineages.ShouldHaveSingleItem();
        var auditEvent = lineage.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<DocumentLifecycleAuditDomainEvent>();
        auditEvent.Operation.ShouldBe(DocumentAuditOperation.Generate);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task Handle_does_not_persist_when_the_tour_aggregate_booking_is_not_accepted(BookingStatus aggregateStatus)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(aggregateStatus);
        var tourId = tourData.TourId;
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, tourId: tourId, status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourId);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(booking.Id, DocumentTemplates.TourServiceContractId, "1", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBe(booking.Id);
        audit.DocumentRevision.ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(new FakeQueryService(null), new FakeTourStore(), store, DocumentBrandingTestData.From(new BrandingSettingsDto()), TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(bookingId, DocumentTemplates.TourServiceContractId, "1", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentRevision.ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
    [TestScope(TestScope.Component)]
    public async Task Handle_rejects_a_missing_primary_customer_before_claiming_or_saving()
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
        var documentStore = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var idempotencyStore = new CapturingNewIdempotencyStore(unitOfWork);
        var handler = new GenerateContractDraftCommandHandler(
            scenario.DocumentSources,
            tourStore,
            documentStore,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            new DocumentCommandIdempotency(idempotencyStore, unitOfWork, TimeProvider.System));
        var command = new GenerateContractDraftCommand(
            booking.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(CustomerErrors.CustomerNotFound().ErrorDetails?.Detail);
        documentStore.AddedLineages.ShouldBeEmpty();
        idempotencyStore.TryStartCallCount.ShouldBe(0);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.BookingId.ShouldBe(booking.Id);
        audit.DocumentId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_no_tour_aggregate_owns_the_booking()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var booking = DtoBuilders.BuildBookingDto(tourId: tourId, status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, DtoBuilders.BuildTourDto(id: tourId)),
            new FakeTourStore(),
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(booking.Id, DocumentTemplates.TourServiceContractId, "1", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        store.AddedDocuments.ShouldBeEmpty();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
        audit.BookingId.ShouldBe(booking.Id);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_fails_closed_without_a_partial_draft_when_the_branding_projection_is_unavailable()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.Projection(null),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(booking.Id, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        store.AddedDocuments.ShouldBeEmpty();
        store.AddedLineages.ShouldBeEmpty();
        auditCommand.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.BrandingUnavailable);
    }

    [Theory]
    [InlineData('é', false)]
    [InlineData('&', true)]
    public async Task Handle_rejects_included_services_too_large_to_fit_in_a_finalized_artifact(char textCharacter, bool fitsBeforeHtmlEncoding)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var serviceText = new string(textCharacter, AdminDomainLimits.MaxServiceDescriptionLength - 4);
        var sizingText = fitsBeforeHtmlEncoding ? WebUtility.HtmlEncode(serviceText) : serviceText;
        var serviceCount = DocumentLimits.MaxFinalizedArtifactBytes / Encoding.UTF8.GetByteCount(sizingText) + 1;
        var includedServices = Enumerable.Range(0, serviceCount)
            .Select(number => number.ToString("D4", CultureInfo.InvariantCulture) + serviceText)
            .ToArray();
        var loadedTour = await tourData.TourStore.GetById(tourData.TourId, ct);
        var sourceTour = loadedTour.ShouldNotBeNull();
        sourceTour.UpdateIncludedServices(includedServices);
        var normalizedServices = sourceTour.IncludedServices.ToArray();
        var serviceListText = string.Join(", ", normalizedServices);
        var rawBytes = Encoding.UTF8.GetByteCount(serviceListText);
        var rawFits = rawBytes <= DocumentLimits.MaxFinalizedArtifactBytes;
        var encodedBytes = Encoding.UTF8.GetByteCount(WebUtility.HtmlEncode(serviceListText));
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId, includedServices: normalizedServices);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));

        var command = new GenerateContractDraftCommand(
            booking.Id,
            DocumentTemplates.TourServiceContractId,
            DocumentTemplates.TourServiceContractVersion,
            DocumentAuditTestData.CreateContext(),
            IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        rawFits.ShouldBe(fitsBeforeHtmlEncoding);
        encodedBytes.ShouldBeGreaterThan(DocumentLimits.MaxFinalizedArtifactBytes);
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.ArtifactContentTooLarge().ErrorDetails?.Detail);
        store.AddedLineages.ShouldBeEmpty();
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
    }

    [Fact]
    public async Task Handle_records_the_projection_source_revision_with_the_branding_snapshot()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var settings = DocumentDraftTestData.CreateBrandingSettings();
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.Projection(DocumentBrandingTestData.ProjectionMatching(settings, 12)),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));

        // Act
        var result = await handler.Handle(
            new GenerateContractDraftCommand(booking.Id, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = store.AddedDocuments.ShouldHaveSingleItem();
        draft.BrandingSourceRevision.ShouldBe(12);
        draft.BrandingName.ShouldBe(settings.BrandName);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_tour_is_missing()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, status: BookingStatusDto.Confirmed);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));

        var auditCommand = new GenerateContractDraftCommand(booking.Id, DocumentTemplates.TourServiceContractId, "1", auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(auditCommand, CancellationToken.None);
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.AddedDocuments.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBe(booking.Id);
        audit.DocumentRevision.ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_omits_unsafe_branding_logo_URI_from_snapshot()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var bookingId = tourData.BookingId;
        var tourId = tourData.TourId;
        var queryService = new FakeQueryService(
            new GetBookingDto { Id = bookingId, TourId = tourId, TourIdentifier = "andes", TourName = "Andes", CustomerId = Guid.CreateVersion7(), CustomerName = "Ada", RoomType = RoomTypeDto.DoubleOccupancy, PrincipalBikeType = BikeTypeDto.Regular, BookingDate = TimeProvider.System.GetUtcNow().UtcDateTime, Status = BookingStatusDto.Confirmed, PaymentStatus = default, TotalPrice = 1200m, DiscountType = default, DiscountAmount = 0m, Currency = "BRL", AmountPaid = 0m, RemainingBalance = 1200m },
            new GetTourDto { Id = tourId, Identifier = "andes", Name = "Andes", StartDate = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime), EndDate = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime.AddDays(7)), Price = 1200m, SingleRoomSupplementPrice = 0m, RegularBikePrice = 0m, EBikePrice = 0m, Currency = "BRL", IncludedServices = ["Guide"], MinCustomers = 1, MaxCustomers = 10, CurrentCustomerCount = 1 });
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var branding = new BrandingSettingsDto { BrandName = "Viajantes", LogoUri = "/\\evil.test/logo.svg", PrimaryColor = "#000", AccentColor = "#000", BackgroundColor = "#fff", TextColor = "#000", HeadingFontFamily = "sans", BodyFontFamily = "sans" };
        var handler = new GenerateContractDraftCommandHandler(queryService, tourData.TourStore, store, DocumentBrandingTestData.From(branding), TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork));

        // Act
        var result = await handler.Handle(new GenerateContractDraftCommand(bookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        store.AddedDocuments.ShouldHaveSingleItem().BrandingLogoUri.ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("en")]
    public async Task Handle_generates_the_draft_in_the_declared_template_locale_when_omitted_or_requested(string? locale)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = DtoBuilders.BuildBookingDto(id: tourData.BookingId, tourId: tourData.TourId, status: BookingStatusDto.Confirmed);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(booking, tour),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));
        var command = new GenerateContractDraftCommand(
            booking.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")))
        {
            Locale = locale,
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = store.AddedDocuments.ShouldHaveSingleItem();
        draft.TemplateId.ShouldBe(DocumentTemplates.TourServiceContractId);
        draft.TemplateVersion.ShouldBe(DocumentTemplates.TourServiceContractVersion);
        command.TakeRejectionAudit().ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("pt-BR", "The tour service contract template is not available in locale 'pt-BR'.")]
    [InlineData("<b>pt</b>", "locale must be a language tag of at most 35 letters, digits, or hyphens.")]
    public async Task Handle_rejects_an_unavailable_locale_before_replay_source_reads_or_saves(string locale, string expectedMessage)
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var scope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{bookingId:N}");
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            new FakeQueryService(null),
            new FakeTourStore(),
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.CreateCompleted(
                scope,
                DocumentCommandIdempotency.DigestKey(key),
                Guid.CreateVersion7(),
                DocumentCommandIdempotency.CreateRequestFingerprint(
                    DocumentTemplates.TourServiceContractId, DocumentTemplates.TourServiceContractVersion),
                unitOfWork));
        var command = new GenerateContractDraftCommand(bookingId, DocumentAuditTestData.CreateContext(), key)
        {
            Locale = locale,
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors["locale"].ShouldHaveSingleItem().ShouldBe(expectedMessage);
        store.AddedLineages.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
    }
}
