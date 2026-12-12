using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentVoidHistoryEntryTests
{
    private const string Digest = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid RevisionId = Guid.CreateVersion7();
    private static readonly Guid LineageId = Guid.CreateVersion7();

    [Theory]
    [InlineData(DocumentVoidReason.AdministrativeVoid, "AdministrativeVoid")]
    [InlineData(DocumentVoidReason.ApprovalWithdrawn, "ApprovalWithdrawn")]
    public void RevisionVoided_keeps_the_identifiers_the_reason_code_and_the_time_only(DocumentVoidReason reason, string reasonCode)
    {
        // Arrange
        var voided = new DocumentVoidRecord(RevisionId, LineageId, reason, Now);

        // Act
        var result = DocumentDispositionEntry.RevisionVoided(voided);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = result.Value;
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionVoided);
        entry.TargetId.ShouldBe(RevisionId);
        entry.DocumentLineageId.ShouldBe(LineageId);
        entry.OccurredAt.ShouldBe(Now);
        entry.ReasonCode.ShouldBe(reasonCode);
        entry.ActorId.ShouldBeNull();
        entry.ContentSha256.ShouldBeNull();
        entry.HoldBasis.ShouldBeNull();
        entry.PurposeCode.ShouldBeNull();
        entry.AuthorityReference.ShouldBeNull();
        entry.IdempotencyScope.ShouldBeNull();
        entry.IdempotencyKey.ShouldBeNull();
        entry.ReleaseRequestId.ShouldBeNull();
        entry.ActiveStaffCount.ShouldBeNull();
        entry.SubjectCustomerId.ShouldBeNull();
        entry.SubjectRequestKind.ShouldBeNull();
        entry.VerificationMethod.ShouldBeNull();
    }

    [Fact]
    public void RevisionVoided_rejects_a_missing_revision_a_missing_lineage_an_unknown_reason_and_a_time_that_is_not_UTC()
    {
        // Arrange
        var valid = new DocumentVoidRecord(RevisionId, LineageId, DocumentVoidReason.AdministrativeVoid, Now);

        // Act
        Result<DocumentDispositionEntry>[] results =
        [
            DocumentDispositionEntry.RevisionVoided(valid with { RevisionId = Guid.Empty }),
            DocumentDispositionEntry.RevisionVoided(valid with { DocumentLineageId = Guid.Empty }),
            DocumentDispositionEntry.RevisionVoided(valid with { Reason = (DocumentVoidReason)99 }),
            DocumentDispositionEntry.RevisionVoided(valid with { VoidedAt = Now.ToOffset(TimeSpan.FromHours(1)) }),
        ];

        // Assert
        foreach (var result in results)
        {
            result.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
        }
    }

    [Fact]
    public async Task ApplyTo_restores_the_recorded_void()
    {
        // Arrange
        var target = new RecordingDocumentReplayTarget();
        var voided = new DocumentVoidRecord(RevisionId, LineageId, DocumentVoidReason.ApprovalWithdrawn, Now);
        var entry = DocumentDispositionEntry.RevisionVoided(voided).Value;

        // Act
        var outcome = await entry.ApplyTo(target, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        target.Calls.ShouldBe([$"restore-void {RevisionId:N} ApprovalWithdrawn"]);
        target.RestoredVoid.ShouldBe(voided);
    }

    [Fact]
    public void ReplayOrder_puts_a_void_after_the_finalization_of_the_same_instant_and_before_a_later_finalization()
    {
        // Arrange
        var voided = DocumentDispositionEntry.RevisionVoided(new DocumentVoidRecord(RevisionId, LineageId, DocumentVoidReason.AdministrativeVoid, Now)).Value;
        var finalized = DocumentDispositionEntry.RevisionFinalized(new DocumentFinalizationRecord(RevisionId, LineageId, Digest, Now)).Value;
        var removal = DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), LineageId, Now).Value;
        var later = DocumentDispositionEntry.RevisionFinalized(
            new DocumentFinalizationRecord(Guid.CreateVersion7(), LineageId, Digest, Now.AddTicks(1))).Value;
        DocumentDispositionEntry[] entries = [later, voided, finalized];
        DocumentDispositionEntry[] withRemoval = [voided, removal];

        // Act
        var ordered = entries.Order(DocumentDispositionEntry.ReplayOrder).ToArray();
        var afterRemoval = withRemoval.Order(DocumentDispositionEntry.ReplayOrder).ToArray();

        // Assert
        ordered.ShouldBe([finalized, voided, later]);
        afterRemoval.ShouldBe([removal, voided]);
    }
}
