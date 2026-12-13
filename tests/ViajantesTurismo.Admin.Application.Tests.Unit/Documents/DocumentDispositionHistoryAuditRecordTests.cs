using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

public sealed class DocumentDispositionHistoryAuditRecordTests
{
    private const string CorrelationId = "9a3ca841b4354928861c660a6e4e1b99";
    private static readonly DateTime OccurredAt = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.None)]
    [InlineData(DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.ValidationRejected)]
    public void An_export_or_replay_of_the_disposition_history_is_recorded_without_naming_a_document(
        DocumentAuditOperation operation, DocumentAuditOutcome outcome, DocumentAuditReasonCode reasonCode)
    {
        // Act
        var result = DocumentAuditRecord.Create("actor-0001", null, null, null, operation, outcome, reasonCode, CorrelationId, OccurredAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = result.Value;
        (record.Operation, record.Outcome, record.ReasonCode, record.DocumentId, record.BookingId, record.HoldId)
            .ShouldBe((operation, outcome, reasonCode, null, null, null));
    }

    [Theory]
    [InlineData(DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.None)]
    [InlineData(DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.IndependentApprovalRequired)]
    public void An_export_or_replay_record_refuses_a_reason_of_another_operation(
        DocumentAuditOperation operation, DocumentAuditOutcome outcome, DocumentAuditReasonCode reasonCode)
    {
        // Act
        var result = DocumentAuditRecord.Create("actor-0001", null, null, null, operation, outcome, reasonCode, CorrelationId, OccurredAt);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.ExportDispositionHistory)]
    [InlineData(DocumentAuditOperation.ReplayDispositionHistory)]
    public void An_export_or_replay_record_refuses_a_document_or_a_hold(DocumentAuditOperation operation)
    {
        // Arrange
        var reasonCode = operation == DocumentAuditOperation.ExportDispositionHistory ? DocumentAuditReasonCode.None : DocumentAuditReasonCode.ManualOperation;

        // Act
        var withDocument = DocumentAuditRecord.Create(
            "actor-0001", Guid.CreateVersion7(), null, null, operation, DocumentAuditOutcome.Succeeded, reasonCode, CorrelationId, OccurredAt);
        var withHold = DocumentAuditRecord.Create(
            "actor-0001", null, null, null, operation, DocumentAuditOutcome.Succeeded, reasonCode, CorrelationId, OccurredAt, Guid.CreateVersion7(), "LegalClaim");

        // Assert
        withDocument.IsFailure.ShouldBeTrue();
        withHold.IsFailure.ShouldBeTrue();
    }
}
