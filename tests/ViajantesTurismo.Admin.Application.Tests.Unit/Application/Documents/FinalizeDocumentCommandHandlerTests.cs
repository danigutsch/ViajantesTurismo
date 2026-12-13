using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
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
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        revision.Artifact.ShouldNotBeNull().RendererVersion.ShouldNotBeNull();
        revision.Artifact.ShouldNotBeNull().MediaType.ShouldBe("text/html; charset=utf-8");
        revision.Artifact.ShouldNotBeNull().RetentionPolicyId.ShouldBe("DOC-RET-1.0");
        revision.RetentionExpiresAt.ShouldBeNull();
        var finalizedArtifact = document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull();
        var html = Encoding.UTF8.GetString(finalizedArtifact.Span);
        html.ShouldBeWellFormedHtmlDocument();
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_honors_cancellation_before_sealing_the_rendered_artifact()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        // Act
        var finalize = () => handler.Handle(command, cancellation.Token).AsTask();

        // Assert
        var exception = await finalize.ShouldThrow<OperationCanceledException>();
        exception.CancellationToken.ShouldBe(cancellation.Token);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        revision.IsFinalized.ShouldBeFalse();
        command.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_a_stale_source_and_defers_rejection_evidence_without_sealing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("CHANGED-SOURCE-VERSION"));

        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Handle_rejects_a_stale_template_and_defers_rejection_evidence_without_sealing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now, templateVersion: "0");
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.TemplateChangedSinceDraft().ErrorDetails!.Detail);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_reports_the_state_conflict_before_a_changed_source_for_a_retired_document(bool voided)
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        if (voided)
        {
            document.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        }

        var status = revision.Status;
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("CHANGED-SOURCE-VERSION"));

        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        revision.Status.ShouldBe(status);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Handle_reports_a_missing_tour_with_the_tour_not_found_audit_reason()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader { MissingSource = DocumentSourceKind.Tour });

        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
    }

    [Fact]
    public async Task Handle_reports_a_missing_source_and_defers_rejection_evidence_without_sealing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader { MissingSource = DocumentSourceKind.Booking });

        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
    }

    [Fact]
    public async Task Handle_keeps_the_worst_case_finalized_artifact_within_the_buffered_delivery_bound()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var worstCaseValue = new string('<', DocumentLimits.MaxStaffOverrideLength);
        var content = TravelDocumentBuilder.Content(
        [
            new DocumentContentField("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true),
            new DocumentContentField("trip-note", "Trip note", string.Empty, DocumentPrivacyClassification.PersonalData, true),
            new DocumentContentField("support-contact", "Support contact", "Support", DocumentPrivacyClassification.Public, true),
        ]);
        var document = TravelDocumentBuilder.Create(createdAt: now, draft: TravelDocumentBuilder.Draft(Guid.CreateVersion7(), content: content));
        var revision = document.Latest();
        foreach (var fieldId in new[] { "greeting", "trip-note", "support-contact" })
        {
            document.EditField(revision.Id, fieldId, worstCaseValue, now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        }

        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().Length.ShouldBeLessThanOrEqualTo(MeasuredBoundBytes);
    }

    [Fact]
    public async Task Handle_embeds_the_branding_logo_data_URI_in_the_finalized_artifact()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var finalizedArtifact = document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull();
        var html = Encoding.UTF8.GetString(finalizedArtifact.Span);
        html.ShouldContain("<img", StringComparison.Ordinal);
        html.ShouldContain(DocumentLogoTestData.DataUri.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Handle_queues_metadata_only_audit_event_for_finalized_document()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var auditContext = DocumentAuditTestData.CreateContext();

        var command = new FinalizeDocumentCommand(revision.Id, auditContext);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeNull();
        var auditEvent = store.AuditEntries.ShouldHaveSingleItem();
        auditEvent.ActorPseudonym.ShouldBe(auditContext.ActorId);
        auditEvent.RevisionId.ShouldBe(revision.Id);
        auditEvent.RevisionNumber.ShouldBe(revision.Number);
        auditEvent.Operation.ShouldBe(DocumentLifecycleOperation.Finalize);
        auditEvent.CorrelationId.ShouldBe(auditContext.CorrelationId);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_does_not_save_finalization_without_audit_metadata()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var command = new FinalizeDocumentCommand(revision.Id, null!);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldBeNull();
        store.LastLoadedDocument.ShouldBeNull();
        command.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_preserves_template_field_order_in_finalized_artifact()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var content = TravelDocumentBuilder.Content(
        [
            new DocumentContentField("z-template-first", "Template first", "First value", DocumentPrivacyClassification.Public, false),
            new DocumentContentField("a-template-second", "Template second", "Second value", DocumentPrivacyClassification.Operational, false),
        ]);
        var document = TravelDocumentBuilder.Create(createdAt: now, draft: TravelDocumentBuilder.Draft(Guid.CreateVersion7(), content: content));
        var revision = document.Latest();
        _ = document.Approved(revision.Id, now);
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var finalizedArtifact = document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull();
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
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var auditContext = DocumentAuditTestData.CreateContext();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(revision.Id, auditContext);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        store.AuditEntries.ShouldBeEmpty();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        audit.BookingId.ShouldBe(document.BookingId);
        audit.DocumentRevision.ShouldBe(revision.Number);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_saving_when_document_is_missing()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();
        var store = new FakeDocumentStore();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());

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
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_keeps_a_finalized_artifact_unchanged_when_a_replacement_is_finalized_with_new_branding()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var previous = document.Latest();
        document.BeginReview(previous.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(previous.Id, now).IsSuccess.ShouldBeTrue();
        var content = TravelDocumentBuilder.Content(
            [TravelDocumentBuilder.Greeting("Dear customer")],
            TravelDocumentBuilder.Branding with
            {
                Version = "BRANDING-VERSION-2",
                BrandName = "Renamed Travel Brand",
                LogoUri = new Uri($"data:image/webp;base64,{Convert.ToBase64String(DocumentLogoTestData.OtherContent)}", UriKind.Absolute),
            });
        var store = new FakeDocumentStore();
        store.Add(document);
        var sourceVersions = new FakeDocumentSourceVersionReader();
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, sourceVersions);
        var context = DocumentAuditTestData.CreateContext();
        var firstFinalization = await handler.Handle(new FinalizeDocumentCommand(previous.Id, context), CancellationToken.None);
        firstFinalization.IsSuccess.ShouldBeTrue();
        var finalizedBefore = document.GetFacts(previous.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray();
        var replacement = document.Regenerated(
            previous.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, sourceVersion: "SOURCE-VERSION-2", content: content));
        _ = document.Approved(replacement.Id, now);
        sourceVersions.Version = "SOURCE-VERSION-2";

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(replacement.Id, context), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        previous.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        var finalizedAfter = document.GetFacts(previous.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray();
        finalizedAfter.ShouldBe(finalizedBefore);
        var oldHtml = Encoding.UTF8.GetString(finalizedAfter);
        oldHtml.ShouldContain("Viajantes Turismo", StringComparison.Ordinal);
        oldHtml.ShouldNotContain("Renamed Travel Brand", StringComparison.Ordinal);
        previous.Content.Branding.ShouldNotBeNull().Version.ShouldBe("BRANDING-VERSION");
        previous.Content.Branding.ShouldNotBeNull().BrandName.ShouldBe("Viajantes Turismo");
    }

    [Fact]
    public async Task Handle_finalizes_an_artifact_without_HTTP_or_root_relative_resource_references()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var html = Encoding.UTF8.GetString(document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().Span);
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
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var previous = document.Latest();
        document.BeginReview(previous.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(previous.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(previous.Id, "previous"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var replacement = document.Regenerated(
            previous.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, DocumentTemplates.TourServiceContractVersion, "SOURCE-VERSION-2"));
        document.BeginReview(replacement.Id, now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(replacement.Id, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        document.Approve(replacement.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader("SOURCE-VERSION-2"));

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(replacement.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        replacement.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        previous.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_supersedes_active_finalized_ancestor_when_predecessor_is_unfinalized()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var first = document.Latest();
        document.BeginReview(first.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(first.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(first.Id, "first"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var second = document.Regenerated(
            first.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, DocumentTemplates.TourServiceContractVersion, "SOURCE-VERSION-2"));
        var third = document.Regenerated(
            second.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, DocumentTemplates.TourServiceContractVersion, "SOURCE-VERSION-3"));
        document.BeginReview(third.Id, now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(third.Id, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        document.Approve(third.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("SOURCE-VERSION-3"));

        // Act
        var result = await handler.Handle(
            new FinalizeDocumentCommand(third.Id, DocumentAuditTestData.CreateContext()),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        first.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        second.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        third.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_keeps_replacement_finalized_when_previous_revision_is_missing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var previous = document.Latest();
        var replacement = document.Regenerated(
            previous.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, DocumentTemplates.TourServiceContractVersion, "SOURCE-VERSION-2"));
        document.BeginReview(replacement.Id, now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(replacement.Id, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        document.Approve(replacement.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader("SOURCE-VERSION-2"));

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(replacement.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        replacement.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_rejects_finalizing_an_older_revision_after_a_newer_revision()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var older = document.Latest();
        var newer = document.Regenerated(
            older.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, DocumentTemplates.TourServiceContractVersion, "SOURCE-VERSION-2"));
        document.BeginReview(newer.Id, now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(newer.Id, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        document.Approve(newer.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(newer.Id, "newer"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        document.BeginReview(older.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(older.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(older.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        older.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        newer.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_rejects_finalizing_an_older_revision_after_a_newer_revision_was_voided()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var older = document.Latest();
        var newer = document.Regenerated(
            older.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, DocumentTemplates.TourServiceContractVersion, "SOURCE-VERSION-2"));
        document.BeginReview(newer.Id, now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(newer.Id, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        document.Approve(newer.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(newer.Id, "newer"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        document.Void(newer.Id, DocumentVoidReason.AdministrativeVoid, now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        document.BeginReview(older.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(older.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new FinalizeDocumentCommand(older.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        older.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        newer.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        store.SaveCount.ShouldBe(0);
    }

}
