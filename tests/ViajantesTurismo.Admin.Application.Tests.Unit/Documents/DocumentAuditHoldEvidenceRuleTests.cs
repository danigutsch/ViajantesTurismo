using SharedKernel.DispositionHold;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditHoldEvidenceRuleTests
{
    private static readonly DateTime OccurredAt = new(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("")]
    [InlineData("Legal Claim")]
    [InlineData("LegalClaim1")]
    [InlineData("legal-claim")]
    public void Hold_evidence_accepts_only_a_basis_made_of_letters(string basis)
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditTestData.CreateHoldRecord(
            DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldPlacement, holdId, basis);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentAuditErrors.InvalidEvidence().ErrorDetails);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Hold_evidence_accepts_a_basis_only_up_to_the_length_limit(int excess, bool accepted)
    {
        // Arrange
        var basis = new string('b', DocumentAuditLimits.MaxHoldBasisLength + excess);

        // Act
        var result = DocumentAuditTestData.CreateHoldRecord(
            DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldPlacement, Guid.CreateVersion7(), basis);

        // Assert
        result.IsSuccess.ShouldBe(accepted);
    }

    [Fact]
    public void Hold_evidence_rejects_an_empty_hold_ID()
    {
        // Arrange
        var basis = nameof(HoldBasis.LegalClaim);

        // Act
        var result = DocumentAuditTestData.CreateHoldRecord(
            DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldPlacement, Guid.Empty, basis);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentAuditErrors.InvalidEvidence().ErrorDetails);
    }

    [Theory]
    [InlineData(DocumentAuditReasonCode.ValidationRejected, true)]
    [InlineData(DocumentAuditReasonCode.StateConflict, true)]
    [InlineData(DocumentAuditReasonCode.HoldNotFound, false)]
    [InlineData(DocumentAuditReasonCode.ManualHoldPlacement, false)]
    public void Rejected_hold_placement_is_recorded_only_with_a_reason_a_placement_can_have(
        DocumentAuditReasonCode reasonCode,
        bool accepted)
    {
        // Arrange
        var basis = nameof(HoldBasis.LegalClaim);

        // Act
        var result = DocumentAuditTestData.CreateHoldRecord(DocumentAuditOutcome.Rejected, reasonCode, null, basis);

        // Assert
        result.IsSuccess.ShouldBe(accepted);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.ProposeHoldRelease, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.ProposeHoldRelease, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.ArtifactUnavailable)]
    [InlineData(DocumentAuditOperation.Download, DocumentAuditReasonCode.StateConflict)]
    public void Rejection_with_a_reason_the_operation_cannot_produce_is_not_recorded(
        DocumentAuditOperation operation,
        DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var documentId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001",
            documentId,
            null,
            null,
            operation,
            DocumentAuditOutcome.Rejected,
            reasonCode,
            "9a3ca841b4354928861c660a6e4e1b99",
            OccurredAt);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentAuditErrors.InvalidEvidence().ErrorDetails);
    }
}
