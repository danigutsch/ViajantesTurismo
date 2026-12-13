using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Documents;

/// <summary>Protects the shape rules of document evidence records and of the files that carry disposition history.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRecordShapeTests
{
    private static readonly DateTime Now = new(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    public void A_rejected_approval_names_its_document_alone_or_with_both_its_booking_and_revision(bool withDocument, bool withBooking, bool withRevision, bool accepted)
    {
        // Arrange
        Guid? documentId = withDocument ? Guid.CreateVersion7() : null;
        Guid? bookingId = withBooking ? Guid.CreateVersion7() : null;
        int? revision = withRevision ? 1 : null;

        // Act
        var result = DocumentAuditRecord.Create(
            "actor", documentId, bookingId, revision, DocumentAuditOperation.Approve, DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.StateConflict, "correlation", Now);

        // Assert
        result.IsSuccess.ShouldBe(accepted);
    }

    [Fact]
    public void A_rejected_field_update_cannot_claim_a_reason_that_only_a_download_can_have()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor", documentId, null, null, DocumentAuditOperation.UpdateField, DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.ArtifactUnavailable, "correlation", Now);
        var conflict = DocumentAuditRecord.Create(
            "actor", documentId, null, null, DocumentAuditOperation.UpdateField, DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.StateConflict, "correlation", Now);

        // Assert
        result.ShouldBe(DocumentAuditErrors.InvalidEvidence().ConvertError<DocumentAuditRecord>());
        conflict.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DateTimeKind.Utc, DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified, DateTimeKind.Utc)]
    public void An_audit_purge_record_needs_both_its_instant_and_its_retention_cutoff_in_UTC(DateTimeKind occurredKind, DateTimeKind cutoffKind)
    {
        // Arrange
        var occurredAt = DateTime.SpecifyKind(Now, occurredKind);
        var cutoff = DateTime.SpecifyKind(Now, cutoffKind);

        // Act
        var result = DocumentAuditPurgeRecord.Create("system", "corr", 4, 0, cutoff, DocumentAuditOutcome.Succeeded, occurredAt);

        // Assert
        result.ShouldBe(DocumentAuditErrors.InvalidOccurredAtUtc().ConvertError<DocumentAuditPurgeRecord>());
    }

    [Fact]
    public void A_sealed_artifact_names_its_revision_and_hands_out_independent_copies()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        byte[] content = [1, 2, 3];

        // Act
        var body = new DocumentArtifactBody(documentId, content);
        content[0] = 9;
        var copy = body.CopyContent().ToArray();
        copy[1] = 9;

        // Assert
        body.DocumentId.ShouldBe(documentId);
        body.Length.ShouldBe(3);
        body.CopyContent().ToArray().ShouldBe([1, 2, 3]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Opening_refuses_a_correctly_signed_export_whose_window_is_not_stated_in_UTC(bool localSince)
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, BackupPoint.AddHours(2), Guid.CreateVersion7());
        var offset = TimeSpan.FromHours(1);
        var local = export with
        {
            Since = localSince ? export.Since.ToOffset(offset) : export.Since,
            ExportedAt = localSince ? export.ExportedAt : export.ExportedAt.ToOffset(offset),
        };

        // Act
        var result = DocumentDispositionExportTestData.Resign(local).Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        result.IsFailure.ShouldBeTrue();
        DocumentDispositionExportTestData.Resign(export).Open(DocumentDispositionExportTestData.KeyRing).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentReplayOutcome.Missing, DocumentReplayOutcome.Missing)]
    [InlineData(DocumentReplayOutcome.AlreadyApplied, DocumentReplayOutcome.Applied)]
    public async Task Replaying_a_release_reports_the_decision_of_its_request_unless_that_decision_was_already_restored(
        DocumentReplayOutcome decision, DocumentReplayOutcome expected)
    {
        // Arrange
        var holdId = Guid.CreateVersion7();
        var requestId = Guid.CreateVersion7();
        var target = new RecordingDocumentReplayTarget();
        target.OutcomeByCall[$"approve-release-request {requestId:N} actor-0002 2"] = decision;
        var entry = DocumentDispositionEntry.HoldReleased(holdId, Guid.CreateVersion7(), "actor-0002", "reason.case-closed", BackupPoint, requestId, 2).Value;

        // Act
        var outcome = await entry.ApplyTo(target, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(expected);
        target.Calls.Count.ShouldBe(2);
    }
}
