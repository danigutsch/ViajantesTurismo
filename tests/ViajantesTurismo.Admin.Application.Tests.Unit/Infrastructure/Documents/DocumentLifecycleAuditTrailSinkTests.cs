using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>Protects which evidence Admin keeps of each document lifecycle operation.</summary>
public sealed class DocumentLifecycleAuditTrailSinkTests
{
    private static readonly DateTime OccurredAt = new(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(DocumentLifecycleOperation.Generate, DocumentAuditOperation.Generate, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentLifecycleOperation.Regenerate, DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.ManualRegeneration)]
    [InlineData(DocumentLifecycleOperation.BeginReview, DocumentAuditOperation.BeginReview, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentLifecycleOperation.EditField, DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentLifecycleOperation.Approve, DocumentAuditOperation.Approve, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentLifecycleOperation.RequestChanges, DocumentAuditOperation.RequestChanges, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentLifecycleOperation.Finalize, DocumentAuditOperation.Finalize, DocumentAuditReasonCode.ManualFinalize)]
    [InlineData(DocumentLifecycleOperation.Supersede, DocumentAuditOperation.Supersede, DocumentAuditReasonCode.ManualFinalize)]
    [InlineData(DocumentLifecycleOperation.Void, DocumentAuditOperation.Void, DocumentAuditReasonCode.ManualVoid)]
    public async Task What_staff_did_is_kept_as_an_audit_record_of_the_document(
        DocumentLifecycleOperation operation, DocumentAuditOperation expectedOperation, DocumentAuditReasonCode expectedReason)
    {
        // Arrange
        await using var scope = DocumentAuditTrailSinkTestData.CreateContext();
        var document = TravelDocumentBuilder.Create();
        scope.DbContext.TravelDocuments.Add(document);
        var revisionId = document.Latest().Id;
        var entry = new DocumentLifecycleAuditEntry(document.Id, revisionId, 1, operation, "actor-1", "correlation-1", null, OccurredAt);

        // Act
        await new DocumentLifecycleAuditTrailSink(scope.DbContext).Append(entry, TestContext.Current.CancellationToken);

        // Assert
        var staged = scope.DbContext.ChangeTracker.Entries<DocumentAuditRecord>().ShouldHaveSingleItem();
        var record = staged.Entity;
        (record.Operation, record.Outcome, record.ReasonCode).ShouldBe((expectedOperation, DocumentAuditOutcome.Succeeded, expectedReason));
        (record.DocumentId, record.BookingId, record.TourId, record.DocumentRevision).ShouldBe((revisionId, document.BookingId, null, 1));
        (record.ActorId, record.CorrelationId, record.OccurredAtUtc).ShouldBe(("actor-1", "correlation-1", OccurredAt));
        staged.Property(DocumentAuditLineage.PropertyName).CurrentValue.ShouldBe(document.Id);
    }

    [Theory]
    [InlineData(DocumentLifecycleOperation.PurgeDraft, null, DocumentDispositionKind.DraftRevisionPurged)]
    [InlineData(DocumentLifecycleOperation.DiscardDraft, DraftDiscardReasons.Erasure, DocumentDispositionKind.DraftRevisionErased)]
    public async Task A_removed_draft_is_kept_in_the_disposition_history(
        DocumentLifecycleOperation operation, string? reasonCode, DocumentDispositionKind expectedKind)
    {
        // Arrange
        await using var scope = DocumentAuditTrailSinkTestData.CreateContext();
        var lineageId = Guid.CreateVersion7();
        var revisionId = Guid.CreateVersion7();
        var entry = new DocumentLifecycleAuditEntry(lineageId, revisionId, 1, operation, "actor-1", "correlation-1", reasonCode, OccurredAt);

        // Act
        await new DocumentLifecycleAuditTrailSink(scope.DbContext).Append(entry, TestContext.Current.CancellationToken);

        // Assert
        var staged = scope.DbContext.ChangeTracker.Entries<DocumentDispositionEntry>().ShouldHaveSingleItem().Entity;
        (staged.Kind, staged.TargetId, staged.DocumentLineageId).ShouldBe((expectedKind, revisionId, lineageId));
        staged.OccurredAt.ShouldBe(new DateTimeOffset(OccurredAt));
        scope.DbContext.ChangeTracker.Entries<DocumentAuditRecord>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_removal_that_a_restore_replays_adds_no_second_entry()
    {
        // Arrange
        await using var scope = DocumentAuditTrailSinkTestData.CreateContext();
        var entry = new DocumentLifecycleAuditEntry(
            Guid.CreateVersion7(), Guid.CreateVersion7(), 1, DocumentLifecycleOperation.DiscardDraft,
            "actor-1", "correlation-1", DraftDiscardReasons.RestoreReplay, OccurredAt);

        // Act
        await new DocumentLifecycleAuditTrailSink(scope.DbContext).Append(entry, TestContext.Current.CancellationToken);

        // Assert
        scope.DbContext.ChangeTracker.Entries().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_draft_discarded_for_an_unknown_reason_is_refused()
    {
        // Arrange
        await using var scope = DocumentAuditTrailSinkTestData.CreateContext();
        var document = TravelDocumentBuilder.Create();
        scope.DbContext.TravelDocuments.Add(document);
        var entry = new DocumentLifecycleAuditEntry(
            document.Id, document.Latest().Id, 1, DocumentLifecycleOperation.DiscardDraft, "actor-1", "correlation-1", "other", OccurredAt);
        Func<Task> append = async () =>
            await new DocumentLifecycleAuditTrailSink(scope.DbContext).Append(entry, TestContext.Current.CancellationToken);

        // Act
        _ = await append.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        scope.DbContext.ChangeTracker.Entries<DocumentAuditRecord>().ShouldBeEmpty();
    }

    [Fact]
    public async Task An_operation_on_a_document_that_is_not_stored_is_refused()
    {
        // Arrange
        await using var scope = DocumentAuditTrailSinkTestData.CreateContext();
        var entry = new DocumentLifecycleAuditEntry(
            Guid.CreateVersion7(), Guid.CreateVersion7(), 1, DocumentLifecycleOperation.Approve, "actor-1", "correlation-1", null, OccurredAt);
        Func<Task> append = async () =>
            await new DocumentLifecycleAuditTrailSink(scope.DbContext).Append(entry, TestContext.Current.CancellationToken);

        // Act
        var exception = await append.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("names no stored travel document", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_operation_without_usable_evidence_is_refused()
    {
        // Arrange
        await using var scope = DocumentAuditTrailSinkTestData.CreateContext();
        var document = TravelDocumentBuilder.Create();
        scope.DbContext.TravelDocuments.Add(document);
        var entry = new DocumentLifecycleAuditEntry(
            document.Id, document.Latest().Id, 1, DocumentLifecycleOperation.Approve, " ", "correlation-1", null, OccurredAt);
        Func<Task> append = async () =>
            await new DocumentLifecycleAuditTrailSink(scope.DbContext).Append(entry, TestContext.Current.CancellationToken);

        // Act
        var exception = await append.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("invalid audit metadata", StringComparison.Ordinal);
    }
}
