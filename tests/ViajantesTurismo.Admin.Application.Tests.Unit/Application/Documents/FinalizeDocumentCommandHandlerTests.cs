using System.Text;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class FinalizeDocumentCommandHandlerTests
{
    // Measured 49,481 bytes with the three editable fields at the maximum length of escaped characters.
    private const int MeasuredBoundBytes = 65_536;

    [Fact]
    public async Task Handle_finalizes_approved_document_and_saves()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Finalized);
        document.FinalizedArtifactRendererVersion.ShouldNotBeNull();
        document.FinalizedArtifactContentType.ShouldBe("text/html; charset=utf-8");
        document.FinalizedArtifactRetentionPolicy.ShouldBe("DOC-RET-1.0");
        document.RetentionExpiresAt.ShouldBeNull();
        var finalizedArtifact = document.CopyFinalizedArtifactContent().ShouldNotBeNull();
        var html = Encoding.UTF8.GetString(finalizedArtifact.Span);
        html.ShouldBeWellFormedHtmlDocument();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_honors_cancellation_before_sealing_the_rendered_artifact()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var command = new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext());
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        // Act
        var finalize = () => handler.Handle(command, cancellation.Token).AsTask();

        // Assert
        var exception = await finalize.ShouldThrow<OperationCanceledException>();
        exception.CancellationToken.ShouldBe(cancellation.Token);
        document.Status.ShouldBe(DocumentStatus.Approved);
        document.HasAvailableFinalizedArtifact.ShouldBeFalse();
        command.TakeRejectionAudit().ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_a_stale_source_and_defers_rejection_evidence_without_sealing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("CHANGED-SOURCE-VERSION"));

        var command = new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        document.Status.ShouldBe(DocumentStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Handle_rejects_a_stale_template_and_defers_rejection_evidence_without_sealing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now, templateVersion: "0");
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.TemplateChangedSinceDraft().ErrorDetails!.Detail);
        document.Status.ShouldBe(DocumentStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_reports_the_state_conflict_before_a_changed_source_for_a_retired_document(bool voided)
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        document.Finalize("artifact"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        if (voided)
        {
            document.Void(DocumentVoidReason.AdministrativeVoid, now).IsSuccess.ShouldBeTrue();
        }

        var status = document.Status;
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("CHANGED-SOURCE-VERSION"));

        var command = new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            DocumentErrors.InvalidStatusTransition(status, DocumentStatus.Finalized).ErrorDetails!.Detail);
        document.Status.ShouldBe(status);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Handle_reports_a_missing_tour_with_the_tour_not_found_audit_reason()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader { MissingSource = DocumentSourceKind.Tour });

        var command = new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        document.Status.ShouldBe(DocumentStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
    }

    [Fact]
    public async Task Handle_reports_a_missing_source_and_defers_rejection_evidence_without_sealing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader { MissingSource = DocumentSourceKind.Booking });

        var command = new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        document.Status.ShouldBe(DocumentStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
    }

    [Fact]
    public async Task Handle_keeps_the_worst_case_finalized_artifact_within_the_buffered_delivery_bound()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var worstCaseValue = new string('<', DocumentLimits.MaxStaffOverrideLength);
        var document = DocumentDraftBuilder.Create(
            Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            "tour-service-contract",
            "1",
            "SOURCE-VERSION",
            [
                DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
                DocumentField.Create("trip-note", "Trip note", string.Empty, DocumentPrivacyClassification.PersonalData, true).Value,
                DocumentField.Create("support-contact", "Support contact", "Support", DocumentPrivacyClassification.Public, true).Value,
            ],
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now).Value;
        foreach (var fieldId in new[] { "greeting", "trip-note", "support-contact" })
        {
            document.UpdateField(fieldId, worstCaseValue, now).IsSuccess.ShouldBeTrue();
        }

        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        document.CopyFinalizedArtifactContent().ShouldNotBeNull().Length.ShouldBeLessThanOrEqualTo(MeasuredBoundBytes);
    }

    [Fact]
    public async Task Handle_embeds_the_branding_logo_data_URI_in_the_finalized_artifact()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var finalizedArtifact = document.CopyFinalizedArtifactContent().ShouldNotBeNull();
        var html = Encoding.UTF8.GetString(finalizedArtifact.Span);
        html.ShouldContain("<img", StringComparison.Ordinal);
        html.ShouldContain(DocumentLogoTestData.DataUri.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Handle_queues_metadata_only_audit_event_for_finalized_document()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var auditContext = DocumentAuditTestData.CreateContext();

        var command = new FinalizeDocumentCommand(document.Id, auditContext);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeNull();
        var auditEvent = store.LastLoadedLineage.ShouldNotBeNull().GetDomainEvents()
            .ShouldHaveSingleItem().ShouldBeOfType<DocumentLifecycleAuditDomainEvent>();
        auditEvent.ActorId.ShouldBe(auditContext.ActorId);
        auditEvent.DocumentId.ShouldBe(document.Id);
        auditEvent.BookingId.ShouldBe(document.BookingId);
        auditEvent.DocumentRevision.ShouldBe(document.Revision);
        auditEvent.Operation.ShouldBe(DocumentAuditOperation.Finalize);
        auditEvent.CorrelationId.ShouldBe(auditContext.CorrelationId);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_does_not_save_finalization_without_audit_metadata()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var command = new FinalizeDocumentCommand(document.Id, null!);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.Approved);
        document.CopyFinalizedArtifactContent().ShouldBeNull();
        store.LastLoadedLineage.ShouldBeNull();
        command.TakeRejectionAudit().ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_preserves_template_field_order_in_finalized_artifact()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        DocumentField[] fields =
        [
            DocumentField.Create("z-template-first", "Template first", "First value", DocumentPrivacyClassification.Public, false).Value,
            DocumentField.Create("a-template-second", "Template second", "Second value", DocumentPrivacyClassification.Operational, false).Value,
        ];
        var documentResult = DocumentDraftBuilder.Create(
            Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            "tour-service-contract",
            "1",
            "SOURCE-VERSION",
            fields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            null,
            brandingSourceRevision: 1,
            now);
        documentResult.IsSuccess.ShouldBeTrue();
        var document = documentResult.Value;
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var finalizedArtifact = document.CopyFinalizedArtifactContent().ShouldNotBeNull();
        var html = Encoding.UTF8.GetString(finalizedArtifact.Span);
        var firstIndex = html.IndexOf("Template first", StringComparison.Ordinal);
        var secondIndex = html.IndexOf("Template second", StringComparison.Ordinal);
        firstIndex.ShouldBeGreaterThanOrEqualTo(0);
        secondIndex.ShouldBeGreaterThan(firstIndex);
    }

    [Fact]
    public async Task Handle_rejects_unapproved_document_without_saving()
    {
        // Arrange
        var document = DocumentDraftTestData.Create(TimeProvider.System.GetUtcNow().UtcDateTime);
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(document.Id, auditContext);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        document.Status.ShouldBe(DocumentStatus.DraftGenerated);
        store.LastLoadedLineage.ShouldNotBeNull().GetDomainEvents().ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(document.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(document.Revision);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_saving_when_document_is_missing()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(documentId, auditContext);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_keeps_a_finalized_artifact_unchanged_when_a_replacement_is_finalized_with_new_branding()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var previous = DocumentDraftTestData.Create(now);
        previous.BeginReview(now).IsSuccess.ShouldBeTrue();
        previous.Approve(now).IsSuccess.ShouldBeTrue();
        var replacement = DocumentRevisionBuilder.Revise(previous,
            "tour-service-contract",
            DocumentTemplates.TourServiceContractVersion,
            "SOURCE-VERSION-2",
            [DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value],
            "BRANDING-VERSION-2",
            "Renamed Travel Brand",
            new Uri($"data:image/webp;base64,{Convert.ToBase64String(DocumentLogoTestData.OtherContent)}", UriKind.Absolute),
            brandingSourceRevision: 2,
            now).Value;
        replacement.BeginReview(now).IsSuccess.ShouldBeTrue();
        replacement.AcknowledgeChanges(now).IsSuccess.ShouldBeTrue();
        replacement.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(previous.Id, previous);
        store.Documents.Add(replacement.Id, replacement);
        var unitOfWork = new FakeUnitOfWork();
        var sourceVersions = new FakeDocumentSourceVersionReader();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, sourceVersions);
        var context = DocumentAuditTestData.CreateContext();
        var firstFinalization = await handler.Handle(new FinalizeDocumentCommand(previous.Id, context), CancellationToken.None);
        firstFinalization.IsSuccess.ShouldBeTrue();
        var finalizedBefore = previous.CopyFinalizedArtifactContent().ShouldNotBeNull().ToArray();
        sourceVersions.Version = "SOURCE-VERSION-2";

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(replacement.Id, context), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        previous.Status.ShouldBe(DocumentStatus.Superseded);
        var finalizedAfter = previous.CopyFinalizedArtifactContent().ShouldNotBeNull().ToArray();
        finalizedAfter.ShouldBe(finalizedBefore);
        var oldHtml = Encoding.UTF8.GetString(finalizedAfter);
        oldHtml.ShouldContain("Viajantes Turismo", StringComparison.Ordinal);
        oldHtml.ShouldNotContain("Renamed Travel Brand", StringComparison.Ordinal);
        previous.BrandingVersion.ShouldBe("BRANDING-VERSION");
        previous.BrandingName.ShouldBe("Viajantes Turismo");
    }

    [Fact]
    public async Task Handle_finalizes_an_artifact_without_HTTP_or_root_relative_resource_references()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var html = Encoding.UTF8.GetString(document.CopyFinalizedArtifactContent().ShouldNotBeNull().Span);
        html.ShouldNotContain("http://", StringComparison.OrdinalIgnoreCase);
        html.ShouldNotContain("https://", StringComparison.OrdinalIgnoreCase);
        html.ShouldNotContain("@import", StringComparison.OrdinalIgnoreCase);
        html.ShouldNotContain("src=\"/", StringComparison.OrdinalIgnoreCase);
        html.ShouldNotContain("url(/", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Handle_supersedes_previous_finalized_revision_after_replacement_finalizes()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var previous = DocumentDraftTestData.Create(now);
        previous.BeginReview(now).IsSuccess.ShouldBeTrue();
        previous.Approve(now).IsSuccess.ShouldBeTrue();
        previous.Finalize("previous"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        DocumentField[] replacementFields =
        [
            DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
            DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
        ];
        var replacementResult = DocumentRevisionBuilder.Revise(previous,
            "tour-service-contract",
            DocumentTemplates.TourServiceContractVersion,
            "SOURCE-VERSION-2",
            replacementFields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now);
        replacementResult.IsSuccess.ShouldBeTrue();
        var replacement = replacementResult.Value;
        replacement.BeginReview(now).IsSuccess.ShouldBeTrue();
        replacement.AcknowledgeChanges(now).IsSuccess.ShouldBeTrue();
        replacement.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(previous.Id, previous);
        store.Documents.Add(replacement.Id, replacement);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader("SOURCE-VERSION-2"));

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(replacement.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        replacement.Status.ShouldBe(DocumentStatus.Finalized);
        previous.Status.ShouldBe(DocumentStatus.Superseded);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_supersedes_active_finalized_ancestor_when_predecessor_is_unfinalized()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var first = DocumentDraftTestData.Create(now);
        first.BeginReview(now).IsSuccess.ShouldBeTrue();
        first.Approve(now).IsSuccess.ShouldBeTrue();
        first.Finalize("first"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        DocumentField[] fields =
        [
            DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
            DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
        ];
        var secondResult = DocumentRevisionBuilder.Revise(first,
            "tour-service-contract",
            DocumentTemplates.TourServiceContractVersion,
            "SOURCE-VERSION-2",
            fields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now);
        secondResult.IsSuccess.ShouldBeTrue();
        var second = secondResult.Value;
        var thirdResult = DocumentRevisionBuilder.Revise(second,
            "tour-service-contract",
            DocumentTemplates.TourServiceContractVersion,
            "SOURCE-VERSION-3",
            fields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now);
        thirdResult.IsSuccess.ShouldBeTrue();
        var third = thirdResult.Value;
        third.BeginReview(now).IsSuccess.ShouldBeTrue();
        third.AcknowledgeChanges(now).IsSuccess.ShouldBeTrue();
        third.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(first.Id, first);
        store.Documents.Add(second.Id, second);
        store.Documents.Add(third.Id, third);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("SOURCE-VERSION-3"));

        // Act
        var result = await handler.Handle(
            new FinalizeDocumentCommand(third.Id, DocumentAuditTestData.CreateContext()),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        first.Status.ShouldBe(DocumentStatus.Superseded);
        second.Status.ShouldBe(DocumentStatus.DraftGenerated);
        third.Status.ShouldBe(DocumentStatus.Finalized);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_keeps_replacement_finalized_when_previous_revision_is_missing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var previous = DocumentDraftTestData.Create(now);
        DocumentField[] replacementFields =
        [
            DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
            DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
        ];
        var replacementResult = DocumentRevisionBuilder.Revise(previous,
            "tour-service-contract",
            DocumentTemplates.TourServiceContractVersion,
            "SOURCE-VERSION-2",
            replacementFields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now);
        replacementResult.IsSuccess.ShouldBeTrue();
        var replacement = replacementResult.Value;
        replacement.BeginReview(now).IsSuccess.ShouldBeTrue();
        replacement.AcknowledgeChanges(now).IsSuccess.ShouldBeTrue();
        replacement.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(replacement.Id, replacement);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader("SOURCE-VERSION-2"));

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(replacement.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        replacement.Status.ShouldBe(DocumentStatus.Finalized);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_rejects_finalizing_an_older_revision_after_a_newer_revision()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var older = DocumentDraftTestData.Create(now);
        DocumentField[] replacementFields =
        [
            DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
            DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
        ];
        var newerResult = DocumentRevisionBuilder.Revise(older,
            "tour-service-contract",
            DocumentTemplates.TourServiceContractVersion,
            "SOURCE-VERSION-2",
            replacementFields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now);
        newerResult.IsSuccess.ShouldBeTrue();
        var newer = newerResult.Value;
        newer.BeginReview(now).IsSuccess.ShouldBeTrue();
        newer.AcknowledgeChanges(now).IsSuccess.ShouldBeTrue();
        newer.Approve(now).IsSuccess.ShouldBeTrue();
        newer.Finalize("newer"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        older.BeginReview(now).IsSuccess.ShouldBeTrue();
        older.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(older.Id, older);
        store.Documents.Add(newer.Id, newer);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(older.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        older.Status.ShouldBe(DocumentStatus.Approved);
        newer.Status.ShouldBe(DocumentStatus.Finalized);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_finalizing_an_older_revision_after_a_newer_revision_was_voided()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var older = DocumentDraftTestData.Create(now);
        DocumentField[] replacementFields =
        [
            DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
            DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
        ];
        var newerResult = DocumentRevisionBuilder.Revise(older,
            "tour-service-contract",
            DocumentTemplates.TourServiceContractVersion,
            "SOURCE-VERSION-2",
            replacementFields,
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now);
        newerResult.IsSuccess.ShouldBeTrue();
        var newer = newerResult.Value;
        newer.BeginReview(now).IsSuccess.ShouldBeTrue();
        newer.AcknowledgeChanges(now).IsSuccess.ShouldBeTrue();
        newer.Approve(now).IsSuccess.ShouldBeTrue();
        newer.Finalize("newer"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        newer.Void(DocumentVoidReason.AdministrativeVoid, now).IsSuccess.ShouldBeTrue();
        older.BeginReview(now).IsSuccess.ShouldBeTrue();
        older.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(older.Id, older);
        store.Documents.Add(newer.Id, newer);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            unitOfWork,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(older.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        older.Status.ShouldBe(DocumentStatus.Approved);
        newer.Status.ShouldBe(DocumentStatus.Voided);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

}
