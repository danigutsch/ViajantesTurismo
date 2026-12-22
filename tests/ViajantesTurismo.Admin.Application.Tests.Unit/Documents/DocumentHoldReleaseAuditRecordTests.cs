using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

public sealed class DocumentHoldReleaseAuditRecordTests
{
    [Fact]
    public void A_release_proposal_is_recorded_with_its_own_operation_and_reason()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();
        var draft = DocumentAuditRecordDraft.OfHold(DocumentAuditOperation.ProposeHoldRelease, DocumentAuditReasonCode.ManualHoldReleaseProposal, holdId);

        // Act
        var result = draft.Create();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.HoldId.ShouldBe(holdId);
    }

    [Fact]
    public void A_rejected_self_approval_of_a_release_is_an_allowed_rejection_reason()
    {
        // Arrange
        var draft = DocumentAuditRecordDraft.OfHold(DocumentAuditOperation.ReleaseHold, DocumentAuditReasonCode.IndependentApprovalRequired, Guid.CreateVersion7()) with
        {
            Outcome = DocumentAuditOutcome.Rejected
        };

        // Act
        var result = draft.Create();

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_proposal_reason_cannot_describe_a_completed_release()
    {
        // Arrange
        var draft = DocumentAuditRecordDraft.OfHold(DocumentAuditOperation.ReleaseHold, DocumentAuditReasonCode.ManualHoldReleaseProposal, Guid.CreateVersion7());

        // Act
        var result = draft.Create();

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_release_withdrawal_is_recorded_with_its_own_operation_and_reason()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();
        var draft = DocumentAuditRecordDraft.OfHold(DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditReasonCode.ManualHoldReleaseWithdrawal, holdId);

        // Act
        var result = draft.Create();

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
        var draft = DocumentAuditRecordDraft.OfHold(DocumentAuditOperation.WithdrawHoldRelease, reasonCode, Guid.CreateVersion7()) with
        {
            Outcome = DocumentAuditOutcome.Rejected,
            HoldBasis = null
        };

        // Act
        var result = draft.Create();

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_rejected_release_withdrawal_for_an_unknown_document_names_no_document()
    {
        // Arrange
        var draft = DocumentAuditRecordDraft.OfHold(DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditReasonCode.DocumentNotFound, Guid.CreateVersion7()) with
        {
            DocumentId = null,
            Outcome = DocumentAuditOutcome.Rejected,
            HoldBasis = null
        };

        // Act
        var result = draft.Create();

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
        var draft = DocumentAuditRecordDraft.OfHold(operation, reasonCode, Guid.CreateVersion7()) with
        {
            Outcome = outcome
        };

        // Act
        var result = draft.Create();

        // Assert
        result.IsFailure.ShouldBeTrue();
    }
}
