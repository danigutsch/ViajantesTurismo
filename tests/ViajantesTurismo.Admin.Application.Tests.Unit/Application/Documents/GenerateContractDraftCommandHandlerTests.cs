using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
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
        var scenario = DocumentSourceScenario.Empty();
        scenario.Idempotency = DocumentIdempotencyTestData.Over(new UnusedIdempotencyStore());
        var auditCommand = new GenerateContractDraftCommand(Guid.CreateVersion7(), string.Empty, string.Empty, DocumentAuditTestData.CreateContext(), default);

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Idempotency-Key is required.");
        auditCommand.TakeRejectionAudit().ShouldBeNull();
        scenario.Store.ShouldHaveSavedNothing();
    }

    [Fact]
    public async Task Handle_returns_conflict_for_an_active_generation_key_before_mutable_booking_validation()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{scenario.BookingId:N}");
        scenario.Idempotency = DocumentIdempotencyTestData.CreateStarted(idempotencyScope, DocumentCommandIdempotency.DigestKey(idempotencyKey));
        var auditCommand = new GenerateContractDraftCommand(
            scenario.BookingId,
            DocumentTemplates.TourServiceContractId,
            "1",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            "Another request with this idempotency key is still in progress; retry later.");
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForBooking(DocumentAuditReasonCode.StateConflict, scenario.BookingId);
    }

    [Fact]
    public async Task Handle_replays_completed_generation_before_mutable_booking_validation()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var documentId = Guid.CreateVersion7();
        var idempotencyKey = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var idempotencyScope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{scenario.BookingId:N}");
        scenario.Idempotency = DocumentIdempotencyTestData.CreateCompleted(
                idempotencyScope,
                DocumentCommandIdempotency.DigestKey(idempotencyKey),
                documentId,
                DocumentCommandIdempotency.CreateRequestFingerprint(DocumentTemplates.TourServiceContractId, "1"));
        var auditCommand = new GenerateContractDraftCommand(
            scenario.BookingId,
            DocumentTemplates.TourServiceContractId,
            "1",
            DocumentAuditTestData.CreateContext(),
            idempotencyKey);

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(documentId);
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task Handle_rejects_a_completed_idempotency_key_reused_with_different_template_input()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var idempotencyStore = new CapturingNewIdempotencyStore();
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentAuditTestData.CreateContext();
        scenario.Booking = DtoBuilders.BuildBookingDto(
            id: scenario.BookingId,
            tourId: scenario.TourId,
            customerName: "Synthetic Traveler",
            status: BookingStatusDto.Confirmed);
        scenario.Tour = DtoBuilders.BuildTourDto(
            id: scenario.TourId,
            identifier: "synthetic-idempotency-input",
            name: "Synthetic idempotency input");
        scenario.Idempotency = DocumentIdempotencyTestData.Over(idempotencyStore);

        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "2", auditContext, key);

        // Act
        var first = await scenario.GenerateHandler.Handle(
            new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", auditContext, key),
            CancellationToken.None);
        var conflicting = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        conflicting.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Store.AddedDocuments.Count.ShouldBe(1);
        auditCommand.TakeRejectionAudit().ShouldRecordForBooking(DocumentAuditReasonCode.StateConflict, scenario.BookingId);
        idempotencyStore.StartedRetentionOwner.ShouldBe(scenario.Store.AddedDocuments.ShouldHaveSingleItem().Id.ToString("N"));
        idempotencyStore.CompletionCount.ShouldBe(1);
        scenario.Store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_defers_one_metadata_only_conflict_audit_when_idempotency_ownership_is_lost()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        const string contentMarker = "SYNTHETIC_DOCUMENT_CONTENT_512A";
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var scope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{scenario.BookingId:N}");
        var operation = new IdempotencyOperation(scope, DocumentCommandIdempotency.DigestKey(key));
        var competingEntry = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Started,
            new DateTimeOffset(2026, 7, 24, 12, 0, 0, TimeSpan.Zero),
            null,
            null);
        var idempotencyStore = new CapturingNewIdempotencyStore(competingEntry);
        scenario.Booking = DtoBuilders.BuildBookingDto(
            id: scenario.BookingId,
            tourId: scenario.TourId,
            customerName: contentMarker,
            status: BookingStatusDto.Confirmed);
        scenario.Tour = DtoBuilders.BuildTourDto(id: scenario.TourId, name: contentMarker);
        scenario.Idempotency = DocumentIdempotencyTestData.Over(idempotencyStore);
        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentAuditTestData.CreateContext(), key);

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Store.ShouldHaveSavedNothing();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        var auditJson = JsonSerializer.Serialize(audit);
        audit.ShouldRecordForBooking(DocumentAuditReasonCode.StateConflict, scenario.BookingId);
        auditJson.ShouldNotContain(contentMarker, StringComparison.Ordinal);
        idempotencyStore.TryStartCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_rejects_missing_audit_context_before_adding_a_draft()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", null!, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldBeNull();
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
        var scenario = DocumentSourceScenario.WithBooking(aggregateStatus);
        var branding = new BrandingSettingsDto { BrandName = "Viajantes", PrimaryColor = "#102030", AccentColor = "#405060", BackgroundColor = "#fdfdfd", TextColor = "#111111", HeadingFontFamily = "Montserrat", BodyFontFamily = "Inter" };
        scenario.Branding = DocumentBrandingTestData.From(branding);
        scenario.Booking = DtoBuilders.BuildBookingDto(
            id: scenario.BookingId,
            tourId: scenario.TourId,
            customerName: "Ada",
            companionId: companionName is null ? null : Guid.CreateVersion7(),
            companionName: companionName,
            status: bookingStatus);
        scenario.Tour = DtoBuilders.BuildTourDto(id: scenario.TourId, name: "Andes", includedServices: ["Guide", "Breakfast"]);

        // Act
        var result = await scenario.GenerateHandler.Handle(new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = scenario.Store.AddedDocuments.ShouldHaveSingleItem();
        var customer = draft.ReviewedFields().ShouldHaveSingleItem(field => field.Id == "primary-traveler-name");
        customer.Value.ShouldBe("Ada");
        customer.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.PersonalData);
        customer.IsEditable.ShouldBeFalse();
        if (companionName is null)
        {
            draft.ReviewedFields().ShouldNotContain(field => field.Id.StartsWith("companion", StringComparison.Ordinal));
        }
        else
        {
            var companion = draft.ReviewedFields().ShouldHaveSingleItem(field => field.Id == "companion-traveler-1-name");
            companion.Value.ShouldBe(companionName);
            companion.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.PersonalData);
            companion.IsEditable.ShouldBeFalse();
        }
        var tourName = draft.ReviewedFields().ShouldHaveSingleItem(field => field.Id == "tour-name");
        tourName.Value.ShouldBe("Andes");
        tourName.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.Public);
        tourName.IsEditable.ShouldBeFalse();
        var services = draft.ReviewedFields().ShouldHaveSingleItem(field => field.Id == "included-services");
        services.Value.ShouldBe("Guide, Breakfast");
        var greeting = draft.ReviewedFields().ShouldHaveSingleItem(field => field.Id == "greeting");
        greeting.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.PersonalData);
        greeting.IsEditable.ShouldBeTrue();
        var captured = draft.Latest().Content.Branding.ShouldNotBeNull();
        captured.PrimaryColor.ShouldBe("#102030");
        captured.AccentColor.ShouldBe("#405060");
        captured.BackgroundColor.ShouldBe("#fdfdfd");
        captured.TextColor.ShouldBe("#111111");
        captured.HeadingFontFamily.ShouldBe("Montserrat");
        captured.BodyFontFamily.ShouldBe("Inter");
        captured.FooterText.ShouldBe("Viajantes");
        scenario.Store.ShouldHaveSavedOnce(DocumentLifecycleOperation.Generate);
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task Handle_does_not_persist_when_the_tour_aggregate_booking_is_not_accepted(BookingStatus aggregateStatus)
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking(aggregateStatus);
        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForBooking(DocumentAuditReasonCode.StateConflict, scenario.BookingId);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForBooking(DocumentAuditReasonCode.BookingNotFound, scenario.BookingId);
    }

    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
    [TestScope(TestScope.Component)]
    public async Task Handle_rejects_a_missing_primary_customer_before_saving()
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
        var idempotencyStore = new CapturingNewIdempotencyStore();
        var handler = new GenerateContractDraftCommandHandler(
            scenario.DocumentSources,
            tourStore,
            documentStore,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Over(idempotencyStore));
        var command = new GenerateContractDraftCommand(
            booking.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(CustomerErrors.CustomerNotFound().ErrorDetails?.Detail);
        documentStore.ShouldHaveSavedNothing();
        idempotencyStore.CompletionCount.ShouldBe(0);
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
        var scenario = DocumentSourceScenario.Empty();
        scenario.Booking = DtoBuilders.BuildBookingDto(id: scenario.BookingId, tourId: scenario.TourId, status: BookingStatusDto.Confirmed);
        scenario.Tour = DtoBuilders.BuildTourDto(id: scenario.TourId);
        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Store.ShouldHaveSavedNothing();
        var audit = auditCommand.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
        audit.BookingId.ShouldBe(scenario.BookingId);
    }

    [Fact]
    public async Task Handle_fails_closed_without_a_partial_draft_when_the_branding_projection_is_unavailable()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        scenario.Branding = DocumentBrandingTestData.Projection(null);
        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        scenario.Store.AddedDocuments.ShouldBeEmpty();
        scenario.Store.AddedDocuments.ShouldBeEmpty();
        auditCommand.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.BrandingUnavailable);
    }

    [Theory]
    [InlineData('é', false)]
    [InlineData('&', true)]
    public async Task Handle_rejects_included_services_too_large_to_fit_in_a_finalized_artifact(char textCharacter, bool fitsBeforeHtmlEncoding)
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var ct = TestContext.Current.CancellationToken;
        var serviceText = new string(textCharacter, AdminDomainLimits.MaxServiceDescriptionLength - 4);
        var sizingText = fitsBeforeHtmlEncoding ? WebUtility.HtmlEncode(serviceText) : serviceText;
        var serviceCount = DocumentLimits.MaxFinalizedArtifactBytes / Encoding.UTF8.GetByteCount(sizingText) + 1;
        var includedServices = Enumerable.Range(0, serviceCount)
            .Select(number => number.ToString("D4", CultureInfo.InvariantCulture) + serviceText)
            .ToArray();
        var loadedTour = await scenario.TourStore.GetById(scenario.TourId, ct);
        var sourceTour = loadedTour.ShouldNotBeNull();
        sourceTour.UpdateIncludedServices(includedServices);
        var normalizedServices = sourceTour.IncludedServices.ToArray();
        var serviceListText = string.Join(", ", normalizedServices);
        var rawBytes = Encoding.UTF8.GetByteCount(serviceListText);
        var rawFits = rawBytes <= DocumentLimits.MaxFinalizedArtifactBytes;
        var encodedBytes = Encoding.UTF8.GetByteCount(WebUtility.HtmlEncode(serviceListText));
        scenario.Tour = DtoBuilders.BuildTourDto(id: scenario.TourId, includedServices: normalizedServices);
        var command = new GenerateContractDraftCommand(
            scenario.BookingId,
            DocumentTemplates.TourServiceContractId,
            DocumentTemplates.TourServiceContractVersion,
            DocumentAuditTestData.CreateContext(),
            IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.GenerateHandler.Handle(command, ct);

        // Assert
        rawFits.ShouldBe(fitsBeforeHtmlEncoding);
        encodedBytes.ShouldBeGreaterThan(DocumentLimits.MaxFinalizedArtifactBytes);
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.ArtifactContentTooLarge().ErrorDetails?.Detail);
        scenario.Store.AddedDocuments.ShouldBeEmpty();
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
    }

    [Fact]
    public async Task Handle_records_the_projection_source_revision_with_the_branding_snapshot()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var settings = DocumentBrandingTestData.CreateSettings();
        scenario.Branding = DocumentBrandingTestData.Projection(DocumentBrandingTestData.ProjectionMatching(settings, 12));

        // Act
        var result = await scenario.GenerateHandler.Handle(
            new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = scenario.Store.AddedDocuments.ShouldHaveSingleItem();
        draft.Revisions.ShouldHaveSingleItem().BrandingSourceRevision.ShouldBe(12);
        draft.Latest().Content.Branding.ShouldNotBeNull().BrandName.ShouldBe(settings.BrandName);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_tour_is_missing()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        scenario.Booking = DtoBuilders.BuildBookingDto(id: scenario.BookingId, status: BookingStatusDto.Confirmed);
        scenario.Tour = null;
        var auditCommand = new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.GenerateHandler.Handle(auditCommand, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Store.ShouldHaveSavedNothing();
        auditCommand.TakeRejectionAudit().ShouldRecordForBooking(DocumentAuditReasonCode.TourNotFound, scenario.BookingId);
    }

    [Fact]
    public async Task Handle_omits_unsafe_branding_logo_URI_from_snapshot()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var branding = new BrandingSettingsDto { BrandName = "Viajantes", LogoUri = "/\\evil.test/logo.svg", PrimaryColor = "#000", AccentColor = "#000", BackgroundColor = "#fff", TextColor = "#000", HeadingFontFamily = "sans", BodyFontFamily = "sans" };
        scenario.Booking = DocumentSourceTestData.Booking(scenario.BookingId, scenario.TourId);
        scenario.Tour = DocumentSourceTestData.Tour(scenario.TourId);
        scenario.Branding = DocumentBrandingTestData.From(branding);

        // Act
        var result = await scenario.GenerateHandler.Handle(new GenerateContractDraftCommand(scenario.BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Store.AddedDocuments.ShouldHaveSingleItem().Latest().Content.Branding.ShouldNotBeNull().LogoUri.ShouldBeNull();
        scenario.Store.SaveCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("en")]
    public async Task Handle_generates_the_draft_in_the_declared_template_locale_when_omitted_or_requested(string? locale)
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var command = new GenerateContractDraftCommand(
            scenario.BookingId, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")))
        {
            Locale = locale,
        };

        // Act
        var result = await scenario.GenerateHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var draft = scenario.Store.AddedDocuments.ShouldHaveSingleItem();
        draft.Latest().Origin.TemplateId.ShouldBe(DocumentTemplates.TourServiceContractId);
        draft.Latest().Origin.TemplateVersion.ShouldBe(DocumentTemplates.TourServiceContractVersion);
        command.TakeRejectionAudit().ShouldBeNull();
        scenario.Store.SaveCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("pt-BR", "The tour service contract template is not available in locale 'pt-BR'.")]
    [InlineData("<b>pt</b>", "locale must be a language tag of at most 35 letters, digits, or hyphens.")]
    public async Task Handle_rejects_an_unavailable_locale_before_replay_source_reads_or_saves(string locale, string expectedMessage)
    {
        // Arrange
        var scenario = DocumentSourceScenario.Empty();
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var scope = IdempotencyScope.From($"admin.documents.generate-contract-draft:{scenario.BookingId:N}");
        scenario.Idempotency = DocumentIdempotencyTestData.CreateCompleted(
                scope,
                DocumentCommandIdempotency.DigestKey(key),
                Guid.CreateVersion7(),
                DocumentCommandIdempotency.CreateRequestFingerprint(
                    DocumentTemplates.TourServiceContractId, DocumentTemplates.TourServiceContractVersion));
        var command = new GenerateContractDraftCommand(scenario.BookingId, DocumentAuditTestData.CreateContext(), key)
        {
            Locale = locale,
        };

        // Act
        var result = await scenario.GenerateHandler.Handle(command, CancellationToken.None);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors["locale"].ShouldHaveSingleItem().ShouldBe(expectedMessage);
        scenario.Store.ShouldHaveSavedNothing();
        command.TakeRejectionAudit().ShouldRecordForBooking(DocumentAuditReasonCode.ValidationRejected, scenario.BookingId);
    }
}
