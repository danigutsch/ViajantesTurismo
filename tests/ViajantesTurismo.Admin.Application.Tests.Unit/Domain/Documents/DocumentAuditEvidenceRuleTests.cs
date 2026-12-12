using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Documents;

/// <summary>Protects the consistency rules of document audit evidence and disposition watermarks.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditEvidenceRuleTests
{
    private static readonly DateTime Now = new(2026, 7, 16, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Void, DocumentAuditReasonCode.ManualFinalize)]
    [InlineData(DocumentAuditOperation.AcknowledgeChanges, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Read, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Download, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Approve, DocumentAuditReasonCode.None)]
    public void A_successful_operation_is_audited_only_with_the_reason_code_that_names_it(DocumentAuditOperation operation, DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var bookingId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create("actor-0001", documentId, bookingId, 1, operation, DocumentAuditOutcome.Succeeded, reasonCode, "corr", Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["auditEvidence"]);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.Read, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.BeginReview, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.Approve, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.Void, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.Download, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.PlaceHold, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.ReleaseHold, DocumentAuditReasonCode.ArtifactUnavailable)]
    [InlineData(DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditReasonCode.IndependentApprovalRequired)]
    [InlineData(DocumentAuditOperation.ExportDispositionHistory, DocumentAuditReasonCode.DocumentNotFound)]
    public void A_rejected_operation_is_audited_only_with_a_reason_code_that_operation_can_produce(DocumentAuditOperation operation, DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var documentId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create("actor-0001", documentId, null, null, operation, DocumentAuditOutcome.Rejected, reasonCode, "corr", Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["auditEvidence"]);
    }

    [Theory]
    [InlineData(0, -1, DocumentAuditOutcome.Succeeded)]
    [InlineData(1, 0, DocumentAuditOutcome.Rejected)]
    [InlineData(0, 1, DocumentAuditOutcome.Rejected)]
    [InlineData(0, 0, (DocumentAuditOutcome)999)]
    public void An_audit_purge_records_counts_only_for_a_defined_successful_outcome(int purged, int held, DocumentAuditOutcome outcome)
    {
        // Arrange
        const string actor = "system";

        // Act
        var result = DocumentAuditPurgeRecord.Create(actor, "corr", purged, held, Now, outcome, Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["auditEvidence"]);
    }

    [Fact]
    public void An_audit_purge_needs_a_UTC_retention_cutoff()
    {
        // Arrange
        var localCutoff = DateTime.SpecifyKind(Now, DateTimeKind.Local);

        // Act
        var result = DocumentAuditPurgeRecord.Create("system", "corr", 0, 0, localCutoff, DocumentAuditOutcome.Succeeded, Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["occurredAtUtc"]);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_disposition_watermark_is_recorded_only_from_UTC_instants(bool localCompleteThrough, bool localRecordedAt)
    {
        // Arrange
        var recordedAt = new DateTimeOffset(Now, TimeSpan.Zero);
        var completeThrough = recordedAt - DocumentDispositionLimits.WatermarkSettlingPeriod - TimeSpan.FromMinutes(1);
        var offset = TimeSpan.FromHours(1);

        // Act
        var result = DocumentDispositionWatermark.Advance(
            localCompleteThrough ? completeThrough.ToOffset(offset) : completeThrough,
            null,
            "system:history-export",
            localRecordedAt ? recordedAt.ToOffset(offset) : recordedAt);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["completeThrough"]);
    }

    [Fact]
    public void An_exported_watermark_restores_with_its_identity_and_is_rejected_without_one()
    {
        // Arrange
        var recordedAt = new DateTimeOffset(Now, TimeSpan.Zero);
        var completeThrough = recordedAt - DocumentDispositionLimits.WatermarkSettlingPeriod;
        var exported = DocumentDispositionWatermark.Advance(completeThrough, null, "system:history-export", recordedAt).Value.ToExport();

        // Act
        var restored = DocumentDispositionWatermark.FromExport(exported);
        var anonymous = DocumentDispositionWatermark.FromExport(exported with
        {
            Id = Guid.Empty
        });

        // Assert
        restored.Value.ToExport().ShouldBe(exported);
        restored.Value.Covers(completeThrough).ShouldBeTrue();
        restored.Value.Covers(completeThrough.AddTicks(1)).ShouldBeFalse();
        anonymous.Status.ShouldBe(ResultStatus.Invalid);
        anonymous.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["entries"]);
    }
}
