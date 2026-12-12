using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

public sealed class DocumentHoldReleaseAuditRecordTests
{
    private static readonly DateTime OccurredAt = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_release_proposal_is_recorded_with_its_own_operation_and_reason()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001", Guid.CreateVersion7(), null, null, DocumentAuditOperation.ProposeHoldRelease, DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualHoldReleaseProposal, "9a3ca841b4354928861c660a6e4e1b99", OccurredAt, holdId, "LegalClaim");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.HoldId.ShouldBe(holdId);
    }

    [Fact]
    public void A_rejected_self_approval_of_a_release_is_an_allowed_rejection_reason()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001", Guid.CreateVersion7(), null, null, DocumentAuditOperation.ReleaseHold, DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.IndependentApprovalRequired, "9a3ca841b4354928861c660a6e4e1b99", OccurredAt, holdId, "LegalClaim");

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_proposal_reason_cannot_describe_a_completed_release()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001", Guid.CreateVersion7(), null, null, DocumentAuditOperation.ReleaseHold, DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualHoldReleaseProposal, "9a3ca841b4354928861c660a6e4e1b99", OccurredAt, holdId, "LegalClaim");

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_release_withdrawal_is_recorded_with_its_own_operation_and_reason()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001", Guid.CreateVersion7(), null, null, DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualHoldReleaseWithdrawal, "9a3ca841b4354928861c660a6e4e1b99", OccurredAt, holdId, "LegalClaim");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.HoldId.ShouldBe(holdId);
        result.Value.HoldBasis.ShouldBe("LegalClaim");
    }

    [Theory]
    [InlineData(DocumentAuditReasonCode.HoldNotFound)]
    [InlineData(DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditReasonCode.ValidationRejected)]
    public void A_rejected_release_withdrawal_records_its_rejection_reason(DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001", Guid.CreateVersion7(), null, null, DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Rejected,
            reasonCode, "9a3ca841b4354928861c660a6e4e1b99", OccurredAt, holdId);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_rejected_release_withdrawal_for_an_unknown_document_names_no_document()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001", null, null, null, DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.DocumentNotFound, "9a3ca841b4354928861c660a6e4e1b99", OccurredAt, holdId);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldRelease)]
    [InlineData(DocumentAuditOperation.ReleaseHold, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldReleaseWithdrawal)]
    [InlineData(DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.IndependentApprovalRequired)]
    public void A_withdrawal_reason_belongs_to_the_withdrawal_only(
        DocumentAuditOperation operation, DocumentAuditOutcome outcome, DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001", Guid.CreateVersion7(), null, null, operation, outcome,
            reasonCode, "9a3ca841b4354928861c660a6e4e1b99", OccurredAt, holdId, "LegalClaim");

        // Assert
        result.IsFailure.ShouldBeTrue();
    }
}
